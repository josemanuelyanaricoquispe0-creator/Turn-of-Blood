using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

namespace TurnOfBlood.UI
{
    /// <summary>
    /// Menú principal estilo «found footage»: aviso inicial, fondo en visión nocturna en bucle, logo,
    /// opciones centradas con cápsula, Opciones, Créditos, Cargar y pantalla de carga.
    /// Toda la interfaz se construye por código al arrancar.
    /// </summary>
    public sealed class TOBMainMenu : MonoBehaviour
    {
        public TOBUISkin skin;
        [Tooltip("Escena del juego que se carga con Continuar / Nueva partida")]
        public string gameScene = TOBSave.GameScene;

        private static bool splashShown;

        private Canvas canvas;
        private Image black;
        private CanvasGroup menuGroup, logoGroup, creditsGroup, loadGroup, loadingGroup, splashGroup;
        private RectTransform creditsContent;
        private TOBLoadingHorror loadingHorror;
        private TOBOptionsPanel options;
        private readonly List<Selectable> items = new();
        private TOBMenuItem continueI, newI, loadI, optionsI, creditsI, quitI, slotI;
        private Text slotText, emptyText;
        private bool busy;
        private enum State { Splash, Main, Options, Credits, Load, Loading }
        private State state;

        private void Awake()
        {
            if (!skin) skin = TOBUISkin.Load();
            Time.timeScale = 1f;
            AudioListener.pause = false;
            MateoPlayerController.MenuOpen = false;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            TOBUIStack.Clear();
            TOBSettings.Apply(!splashShown);
            TOBUI.EnsureEventSystem();
            Build();
        }

        private void Start() => StartCoroutine(Intro());

        // ------------------------------------------------------------ construcción
        private void Build()
        {
            canvas = TOBUI.Canvas("Menu_Canvas", 10);
            Transform c = canvas.transform;

            // fondo: vídeo en visión nocturna en bucle
            var bg = TOBUI.Rect("Fondo_NV", c).Stretch();
            var raw = bg.gameObject.AddComponent<RawImage>();
            raw.raycastTarget = false;
            if (skin.background)
            {
                var rt = new RenderTexture(1280, 720, 0) { name = "RT_Menu_Fondo" };
                var vp = gameObject.AddComponent<VideoPlayer>();
                vp.clip = skin.background; vp.isLooping = true; vp.playOnAwake = true;
                vp.renderMode = VideoRenderMode.RenderTexture; vp.targetTexture = rt;
                vp.audioOutputMode = VideoAudioOutputMode.None;
                vp.Play();
                raw.texture = rt;
            }
            else raw.texture = skin.loadingImage;
            // fundido a negro hacia la derecha y abajo
            var fr = TOBUI.Image(c, "Fundido_Derecha", skin.fadeRight, Color.white, false).rectTransform;
            fr.anchorMin = new Vector2(0.45f, 0); fr.anchorMax = Vector2.one; fr.offsetMin = fr.offsetMax = Vector2.zero;
            var fb = TOBUI.Image(c, "Fundido_Abajo", skin.fadeRight, Color.white, false).rectTransform;
            fb.anchorMin = fb.anchorMax = fb.pivot = new Vector2(0.5f, 0f);
            fb.sizeDelta = new Vector2(380, 3000); fb.localRotation = Quaternion.Euler(0, 0, -90); fb.anchoredPosition = new Vector2(0, 190);

            // capa de terror (canales, linterna, tormenta, sustos) entre el fondo y las opciones
            var terror = TOBUI.Rect("Capa_Terror", c).Stretch();

            // logo
            var logoRt = TOBUI.Rect("Logo", c).Place(new Vector2(0, 1), new Vector2(100, -70), new Vector2(1080, 222));
            logoGroup = TOBUI.Group(logoRt);
            var logo = logoRt.gameObject.AddComponent<Image>();
            logo.sprite = skin.logo; logo.preserveAspect = true; logo.raycastTarget = false;

            // opciones centradas en el primer tercio de la pantalla
            var col = TOBUI.Rect("Menu", c).Stretch();
            menuGroup = TOBUI.Group(col);
            float x = 640f - 280f, y = -400f, step = 76f;
            Vector2 a = new(0, 1);
            continueI = TOBUI.MenuItem(col, skin, "menu.continue", 34, a, new Vector2(x, y), Continue);
            newI = TOBUI.MenuItem(col, skin, "menu.new", 34, a, new Vector2(x, y - step), NewGame);
            loadI = TOBUI.MenuItem(col, skin, "menu.load", 34, a, new Vector2(x, y - step * 2), OpenLoad);
            optionsI = TOBUI.MenuItem(col, skin, "menu.options", 34, a, new Vector2(x, y - step * 3), OpenOptions);
            creditsI = TOBUI.MenuItem(col, skin, "menu.credits", 34, a, new Vector2(x, y - step * 4), OpenCredits);
            quitI = TOBUI.MenuItem(col, skin, "menu.quit", 34, a, new Vector2(x, y - step * 5), AskQuit);
            items.AddRange(new Selectable[] { continueI, newI, loadI, optionsI, creditsI, quitI });
            TOBMenuHorror.Build(terror, skin, skin.background ? raw.texture : null, logoRt, menuGroup);
            var ver = TOBUI.Text(c, "Version", skin.regular, 18, new Color(0.5f, 0.5f, 0.5f), TextAnchor.LowerRight, 0.1f);
            ver.text = "v" + Application.version; ver.rectTransform.Place(new Vector2(1, 0), new Vector2(-30, 20), new Vector2(400, 30));

            // opciones
            options = TOBOptionsPanel.Build(c, skin, new Vector2(-370, -10), () => { state = State.Main; ShowMain(optionsI); });

            // cargar partida
            var lp = TOBUI.Image(c, "Cargar", skin.panel, Color.white).rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(-370, -60), new Vector2(900, 420));
            loadGroup = TOBUI.Group(lp);
            var lt = TOBUI.LocText(lp, "Titulo", "load.title", skin.bold, 36, TOBUI.TextGray, TextAnchor.MiddleCenter, 0.22f);
            lt.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -34), new Vector2(860, 60));
            TOBUI.Line(lp, skin, -110, 40, 40);
            slotI = TOBUI.MenuItem(lp, skin, "load.slot", 26, new Vector2(0.5f, 1), new Vector2(0, -150), Continue, 0.08f);
            slotI.GetComponent<RectTransform>().sizeDelta = new Vector2(820, 60);
            slotText = slotI.label;
            Destroy(slotText.GetComponent<TOBLocText>());
            emptyText = TOBUI.LocText(lp, "Vacio", "load.empty", skin.regular, 26, TOBUI.LabelGray, TextAnchor.MiddleCenter, 0.08f);
            emptyText.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -150), new Vector2(820, 60));
            var lb = TOBUI.MenuItem(lp, skin, "opt.back", 27, new Vector2(0.5f, 0), new Vector2(0, 30), CloseLoad, 0.16f);
            lb.GetComponent<RectTransform>().sizeDelta = new Vector2(260, 60);
            TOBUI.ChainVertical(new Selectable[] { slotI, lb });
            lp.gameObject.SetActive(false);

            // créditos
            var cr = TOBUI.Rect("Creditos", c).Stretch();
            creditsGroup = TOBUI.Group(cr);
            TOBLoadingHorror.Build(cr, skin, true);      // fondo de cinta de terror detrás de los nombres
            creditsContent = TOBUI.Rect("Contenido", cr).Place(new Vector2(0.5f, 0), Vector2.zero, new Vector2(1000, 10));
            BuildCredits();
            cr.gameObject.SetActive(false);

            // pantalla de carga
            var ld = TOBUI.Rect("Carga", c).Stretch();
            loadingGroup = TOBUI.Group(ld);
            loadingHorror = TOBLoadingHorror.Build(ld, skin);
            ld.gameObject.SetActive(false);

            // aviso inicial
            var sg = TOBUI.Rect("Aviso", c).Stretch();
            splashGroup = TOBUI.Group(sg);
            sg.gameObject.AddComponent<Image>().color = Color.black;
            var warn = TOBUI.LocText(sg, "Texto", "splash.warning", skin.regular, 30, TOBUI.TextGray, TextAnchor.MiddleCenter, 0.06f);
            warn.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(1700, 200));
            warn.lineSpacing = 1.4f;
            var skip = TOBUI.LocText(sg, "Saltar", "splash.skip", skin.regular, 20, new Color(0.45f, 0.45f, 0.45f), TextAnchor.MiddleCenter, 0.2f, true);
            skip.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 70), new Vector2(900, 40));
            sg.gameObject.SetActive(false);

            // negro para fundidos (encima de todo)
            black = TOBUI.Image(c, "Negro", skin.white, Color.black, false);
            black.rectTransform.Stretch();
            black.raycastTarget = true;
        }

        private void BuildCredits()
        {
            const string Autor = "JOSÉ YANARICO";
            var lines = new List<(string text, bool loc, int size, bool bold, float gapAfter)>
            {
                ("TURN OF BLOOD", false, 76, true, 16),
                ("cr.game", true, 24, false, 150),
                ("cr.by", true, 24, false, 14), (Autor, false, 54, true, 140),
                ("cr.direction", true, 22, false, 8), (Autor, false, 32, true, 70),
                ("cr.story", true, 22, false, 8), (Autor, false, 32, true, 70),
                ("cr.character", true, 22, false, 8), (Autor, false, 32, true, 70),
                ("cr.world", true, 22, false, 8), (Autor, false, 32, true, 70),
                ("cr.code", true, 22, false, 8), (Autor, false, 32, true, 70),
                ("cr.sound", true, 22, false, 8), (Autor, false, 32, true, 8), ("Sonniss GDC Game Audio · Mixkit", false, 22, false, 8), ("Piper TTS · LibriTTS-R (CC BY 4.0)", false, 22, false, 8), ("Little Robot Sound Factory — littlerobotsoundfactory.com (CC BY 3.0)", false, 22, false, 8), ("Freesound (CC0): DigestContent · Yin_Yang_Jake007 · Splushionsindasky · joseppujol", false, 22, false, 120),
                ("cr.tools", true, 22, false, 8), ("Unity 6  ·  Blender 5  ·  Tripo", false, 28, true, 8), ("Claude  ·  Codex", false, 28, true, 70),
                ("cr.font", true, 22, false, 8), ("Courier Prime — Alan Dague-Greene (SIL OFL 1.1)", false, 24, true, 200),
                ("cr.warn", true, 28, false, 60),
                ("cr.thanks", true, 38, true, 0),
            };
            float y = 0;
            for (int i = lines.Count - 1; i >= 0; i--)   // de abajo arriba
            {
                var l = lines[i];
                Text t = l.loc ? TOBUI.LocText(creditsContent, "Linea", l.text, l.bold ? skin.bold : skin.regular, l.size, l.bold ? new Color(0.95f, 0.95f, 0.95f) : TOBUI.LabelGray, TextAnchor.MiddleCenter, l.bold ? 0.12f : 0.06f, l.bold)
                                : TOBUI.Text(creditsContent, "Linea", l.bold ? skin.bold : skin.regular, l.size, new Color(0.95f, 0.95f, 0.95f), TextAnchor.MiddleCenter, 0.12f);
                if (!l.loc) t.text = l.text;
                y += l.gapAfter;
                if (l.text == Autor || l.text == "TURN OF BLOOD") t.color = new Color(0.78f, 0.07f, 0.05f);
                t.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, y), new Vector2(1000, l.size * 1.5f));
                y += l.size * 1.5f;
            }
            // lo primero que sube: «Mi equipo» y su foto
            var team = Resources.Load<Texture2D>("TOBCreditos/equipo");
            if (team)
            {
                y += 170f;
                var rt = TOBUI.Rect("Foto_Equipo", creditsContent).Place(new Vector2(0.5f, 0), new Vector2(0, y), new Vector2(660, 660));
                var img = rt.gameObject.AddComponent<RawImage>(); img.texture = team; img.raycastTarget = false;
                y += 660f + 34f;
                var head = TOBUI.LocText(creditsContent, "Linea", "cr.myteam", skin.bold, 48, new Color(0.78f, 0.07f, 0.05f), TextAnchor.MiddleCenter, 0.2f, true);
                head.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, y), new Vector2(1000, 72));
                y += 72f;
            }
            creditsContent.sizeDelta = new Vector2(1000, y);
            creditsContent.pivot = new Vector2(0.5f, 1f);   // empieza justo debajo de la pantalla
        }

        // ------------------------------------------------------------ flujo
        private IEnumerator Intro()
        {
            busy = true;
            SetGroup(menuGroup, 0f, false); SetGroup(logoGroup, 0f, false);
            black.color = Color.black;
            if (!splashShown)
            {
                splashShown = true;
                state = State.Splash;
                splashGroup.gameObject.SetActive(true);
                splashGroup.alpha = 0f;
                black.color = Color.clear;
                yield return Fade(splashGroup, 0f, 1f, 1.2f);
                float t = 0f;
                while (t < 4.5f && !AnyKey()) { t += Time.unscaledDeltaTime; yield return null; }
                yield return Fade(splashGroup, 1f, 0f, 0.9f);
                splashGroup.gameObject.SetActive(false);
                black.color = Color.black;
                yield return new WaitForSecondsRealtime(0.4f);
            }
            state = State.Main;
            RefreshContinue();
            TOBUIAudio.Ambience(0.6f, 2.5f);
            yield return FadeBlack(1f, 0f, 1.6f);
            yield return Fade(logoGroup, 0f, 1f, 0.8f);
            SetGroup(menuGroup, 0f, true);
            yield return Fade(menuGroup, 0f, 1f, 0.6f);
            busy = false;
            TOBUIAudio.Suppress();
            (TOBSave.Exists ? continueI : newI).Select();
        }

        private void RefreshContinue()
        {
            bool has = TOBSave.Exists;
            continueI.gameObject.SetActive(has);
            TOBUI.ChainVertical(items);
        }

        private void ShowMain(Selectable select)
        {
            TOBUIAudio.Suppress();
            SetGroup(menuGroup, 1f, true); SetGroup(logoGroup, 1f, false);
            RefreshContinue();
            if (select && select.gameObject.activeSelf) select.Select(); else newI.Select();
        }

        private void HideMain() { SetGroup(menuGroup, 0f, false); SetGroup(logoGroup, 0f, false); }

        private void Update()
        {
            if (state == State.Main && !busy)
            {
                // si el ratón deja la selección vacía, las flechas la recuperan
                var es = UnityEngine.EventSystems.EventSystem.current;
                var k = UnityEngine.InputSystem.Keyboard.current;
                if (es && !es.currentSelectedGameObject && k != null && (k.upArrowKey.wasPressedThisFrame || k.downArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame))
                    (TOBSave.Exists ? continueI : newI).Select();
            }
            if (state == State.Load && TOBUIStack.Top == this && TOBUIStack.TakeEscape()) { TOBUIAudio.Back(); CloseLoad(); }
        }

        private void Continue()
        {
            if (busy || !TOBSave.Exists) return;
            TOBSave.LoadPending = true;
            StartCoroutine(LoadGame());
        }

        private void NewGame()
        {
            if (busy) return;
            if (TOBSave.Exists)
                TOBDialog.Show(canvas.transform, skin, "dlg.new.title", "dlg.new.text", () => { TOBSave.Delete(); TOBSave.LoadPending = false; StartCoroutine(IntroThenLoad()); }, null, menuGroup);
            else { TOBSave.LoadPending = false; StartCoroutine(IntroThenLoad()); }
        }

        // partida nueva: primero la intro cinemática (Continuar va directo al juego)
        private IEnumerator IntroThenLoad()
        {
            busy = true; state = State.Loading;
            SetGroup(menuGroup, menuGroup.alpha, false);
            TOBUIAudio.Ambience(0f, 0.8f);
            yield return FadeBlack(0f, 1f, 0.8f);
            SetGroup(menuGroup, 0f, false); SetGroup(logoGroup, 0f, false);
            // se apagan la lluvia, los susurros y el video de fondo del menú para que solo suene la intro
            var terror = canvas.GetComponentInChildren<TOBMenuHorror>();
            if (terror) terror.gameObject.SetActive(false);
            if (TryGetComponent(out VideoPlayer background)) background.Pause();
            yield return TOBIntroVideo.Play(skin);
            yield return LoadGame(true);
        }

        private void OpenLoad()
        {
            if (busy) return;
            state = State.Load;
            HideMain();
            loadGroup.gameObject.SetActive(true);
            bool has = TOBSave.Exists;
            slotI.gameObject.SetActive(has); emptyText.gameObject.SetActive(!has);
            if (has) slotText.text = string.Format(TOBLoc.T("load.slot"), TOBSave.Date, TOBSave.Night).ToUpperInvariant();
            TOBUIStack.Push(this);
            var back = loadGroup.transform.Find("Opcion_opt.back").GetComponent<Selectable>();
            TOBUI.ChainVertical(new Selectable[] { slotI, back });
            (has ? slotI : back).Select();
        }

        private void CloseLoad()
        {
            TOBUIStack.Pop(this);
            loadGroup.gameObject.SetActive(false);
            state = State.Main;
            ShowMain(loadI);
        }

        private void OpenOptions()
        {
            if (busy) return;
            state = State.Options;
            HideMain();
            options.Open();
        }

        private void OpenCredits()
        {
            if (busy) return;
            StartCoroutine(Credits());
        }

        private IEnumerator Credits()
        {
            busy = true; state = State.Credits;
            yield return Fade(menuGroup, 1f, 0f, 0.5f);
            SetGroup(menuGroup, 0f, false);
            yield return Fade(logoGroup, 1f, 0f, 0.5f);
            creditsGroup.gameObject.SetActive(true); creditsGroup.alpha = 1f;
            float h = creditsContent.sizeDelta.y;
            float y = 0f, speed = 60f;
            creditsContent.anchoredPosition = new Vector2(0, 0);
            yield return null;
            var k = UnityEngine.InputSystem.Keyboard.current;
            var m = UnityEngine.InputSystem.Mouse.current;
            while (y < h + 1080f + 40f)
            {
                y += speed * Time.unscaledDeltaTime;
                creditsContent.anchoredPosition = new Vector2(0, y);
                if ((k != null && (k.escapeKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame)) ||
                    (m != null && (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame))) { TOBUIAudio.Back(); break; }
                yield return null;
            }
            yield return Fade(creditsGroup, 1f, 0f, 0.5f);
            creditsGroup.gameObject.SetActive(false);
            state = State.Main;
            yield return Fade(logoGroup, 0f, 1f, 0.5f);
            SetGroup(menuGroup, 0f, true);
            yield return Fade(menuGroup, 0f, 1f, 0.4f);
            busy = false;
            ShowMain(creditsI);
        }

        private void AskQuit()
        {
            if (busy) return;
            TOBDialog.Show(canvas.transform, skin, "dlg.quit.title", "dlg.quit.text", Quit, null, menuGroup);
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private IEnumerator LoadGame(bool alreadyBlack = false)
        {
            busy = true; state = State.Loading;
            SetGroup(menuGroup, menuGroup.alpha, false);
            TOBUIAudio.Ambience(0f, 2.5f);
            if (!alreadyBlack) yield return FadeBlack(0f, 1f, 0.8f);
            SetGroup(menuGroup, 0f, false); SetGroup(logoGroup, 0f, false);
            loadingGroup.gameObject.SetActive(true); loadingGroup.alpha = 1f;
            Cursor.visible = false;
            loadingHorror.Begin();
            yield return FadeBlack(1f, 0f, 0.6f);
            float t0 = Time.unscaledTime;
            AsyncOperation op = Application.CanStreamedLevelBeLoaded(gameScene) ? SceneManager.LoadSceneAsync(gameScene) : null;
            if (op == null)
            {
                Debug.LogError($"[TOBMainMenu] La escena '{gameScene}' no está en Build Settings.");
                yield return new WaitForSecondsRealtime(1.5f);
                yield return FadeBlack(0f, 1f, 0.4f);
                loadingGroup.gameObject.SetActive(false);
                Cursor.visible = true; busy = false; state = State.Main;
                yield return FadeBlack(1f, 0f, 0.6f);
                ShowMain(newI);
                yield break;
            }
            op.allowSceneActivation = false;
            // mínimo 9 s para que la secuencia se vea; con una tecla (pasados 3 s) se salta si ya está cargado
            while (op.progress < 0.9f || (Time.unscaledTime - t0 < 9f && !(Time.unscaledTime - t0 > 3f && AnyKey())))
            {
                loadingHorror.SetProgress(Mathf.Min(op.progress / 0.9f, (Time.unscaledTime - t0) / 9f));
                yield return null;
            }
            loadingHorror.SetProgress(1f);
            yield return new WaitForSecondsRealtime(0.35f);
            yield return FadeBlack(0f, 1f, 0.7f);
            op.allowSceneActivation = true;
        }

        // ------------------------------------------------------------ utilidades
        private static bool AnyKey()
        {
            var k = UnityEngine.InputSystem.Keyboard.current; var m = UnityEngine.InputSystem.Mouse.current;
            return (k != null && k.anyKey.wasPressedThisFrame) || (m != null && m.leftButton.wasPressedThisFrame);
        }

        private static void SetGroup(CanvasGroup g, float alpha, bool interactive)
        {
            g.alpha = alpha; g.interactable = interactive; g.blocksRaycasts = interactive;
        }

        private static IEnumerator Fade(CanvasGroup g, float from, float to, float time)
        {
            for (float t = 0; t < time; t += Time.unscaledDeltaTime) { g.alpha = Mathf.Lerp(from, to, t / time); yield return null; }
            g.alpha = to;
        }

        private IEnumerator FadeBlack(float from, float to, float time)
        {
            black.raycastTarget = true;
            for (float t = 0; t < time; t += Time.unscaledDeltaTime) { black.color = new Color(0, 0, 0, Mathf.Lerp(from, to, t / time)); yield return null; }
            black.color = new Color(0, 0, 0, to);
            black.raycastTarget = to > 0.01f;
        }
    }
}

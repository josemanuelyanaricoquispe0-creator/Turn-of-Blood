using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TurnOfBlood.UI
{
    /// <summary>
    /// Menú de pausa (Esc): Volver al juego / Opciones / Guardar y salir, más la confirmación «¿Salir?».
    /// Se crea solo en cualquier escena que tenga a Mateo; al continuar, Mateo empieza en su garita (refugio)
    /// y muestra las indicaciones del principio.
    /// </summary>
    public sealed class TOBPauseMenu : MonoBehaviour
    {
        private TOBUISkin skin;
        private MateoPlayerController player;
        private Canvas canvas;
        private CanvasGroup pauseGroup;
        private Image black;
        private Text hint;
        private TOBOptionsPanel options;
        private TOBMenuItem resumeI, optionsI, quitI;
        private bool paused, leaving;

        /// <summary>Texto de la tarjeta «NOCHE n» mientras se muestra (vacío el resto del tiempo).</summary>
        public static string CardText { get; private set; } = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            SceneManager.sceneLoaded += (s, m) => TryAttach(s);
            TryAttach(SceneManager.GetActiveScene());
        }

        private static void TryAttach(Scene s)
        {
            if (s.name == TOBSave.MenuScene) return;
            if (FindFirstObjectByType<TOBPauseMenu>()) return;
            var p = FindFirstObjectByType<MateoPlayerController>();
            if (!p || !TOBUISkin.Load()) return;
            new GameObject("TOB_Menu_Pausa").AddComponent<TOBPauseMenu>().player = p;
        }

        private void Awake()
        {
            skin = TOBUISkin.Load();
            Time.timeScale = 1f;
            AudioListener.pause = false;
            MateoPlayerController.MenuOpen = false;
            MateoPlayerController.EscHandledByMenu = true;
            TOBUIStack.Clear();
            TOBUI.EnsureEventSystem();
            Build();
        }

        private IEnumerator Start()
        {
            if (!player) player = FindFirstObjectByType<MateoPlayerController>();
            bool loaded = false;
            if (TOBSave.LoadPending && player)
            {
                // el refugio de Mateo es la garita: al continuar se empieza ahí (donde ya está en la escena)
                TOBSave.LoadPending = false;
                loaded = true;
            }
            if (loaded) yield return NightCard();
            // fundido desde negro
            for (float t = 0; t < 1.5f; t += Time.unscaledDeltaTime) { black.color = new Color(0, 0, 0, 1f - t / 1.5f); yield return null; }
            black.color = Color.clear;
            black.gameObject.SetActive(false);
            if (!loaded && TOBSettings.ShowTutorials) StartCoroutine(Hints());
        }

        // al continuar: negro, «NOCHE 2» y las horas del turno, y recién entonces se ve la garita
        private IEnumerator NightCard()
        {
            MateoPlayerController.MenuOpen = true;
            Transform c = canvas.transform;
            var title = TOBUI.Text(c, "Noche_Titulo", skin.bold, 96, new Color(0.95f, 0.93f, 0.88f, 0f), TextAnchor.MiddleCenter, 0.22f);
            title.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 30), new Vector2(1600, 150));
            var hours = TOBUI.Text(c, "Noche_Horas", skin.regular, 34, new Color(0.7f, 0.7f, 0.7f, 0f), TextAnchor.MiddleCenter, 0.3f);
            hours.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, -65), new Vector2(1600, 60));
            title.text = string.Format(TOBLoc.T("night.title"), TOBSave.Night); hours.text = TOBLoc.T("night.hours");
            CardText = title.text;
            var low = Resources.Load<AudioClip>("TOBSonidos/Monstruos/Susto_Bajo_B");
            if (low) { var a = gameObject.AddComponent<AudioSource>(); a.spatialBlend = 0f; a.playOnAwake = false; a.PlayOneShot(low, 0.55f); }
            for (float t = 0f; t < 0.9f; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.9f;
                title.color = new Color(0.95f, 0.93f, 0.88f, k); hours.color = new Color(0.7f, 0.7f, 0.7f, k * 0.9f);
                yield return null;
            }
            title.color = new Color(0.95f, 0.93f, 0.88f, 1f); hours.color = new Color(0.7f, 0.7f, 0.7f, 0.9f);
            yield return new WaitForSecondsRealtime(2.4f);
            for (float t = 0f; t < 0.7f; t += Time.unscaledDeltaTime)
            {
                float k = 1f - t / 0.7f;
                title.color = new Color(0.95f, 0.93f, 0.88f, k); hours.color = new Color(0.7f, 0.7f, 0.7f, k * 0.9f);
                yield return null;
            }
            Destroy(title.gameObject); Destroy(hours.gameObject);
            CardText = "";
            MateoPlayerController.MenuOpen = false;
        }

        private void OnDestroy()
        {
            CardText = "";
            MateoPlayerController.EscHandledByMenu = false;
            MateoPlayerController.MenuOpen = false;
            if (paused) { Time.timeScale = 1f; AudioListener.pause = false; }
            TOBUIStack.Clear();
        }

        private void Build()
        {
            canvas = TOBUI.Canvas("Pausa_Canvas", 200);
            canvas.transform.SetParent(transform, false);
            Transform c = canvas.transform;

            // indicaciones arriba, centradas
            hint = TOBUI.Text(c, "Indicacion", skin.bold, 27, new Color(0.95f, 0.95f, 0.95f, 0f), TextAnchor.MiddleCenter, 0.05f);
            hint.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -110), new Vector2(1700, 60));
            var o = hint.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, 0.6f);

            var root = TOBUI.Rect("Pausa", c).Stretch();
            pauseGroup = TOBUI.Group(root);
            var dim = root.gameObject.AddComponent<Image>();
            dim.color = new Color(0, 0, 0, 0.62f);
            var panel = TOBUI.Image(root, "Panel", skin.panel, Color.white).rectTransform;
            panel.Place(new Vector2(0.5f, 0.5f), new Vector2(-320, 0), new Vector2(620, 340));
            resumeI = TOBUI.MenuItem(panel, skin, "pause.resume", 32, new Vector2(0.5f, 1), new Vector2(0, -40), Resume);
            optionsI = TOBUI.MenuItem(panel, skin, "pause.options", 32, new Vector2(0.5f, 1), new Vector2(0, -130), OpenOptions);
            quitI = TOBUI.MenuItem(panel, skin, "pause.savequit", 32, new Vector2(0.5f, 1), new Vector2(0, -220), AskQuit);
            TOBUI.ChainVertical(new Selectable[] { resumeI, optionsI, quitI });
            options = TOBOptionsPanel.Build(root, skin, new Vector2(-370, -10), () => { panel.gameObject.SetActive(true); optionsI.Select(); });
            root.gameObject.SetActive(false);

            black = TOBUI.Image(c, "Negro", skin.white, Color.black, false);
            black.rectTransform.Stretch();
        }

        private void Update()
        {
            if (leaving) return;
            if (TOBPlayerDeath.Active) { if (hint) hint.gameObject.SetActive(false); return; }   // muerto: solo la pantalla de muerte
            if (!TOBUIStack.Empty) return;           // un diálogo u Opciones tiene el Esc
            if (TOBUIStack.TakeEscape()) { if (paused) { TOBUIAudio.Back(); Resume(); } else { TOBUIAudio.Accept(); Pause(); } }
        }

        public void Pause()
        {
            if (paused || !player) return;
            paused = true;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            MateoPlayerController.MenuOpen = true;
            player.ReleaseControl();
            pauseGroup.gameObject.SetActive(true);
            resumeI.transform.parent.gameObject.SetActive(true);
            resumeI.Select();
        }

        public void Resume()
        {
            if (!paused) return;
            paused = false;
            pauseGroup.gameObject.SetActive(false);
            UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
            Time.timeScale = 1f;
            AudioListener.pause = false;
            MateoPlayerController.MenuOpen = false;
            if (player) player.ResumeControl();
        }

        private void OpenOptions()
        {
            resumeI.transform.parent.gameObject.SetActive(false);
            options.Open();
        }

        private void AskQuit() =>
            TOBDialog.Show(canvas.transform, skin, "dlg.savequit.title", "dlg.savequit.text", () => StartCoroutine(SaveAndQuit()), null, TOBUI.Group((RectTransform)resumeI.transform.parent));

        private IEnumerator SaveAndQuit()
        {
            leaving = true;
            if (player) TOBSave.Save(player.transform.position + Vector3.up * 0.05f, player.Yaw);
            black.gameObject.SetActive(true);
            for (float t = 0; t < 0.8f; t += Time.unscaledDeltaTime) { black.color = new Color(0, 0, 0, t / 0.8f); yield return null; }
            black.color = Color.black;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            MateoPlayerController.MenuOpen = false;
            if (Application.CanStreamedLevelBeLoaded(TOBSave.MenuScene)) SceneManager.LoadScene(TOBSave.MenuScene);
            else { Debug.LogWarning("[TOBPauseMenu] El menú principal no está en Build Settings."); leaving = false; black.gameObject.SetActive(false); Resume(); }
        }

        private IEnumerator Hints()
        {
            string[] keys = { "tip.move", "tip.light", "tip.camera", "tip.battery", "tip.jump" };
            yield return new WaitForSeconds(2f);
            foreach (string k in keys)
            {
                hint.text = TOBLoc.T(k);
                for (float t = 0; t < 0.6f; t += Time.deltaTime) { hint.color = new Color(0.95f, 0.95f, 0.95f, t / 0.6f); yield return null; }
                yield return new WaitForSeconds(5f);
                for (float t = 0; t < 0.6f; t += Time.deltaTime) { hint.color = new Color(0.95f, 0.95f, 0.95f, 1f - t / 0.6f); yield return null; }
                hint.color = Color.clear;
                yield return new WaitForSeconds(1.5f);
                if (!TOBSettings.ShowTutorials) yield break;
            }
        }
    }
}

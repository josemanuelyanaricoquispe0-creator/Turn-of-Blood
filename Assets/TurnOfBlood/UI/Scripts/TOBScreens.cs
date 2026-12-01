using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TurnOfBlood.UI
{
    /// <summary>Pila de pantallas abiertas: solo la de arriba responde a Esc, y una sola vez por fotograma.</summary>
    public static class TOBUIStack
    {
        private static readonly List<MonoBehaviour> Stack = new();
        private static int consumedFrame = -1;
        public static MonoBehaviour Top => Stack.Count > 0 ? Stack[^1] : null;
        public static bool Empty => Stack.Count == 0;
        public static void Push(MonoBehaviour m) { Stack.Remove(m); Stack.Add(m); }
        public static void Pop(MonoBehaviour m) => Stack.Remove(m);
        public static void Clear() => Stack.Clear();

        /// <summary>true si se pulsó Esc este fotograma y nadie lo ha usado todavía (lo marca como usado).</summary>
        public static bool TakeEscape()
        {
            var k = Keyboard.current;
            if (k == null || !k.escapeKey.wasPressedThisFrame || consumedFrame == Time.frameCount) return false;
            consumedFrame = Time.frameCount;
            return true;
        }
    }

    /// <summary>Ventana de confirmación pequeña: título, texto y Sí / No (la activa en cápsula).</summary>
    public sealed class TOBDialog : MonoBehaviour
    {
        private Action onYes, onNo;
        private GameObject previous;
        private CanvasGroup hidden;

        public static TOBDialog Show(Transform canvas, TOBUISkin skin, string titleKey, string textKey, Action yes, Action no, CanvasGroup hide = null)
        {
            var root = TOBUI.Rect("Dialogo", canvas).Stretch();
            var dim = root.gameObject.AddComponent<Image>();
            dim.color = new Color(0, 0, 0, 0.55f);   // bloquea los clics de detrás
            var panel = TOBUI.Image(root, "Panel", skin.panel, Color.white);
            panel.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(-180, 0), new Vector2(700, 330));
            TOBUI.Image(panel.transform, "Opaco", skin.panel, Color.white).rectTransform.Stretch();   // doble capa: casi opaco
            var title = TOBUI.LocText(panel.transform, "Titulo", titleKey, skin.bold, 38, TOBUI.TextGray, TextAnchor.MiddleCenter, 0.22f);
            title.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0, -40), new Vector2(660, 60));
            TOBUI.Line(panel.transform, skin, -112, 40, 40);
            var text = TOBUI.LocText(panel.transform, "Texto", textKey, skin.regular, 25, TOBUI.LabelGray, TextAnchor.MiddleCenter, 0.04f);
            text.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0, -130), new Vector2(640, 80));
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            var d = root.gameObject.AddComponent<TOBDialog>();
            d.onYes = yes; d.onNo = no; d.hidden = hide;
            if (hide) hide.alpha = 0f;
            var yesI = TOBUI.MenuItem(panel.transform, skin, "dlg.yes", 32, new Vector2(0.5f, 0f), new Vector2(-150, 40), () => d.Close(true));
            var noI = TOBUI.MenuItem(panel.transform, skin, "dlg.no", 32, new Vector2(0.5f, 0f), new Vector2(150, 40), () => d.Close(false));
            yesI.GetComponent<RectTransform>().sizeDelta = noI.GetComponent<RectTransform>().sizeDelta = new Vector2(260, 64);
            TOBUI.ChainHorizontal(new Selectable[] { yesI, noI });
            d.previous = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            TOBUIAudio.Dialog();
            TOBUIStack.Push(d);
            noI.Select();
            return d;
        }

        private void Update() { if (TOBUIStack.Top == this && TOBUIStack.TakeEscape()) { TOBUIAudio.Back(); Close(false); } }

        private void Close(bool yes)
        {
            if (hidden) hidden.alpha = 1f;
            CloseInner(yes);
        }

        private void CloseInner(bool yes)
        {
            TOBUIStack.Pop(this);
            if (previous && previous.activeInHierarchy) EventSystem.current?.SetSelectedGameObject(previous);
            Destroy(gameObject);
            (yes ? onYes : onNo)?.Invoke();
        }
    }

    /// <summary>Panel de opciones: pestañas General / Gráficos / Controles y pie Atrás / Restaurar / Aplicar.</summary>
    public sealed class TOBOptionsPanel : MonoBehaviour
    {
        private TOBUISkin skin;
        private Action onClose;
        private readonly List<TOBMenuItem> tabs = new();
        private readonly List<RectTransform> pages = new();
        private readonly List<List<Selectable>> pageRows = new();
        private TOBMenuItem backI, resetI, applyI;
        private int tab;
        private int startLanguage;

        // controles
        private TOBSelector language, quality, shadows, resolution, gamma;
        private TOBCheck tutorials, invertY, subtitles, vsync, fullscreen;
        private TOBBar sensitivity, volume;
        private readonly List<TOBSelector> selectors = new();
        private List<Resolution> resList;

        private const float RowH = 68f;

        public static TOBOptionsPanel Build(Transform canvas, TOBUISkin skin, Vector2 pos, Action onClose)
        {
            var root = TOBUI.Rect("Opciones", canvas).Place(new Vector2(0.5f, 0.5f), pos, new Vector2(1000, 900));
            TOBUI.Image(root, "Fondo", skin.panel, Color.white).rectTransform.Stretch();
            var p = root.gameObject.AddComponent<TOBOptionsPanel>();
            p.skin = skin; p.onClose = onClose;
            p.Create(root);
            root.gameObject.SetActive(false);
            return p;
        }

        private void Create(RectTransform root)
        {
            string[] tabKeys = { "opt.general", "opt.graphics", "opt.controls" };
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                var t = TOBUI.MenuItem(root, skin, tabKeys[i], 34, new Vector2(0.5f, 1f), new Vector2((i - 1) * 300, -28), () => ShowTab(k));
                t.GetComponent<RectTransform>().sizeDelta = new Vector2(300, 66);
                tabs.Add(t);
            }
            TOBUI.Line(root, skin, -112, 40, 40);
            for (int i = 0; i < 3; i++)
            {
                var page = TOBUI.Rect("Pagina_" + tabKeys[i], root).Stretch(40, 40, 132, 120);
                pages.Add(page); pageRows.Add(new List<Selectable>());
            }

            // General
            var g = pages[0];
            int r = 0;
            language = Selector(g, 0, r++, "opt.language", TOBLoc.LanguageNames.Length, i => TOBLoc.LanguageNames[i]);
            language.Changed += () => TOBLoc.Language = language.Index;   // se ve al momento
            tutorials = Check(g, 0, r++, "opt.tutorials");
            invertY = Check(g, 0, r++, "opt.invertY");
            sensitivity = Bar(g, 0, r++, "opt.sensitivity", 0.2f, 2.5f, 0.1f);
            subtitles = Check(g, 0, r++, "opt.subtitles");
            volume = Bar(g, 0, r++, "opt.volume", 0f, 1f, 0.05f);

            // Gráficos
            var gr = pages[1];
            r = 0;
            string Lvl(int i) => TOBLoc.T(i switch { 0 => "opt.low", 1 => "opt.medium", _ => "opt.high" });
            quality = Selector(gr, 1, r++, "opt.quality", 3, Lvl);
            shadows = Selector(gr, 1, r++, "opt.shadows", 3, i => i == 0 ? TOBLoc.T("opt.off") : Lvl(i));
            vsync = Check(gr, 1, r++, "opt.vsync");
            fullscreen = Check(gr, 1, r++, "opt.fullscreen");
            resList = TOBSettings.Resolutions();
            resolution = Selector(gr, 1, r++, "opt.resolution", resList.Count, i => TOBSettings.ResolutionLabel(resList[i]));
            gamma = Selector(gr, 1, r++, "opt.gamma", 13, i => (1.6f + i * 0.1f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));

            // Controles (solo lectura)
            var c = pages[2];
            (string a, string k)[] binds =
            {
                ("ctl.forward", "W"), ("ctl.back", "S"), ("ctl.left", "A"), ("ctl.right", "D"),
                ("ctl.run", "#key.shift"), ("ctl.crouch", "#key.ctrl"), ("ctl.jump", "#key.space"),
                ("ctl.flashlight", "1"), ("ctl.light", "F"), ("ctl.camera", "#key.rmb"), ("ctl.lower", "#key.lmb"),
                ("ctl.camera2", "2"), ("ctl.zoom", "#key.wheel"), ("ctl.battery", "R"), ("ctl.notebook", "3"),
                ("ctl.view", "V"), ("ctl.pause", "#key.esc"),
            };
            for (int i = 0; i < binds.Length; i++)
            {
                float y = -6 - i * 37f;
                var l = TOBUI.LocText(c, "Accion", binds[i].a, skin.regular, 22, TOBUI.LabelGray, TextAnchor.MiddleLeft, 0.06f);
                l.rectTransform.Place(new Vector2(0, 1), new Vector2(20, y), new Vector2(480, 36));
                Text key;
                if (binds[i].k.StartsWith("#")) key = TOBUI.LocText(c, "Tecla", binds[i].k.Substring(1), skin.bold, 22, TOBUI.TextGray, TextAnchor.MiddleRight, 0.06f);
                else { key = TOBUI.Text(c, "Tecla", skin.bold, 22, TOBUI.TextGray, TextAnchor.MiddleRight, 0.06f); key.text = binds[i].k; }
                key.rectTransform.Place(new Vector2(1, 1), new Vector2(-20, y), new Vector2(420, 36));
            }

            // pie
            float fy = 34;
            var footLine = TOBUI.Image(root, "SeparadorPie", skin.white, new Color(0.6f, 0.6f, 0.6f, 0.45f)).rectTransform;
            footLine.anchorMin = new Vector2(0, 0); footLine.anchorMax = new Vector2(1, 0);
            footLine.offsetMin = new Vector2(40, 108); footLine.offsetMax = new Vector2(-40, 109.5f);
            backI = TOBUI.MenuItem(root, skin, "opt.back", 27, new Vector2(0f, 0f), new Vector2(30, fy), Back, 0.16f);
            resetI = TOBUI.MenuItem(root, skin, "opt.reset", 27, new Vector2(0.5f, 0f), new Vector2(0, fy), ResetDefaults, 0.16f);
            applyI = TOBUI.MenuItem(root, skin, "opt.apply", 27, new Vector2(1f, 0f), new Vector2(-30, fy), Apply, 0.16f);
            backI.GetComponent<RectTransform>().sizeDelta = applyI.GetComponent<RectTransform>().sizeDelta = new Vector2(260, 60);
            resetI.GetComponent<RectTransform>().sizeDelta = new Vector2(420, 60);
            TOBUI.ChainHorizontal(new Selectable[] { backI, resetI, applyI });
            TOBUI.ChainHorizontal(new Selectable[] { tabs[0], tabs[1], tabs[2] });
            TOBLoc.Changed += RefreshSelectors;
        }

        private void OnDestroy() => TOBLoc.Changed -= RefreshSelectors;
        private void RefreshSelectors() { foreach (var s in selectors) s.Refresh(); }

        // ---- filas
        private (RectTransform row, Text label, Image hl) Row(RectTransform page, string key, int index)
        {
            var row = TOBUI.Rect("Fila_" + key, page);
            row.anchorMin = new Vector2(0, 1); row.anchorMax = new Vector2(1, 1); row.pivot = new Vector2(0.5f, 1);
            row.offsetMin = new Vector2(0, -(index + 1) * RowH); row.offsetMax = new Vector2(0, -index * RowH);
            var hl = TOBUI.Image(row, "Resalte", skin.capsule, new Color(1, 1, 1, 0.55f));
            hl.rectTransform.Stretch(0, 0, 6, 6);
            hl.enabled = false;
            var label = TOBUI.LocText(row, "Etiqueta", key, skin.regular, 26, TOBUI.LabelGray, TextAnchor.MiddleLeft, 0.1f);
            label.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(34, 0), new Vector2(520, RowH));
            return (row, label, hl);
        }

        private T Wire<T>(T ctl, int page, Text label, Image hl, RectTransform row) where T : TOBRowControl
        {
            ctl.transition = Selectable.Transition.None;
            ctl.rowLabel = label; ctl.rowHighlight = hl;
            var hit = row.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);
            ctl.targetGraphic = hit;
            pageRows[page].Add(ctl);
            return ctl;
        }

        private TOBCheck Check(RectTransform page, int p, int index, string key)
        {
            var (row, label, hl) = Row(page, key, index);
            var ctl = Wire(row.gameObject.AddComponent<TOBCheck>(), p, label, hl, row);
            var box = TOBUI.Image(row, "Casilla", skin.box, Color.white);
            box.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(-34, 0), new Vector2(34, 34));
            ctl.mark = TOBUI.Image(box.transform, "Marca", skin.check, Color.white);
            ctl.mark.rectTransform.Stretch(4, 4, 4, 4);
            return ctl;
        }

        private TOBSelector Selector(RectTransform page, int p, int index, string key, int count, Func<int, string> labelOf)
        {
            var (row, label, hl) = Row(page, key, index);
            var ctl = Wire(row.gameObject.AddComponent<TOBSelector>(), p, label, hl, row);
            var box = TOBUI.Image(row, "Caja", skin.box, Color.white);
            box.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(-34, 0), new Vector2(380, 44));
            ctl.valueText = TOBUI.Text(box.transform, "Valor", skin.bold, 22, TOBUI.TextGray, TextAnchor.MiddleLeft, 0.08f);
            ctl.valueText.rectTransform.Stretch(16, 44, 0, 0);
            var arrow = TOBUI.Image(box.transform, "Flecha", skin.arrow, Color.white, false);
            arrow.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(-14, 0), new Vector2(18, 12));
            ctl.count = count; ctl.labelOf = labelOf;
            selectors.Add(ctl);
            return ctl;
        }

        private TOBBar Bar(RectTransform page, int p, int index, string key, float min, float max, float step)
        {
            var (row, label, hl) = Row(page, key, index);
            var ctl = Wire(row.gameObject.AddComponent<TOBBar>(), p, label, hl, row);
            var track = TOBUI.Image(row, "Linea", skin.white, new Color(0.75f, 0.75f, 0.75f, 0.9f)).rectTransform;
            track.Place(new Vector2(1, 0.5f), new Vector2(-40, 0), new Vector2(370, 2));
            var handle = TOBUI.Image(track, "Tirador", skin.white, new Color(0.92f, 0.92f, 0.92f)).rectTransform;
            handle.anchorMin = handle.anchorMax = new Vector2(0, 0.5f); handle.pivot = new Vector2(0.5f, 0.5f);
            handle.sizeDelta = new Vector2(10, 26);
            ctl.track = track; ctl.handle = handle; ctl.min = min; ctl.max = max; ctl.step = step;
            return ctl;
        }

        // ---- abrir / cerrar
        public void Open()
        {
            TOBUIAudio.Suppress();
            gameObject.SetActive(true);
            TOBUIStack.Push(this);
            startLanguage = TOBSettings.Language;
            LoadValues();
            ShowTab(0);
            tabs[0].Select();
        }

        private void LoadValues()
        {
            language.Index = TOBSettings.Language;
            tutorials.Value = TOBSettings.ShowTutorials;
            invertY.Value = TOBSettings.InvertY;
            sensitivity.Value = TOBSettings.Sensitivity;
            subtitles.Value = TOBSettings.Subtitles;
            volume.Value = TOBSettings.Volume;
            quality.Index = TOBSettings.Quality;
            shadows.Index = TOBSettings.Shadows;
            vsync.Value = TOBSettings.VSync;
            fullscreen.Value = TOBSettings.Fullscreen;
            resolution.Index = TOBSettings.CurrentResolutionIndex();
            gamma.Index = Mathf.RoundToInt((TOBSettings.Gamma - 1.6f) / 0.1f);
        }

        private void ShowTab(int i)
        {
            tab = i;
            for (int k = 0; k < pages.Count; k++) { pages[k].gameObject.SetActive(k == i); tabs[k].keepActive = k == i; }
            // navegación: pestañas ↔ filas ↔ pie
            var rows = pageRows[i];
            TOBUI.ChainVertical(rows, false);
            Selectable first = rows.Count > 0 ? rows[0] : backI, last = rows.Count > 0 ? rows[^1] : (Selectable)tabs[i];
            foreach (var t in tabs) { var n = t.navigation; n.selectOnDown = first; n.selectOnUp = null; t.navigation = n; }
            if (rows.Count > 0)
            {
                var n0 = rows[0].navigation; n0.selectOnUp = tabs[i]; rows[0].navigation = n0;
                var nl = rows[^1].navigation; nl.selectOnDown = applyI; rows[^1].navigation = nl;
            }
            foreach (var f in new Selectable[] { backI, resetI, applyI }) { var n = f.navigation; n.selectOnUp = last; n.selectOnDown = null; f.navigation = n; }
        }

        private void Update()
        {
            if (TOBUIStack.Top != this) return;
            if (TOBUIStack.TakeEscape()) { TOBUIAudio.Back(); Back(); return; }
            // Q / E cambian de pestaña, como en muchos juegos
            var k = Keyboard.current;
            if (k != null && k.qKey.wasPressedThisFrame) { TOBUIAudio.Change(); TOBUIAudio.Suppress(); ShowTab((tab + 2) % 3); tabs[tab].Select(); }
            if (k != null && k.eKey.wasPressedThisFrame) { TOBUIAudio.Change(); TOBUIAudio.Suppress(); ShowTab((tab + 1) % 3); tabs[tab].Select(); }
        }

        private void Apply()
        {
            TOBSettings.Language = language.Index;
            TOBSettings.ShowTutorials = tutorials.Value;
            TOBSettings.InvertY = invertY.Value;
            TOBSettings.Sensitivity = sensitivity.Value;
            TOBSettings.Subtitles = subtitles.Value;
            TOBSettings.Volume = volume.Value;
            TOBSettings.Quality = quality.Index;
            TOBSettings.Shadows = shadows.Index;
            TOBSettings.VSync = vsync.Value;
            TOBSettings.Fullscreen = fullscreen.Value;
            TOBSettings.ResolutionIndex = resolution.Index;
            TOBSettings.Gamma = 1.6f + gamma.Index * 0.1f;
            PlayerPrefs.Save();
            TOBSettings.Apply();
            startLanguage = TOBSettings.Language;
            TOBLoc.RaiseChanged();
        }

        private void ResetDefaults()
        {
            TOBSettings.ResetDefaults();
            LoadValues();
            TOBSettings.Apply();
        }

        private void Back()
        {
            if (TOBSettings.Language != startLanguage) TOBLoc.Language = startLanguage;   // descarta lo no aplicado
            TOBUIStack.Pop(this);
            gameObject.SetActive(false);
            onClose?.Invoke();
        }
    }
}

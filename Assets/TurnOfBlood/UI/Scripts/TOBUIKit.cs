using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using UnityEngine.Video;

namespace TurnOfBlood.UI
{

    /// <summary>Separa las letras de un Text (uGUI no lo trae). spacing en em.</summary>
    [RequireComponent(typeof(Text))]
    public sealed class TOBLetterSpacing : BaseMeshEffect
    {
        public float spacing = 0.25f;
        private static readonly List<UIVertex> Verts = new();

        public float ExtraWidth(int chars) { var t = GetComponent<Text>(); return t ? spacing * t.fontSize * Mathf.Max(0, chars - 1) : 0f; }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || Mathf.Approximately(spacing, 0f)) return;
            var text = GetComponent<Text>();
            Verts.Clear();
            vh.GetUIVertexStream(Verts);
            int quads = Verts.Count / 6;
            if (quads == 0) return;
            float px = spacing * text.fontSize;
            var order = new int[quads];
            var cx = new float[quads]; var cy = new float[quads];
            for (int q = 0; q < quads; q++)
            {
                order[q] = q;
                Vector3 a = Verts[q * 6].position, b = Verts[q * 6 + 2].position;
                cx[q] = (a.x + b.x) * 0.5f; cy[q] = (a.y + b.y) * 0.5f;
            }
            float lineTol = text.fontSize * 0.5f;
            Array.Sort(order, (i, j) => Mathf.Abs(cy[i] - cy[j]) > lineTol ? cy[j].CompareTo(cy[i]) : cx[i].CompareTo(cx[j]));
            float align = text.alignment switch
            {
                TextAnchor.UpperCenter or TextAnchor.MiddleCenter or TextAnchor.LowerCenter => 0.5f,
                TextAnchor.UpperRight or TextAnchor.MiddleRight or TextAnchor.LowerRight => 1f,
                _ => 0f
            };
            int start = 0;
            while (start < quads)
            {
                int end = start + 1;
                while (end < quads && Mathf.Abs(cy[order[end]] - cy[order[start]]) <= lineTol) end++;
                int n = end - start;
                float shift = -(n - 1) * px * align;
                for (int k = 0; k < n; k++)
                {
                    int q = order[start + k];
                    float off = k * px + shift;
                    for (int v = 0; v < 6; v++) { var vert = Verts[q * 6 + v]; vert.position.x += off; Verts[q * 6 + v] = vert; }
                }
                start = end;
            }
            vh.Clear();
            vh.AddUIVertexTriangleStream(Verts);
        }
    }

    /// <summary>Opción de menú con cápsula redondeada cuando está seleccionada (ratón o teclado).</summary>
    public sealed class TOBMenuItem : Button
    {
        public Text label;
        public Image capsule;
        public float padding = 70f;
        public bool keepActive;     // pestaña activa
        private float glow;

        protected override void OnEnable() { base.OnEnable(); glow = 0f; Paint(); }

        public override void OnPointerEnter(PointerEventData e) { base.OnPointerEnter(e); if (interactable) Select(); }
        public override void OnSelect(BaseEventData e) { base.OnSelect(e); if (Application.isPlaying) TOBUIAudio.Move(); }

        private void Update()
        {
            if (!Application.isPlaying) return;
            bool sel = EventSystem.current && EventSystem.current.currentSelectedGameObject == gameObject;
            glow = Mathf.MoveTowards(glow, sel || keepActive ? 1f : 0f, Time.unscaledDeltaTime * 8f);
            Paint();
        }

        private void Paint()
        {
            if (!label) return;
            if (capsule)
            {
                var ls = label.GetComponent<TOBLetterSpacing>();
                float w = label.preferredWidth + (ls ? ls.ExtraWidth(label.text.Length) : 0f) + padding;
                var rt = capsule.rectTransform;
                rt.sizeDelta = new Vector2(w, rt.sizeDelta.y);
                capsule.color = new Color(1f, 1f, 1f, glow);
            }
            float c = Mathf.Lerp(0.78f, 0.97f, glow);
            label.color = interactable ? new Color(c, c, c, 1f) : new Color(0.4f, 0.4f, 0.4f, 1f);
        }
    }

    /// <summary>Base de los controles de las filas de opciones: al seleccionarse ilumina su fila.</summary>
    public abstract class TOBRowControl : Selectable
    {
        public Image rowHighlight;
        public Text rowLabel;
        public event Action Changed;
        protected void RaiseChanged() { TOBUIAudio.Change(); Changed?.Invoke(); }

        public override void OnPointerEnter(PointerEventData e) { base.OnPointerEnter(e); if (interactable) Select(); }
        public override void OnSelect(BaseEventData e) { base.OnSelect(e); SetLit(true); if (Application.isPlaying) TOBUIAudio.Move(); }
        public override void OnDeselect(BaseEventData e) { base.OnDeselect(e); SetLit(false); }
        protected override void OnDisable() { base.OnDisable(); SetLit(false); }

        private void SetLit(bool on)
        {
            if (rowHighlight) rowHighlight.enabled = on;
            if (rowLabel) rowLabel.color = on ? new Color(0.96f, 0.96f, 0.96f) : new Color(0.72f, 0.72f, 0.72f);
        }
    }

    /// <summary>Casilla cuadrada con marca blanca.</summary>
    public sealed class TOBCheck : TOBRowControl, IPointerClickHandler, ISubmitHandler
    {
        public Image mark;
        private bool value;
        public bool Value { get => value; set { this.value = value; if (mark) mark.enabled = value; } }
        public void OnPointerClick(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) Flip(); }
        public void OnSubmit(BaseEventData e) => Flip();
        private void Flip() { Value = !Value; RaiseChanged(); }
    }

    /// <summary>Caja con valor y flecha: clic o Intro avanza, ←/→ cambian. Hace de desplegable.</summary>
    public sealed class TOBSelector : TOBRowControl, IPointerClickHandler, ISubmitHandler
    {
        public Text valueText;
        public Func<int, string> labelOf;
        public int count;
        private int index;
        public int Index { get => index; set { index = count > 0 ? (value % count + count) % count : 0; Refresh(); } }
        public void Refresh() { if (valueText && labelOf != null) valueText.text = labelOf(index); }
        public void OnPointerClick(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Right) Step(-1);
            else if (e.button == PointerEventData.InputButton.Left) Step(1);
        }
        public void OnSubmit(BaseEventData e) => Step(1);
        public override void OnMove(AxisEventData e)
        {
            if (e.moveDir == MoveDirection.Left) { Step(-1); return; }
            if (e.moveDir == MoveDirection.Right) { Step(1); return; }
            base.OnMove(e);
        }
        private void Step(int d) { Index = index + d; RaiseChanged(); }
    }

    /// <summary>Barra fina de 1 px con tirador pequeño.</summary>
    public sealed class TOBBar : TOBRowControl, IDragHandler
    {
        public RectTransform track, handle;
        public float min = 0f, max = 1f, step = 0.05f;
        private float value;
        public float Value { get => value; set { this.value = Mathf.Clamp(value, min, max); Layout(); } }

        private void Layout()
        {
            if (!track || !handle) return;
            float t = Mathf.InverseLerp(min, max, value);
            handle.anchoredPosition = new Vector2(t * track.rect.width, 0f);
        }
        protected override void OnRectTransformDimensionsChange() { base.OnRectTransformDimensionsChange(); Layout(); }
        public override void OnPointerDown(PointerEventData e) { base.OnPointerDown(e); Select(); Drag(e); }
        public void OnDrag(PointerEventData e) => Drag(e);
        private void Drag(PointerEventData e)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(track, e.position, e.pressEventCamera, out Vector2 lp)) return;
            float t = Mathf.Clamp01((lp.x - track.rect.xMin) / Mathf.Max(1f, track.rect.width));
            Value = Mathf.Lerp(min, max, t); RaiseChanged();
        }
        public override void OnMove(AxisEventData e)
        {
            if (e.moveDir == MoveDirection.Left) { Value -= step; RaiseChanged(); return; }
            if (e.moveDir == MoveDirection.Right) { Value += step; RaiseChanged(); return; }
            base.OnMove(e);
        }
    }

    /// <summary>Círculo de puntos que gira (pantalla de carga).</summary>
    public sealed class TOBSpinner : MonoBehaviour
    {
        public Image[] dots;
        public float speed = 1.4f;
        private void Update()
        {
            if (dots == null) return;
            float t = Time.unscaledTime * speed * dots.Length;
            for (int i = 0; i < dots.Length; i++)
            {
                float k = Mathf.Repeat(t - i, dots.Length) / dots.Length;   // 0 = punto que "encabeza"
                float a = Mathf.Lerp(1f, 0.12f, k);
                dots[i].color = new Color(0.9f, 0.9f, 0.9f, a);
                dots[i].rectTransform.localScale = Vector3.one * Mathf.Lerp(1.15f, 0.7f, k);
            }
        }
    }

    /// <summary>Utilidades para construir la interfaz por código con el estilo del menú.</summary>
    public static class TOBUI
    {
        public static readonly Color TextGray = new(0.85f, 0.85f, 0.85f);
        public static readonly Color LabelGray = new(0.72f, 0.72f, 0.72f);

        public static void EnsureEventSystem()
        {
            if (EventSystem.current) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
            var m = go.AddComponent<InputSystemUIInputModule>();
            m.AssignDefaultActions();
        }

        public static Canvas Canvas(string name, int order)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var c = go.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = order;
            var s = go.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return c;
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>anchor = punto de anclaje y pivote; pos relativa a él; size en px de referencia.</summary>
        public static RectTransform Place(this RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Stretch(this RectTransform rt, float l = 0, float r = 0, float t = 0, float b = 0)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(l, b); rt.offsetMax = new Vector2(-r, -t);
            return rt;
        }

        public static Image Image(Transform parent, string name, Sprite sprite, Color color, bool sliced = true)
        {
            var rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite; img.color = color;
            img.type = sliced && sprite && sprite.border != Vector4.zero ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            img.raycastTarget = false;
            return img;
        }

        public static Text Text(Transform parent, string name, Font font, int size, Color color, TextAnchor align, float spacing = 0f)
        {
            var rt = Rect(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font; t.fontSize = size; t.color = color; t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false; t.supportRichText = false;
            if (spacing != 0f) rt.gameObject.AddComponent<TOBLetterSpacing>().spacing = spacing;
            var sh = rt.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.8f); sh.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        public static Text LocText(Transform parent, string name, string key, Font font, int size, Color color, TextAnchor align, float spacing = 0f, bool upper = false)
        {
            var t = Text(parent, name, font, size, color, align, spacing);
            var lt = t.gameObject.AddComponent<TOBLocText>();
            lt.key = key; lt.upper = upper; lt.Refresh();
            return t;
        }

        public static TOBMenuItem MenuItem(Transform parent, TOBUISkin skin, string key, int size, Vector2 anchor, Vector2 pos, Action onClick, float spacing = 0.22f)
        {
            var rt = Rect("Opcion_" + key, parent).Place(anchor, pos, new Vector2(560, size * 1.9f));
            var hit = rt.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);   // zona de clic invisible
            var cap = Image(rt, "Capsula", skin.capsule, Color.white);
            cap.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300, size * 1.75f));
            var label = LocText(rt, "Texto", key, skin.bold, size, TextGray, TextAnchor.MiddleCenter, spacing);
            label.rectTransform.Stretch();
            var item = rt.gameObject.AddComponent<TOBMenuItem>();
            item.transition = Selectable.Transition.None;
            item.targetGraphic = hit; item.label = label; item.capsule = cap;
            bool isBack = key is "opt.back" or "dlg.no" or "pause.resume";
            item.onClick.AddListener(() => { if (isBack) TOBUIAudio.Back(); else TOBUIAudio.Accept(); onClick?.Invoke(); });
            return item;
        }

        /// <summary>Encadena la navegación vertical (arriba/abajo) de una lista de opciones, con vuelta al principio.</summary>
        public static void ChainVertical(IList<Selectable> items, bool wrap = true)
        {
            var list = new List<Selectable>();
            foreach (var s in items) if (s && s.gameObject.activeSelf && s.interactable) list.Add(s);
            for (int i = 0; i < list.Count; i++)
            {
                var n = list[i].navigation;
                n.mode = Navigation.Mode.Explicit;
                n.selectOnUp = i > 0 ? list[i - 1] : wrap ? list[^1] : null;
                n.selectOnDown = i < list.Count - 1 ? list[i + 1] : wrap ? list[0] : null;
                n.selectOnLeft = n.selectOnRight = null;
                list[i].navigation = n;
            }
        }

        public static void ChainHorizontal(IList<Selectable> items)
        {
            for (int i = 0; i < items.Count; i++)
            {
                var n = items[i].navigation;
                n.mode = Navigation.Mode.Explicit;
                n.selectOnLeft = items[(i - 1 + items.Count) % items.Count];
                n.selectOnRight = items[(i + 1) % items.Count];
                items[i].navigation = n;
            }
        }

        public static CanvasGroup Group(RectTransform rt)
        {
            var g = rt.GetComponent<CanvasGroup>();
            return g ? g : rt.gameObject.AddComponent<CanvasGroup>();
        }

        public static void Line(Transform parent, TOBUISkin skin, float y, float left, float right)
        {
            var l = Image(parent, "Separador", skin.white, new Color(0.6f, 0.6f, 0.6f, 0.45f));
            var rt = l.rectTransform;
            rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, y); rt.offsetMax = new Vector2(-right, y + 1.5f);
        }
    }
}

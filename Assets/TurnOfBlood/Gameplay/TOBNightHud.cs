using System.Collections.Generic;
using TurnOfBlood.UI;
using UnityEngine;
using UnityEngine.UI;

namespace TurnOfBlood
{
    /// <summary>
    /// Interfaz de la noche: la lista corta de rondas (siempre a la vista, arriba a la izquierda) y la libreta grande (Tab o cuaderno en la mano).
    /// Va en un Canvas pegado a la cámara del jugador, así que se ve igual en el juego y en las capturas de prueba.
    /// </summary>
    public sealed class TOBNightHud : MonoBehaviour
    {
        private Canvas canvas; private RectTransform hud, book;
        private Font font; private float next;
        private Text hudTitle, hudFoot, bookTitle, bookSub, bookFoot;
        private readonly List<Text> hudName = new(), hudTime = new(), bookRow = new(), bookTime = new(), bookWhere = new(), bookDir = new();
        private static readonly Color Ink = new(0.13f, 0.1f, 0.07f, 1f);

        private void Awake()
        {
            var skin = TOBUISkin.Load(); font = skin && skin.bold ? skin.bold : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject("TOB_NightUI"); go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.planeDistance = 0.4f; canvas.sortingOrder = 40;
            var sc = go.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
            hud = Panel("Lista", go.transform, new Color(0f, 0f, 0f, 0.45f));
            hud.anchorMin = hud.anchorMax = hud.pivot = new Vector2(0f, 1f); hud.anchoredPosition = new Vector2(28f, -34f);
            hudTitle = Label(hud, 24, new Color(0.93f, 0.88f, 0.7f), TextAnchor.MiddleLeft); hudFoot = Label(hud, 19, new Color(0.78f, 0.78f, 0.74f, 0.75f), TextAnchor.MiddleLeft);
            book = Panel("Libreta", go.transform, new Color(0.08f, 0.06f, 0.04f, 0.94f));
            book.anchorMin = book.anchorMax = book.pivot = new Vector2(0f, 0.5f); book.anchoredPosition = new Vector2(120f, 0f);
            var paper = Panel("Hoja", book, new Color(0.8f, 0.74f, 0.6f, 1f)); paper.anchorMin = Vector2.zero; paper.anchorMax = Vector2.one; paper.offsetMin = new Vector2(10, 10); paper.offsetMax = new Vector2(-10, -10);
            bookTitle = Label(book, 34, Ink, TextAnchor.MiddleLeft); bookSub = Label(book, 26, Ink, TextAnchor.MiddleLeft); bookFoot = Label(book, 22, new Color(0.3f, 0.25f, 0.18f), TextAnchor.MiddleLeft);
            hud.gameObject.SetActive(false); book.gameObject.SetActive(false);
        }

        private RectTransform Panel(string name, Transform parent, Color c)
        {
            var g = new GameObject(name, typeof(RectTransform), typeof(Image)); g.transform.SetParent(parent, false);
            g.GetComponent<Image>().color = c; g.GetComponent<Image>().raycastTarget = false;
            return g.GetComponent<RectTransform>();
        }

        private Text Label(Transform parent, int size, Color c, TextAnchor a)
        {
            var g = new GameObject("Texto", typeof(RectTransform), typeof(Text)); g.transform.SetParent(parent, false);
            var t = g.GetComponent<Text>(); t.font = font; t.fontSize = size; t.color = c; t.alignment = a; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            var r = t.rectTransform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
            return t;
        }

        private static void Place(Text t, float x, float y, float w, float h, TextAnchor a) { var r = t.rectTransform; r.anchoredPosition = new Vector2(x, y); r.sizeDelta = new Vector2(w, h); t.alignment = a; }

        private void Update()
        {
            var n = TOBNight.Instance;
            if (!n) { canvas.enabled = false; return; }
            canvas.enabled = true;
            var cam = n.PlayerCam; if (cam && canvas.worldCamera != cam) canvas.worldCamera = cam;
            hud.gameObject.SetActive(n.ShowHud); book.gameObject.SetActive(n.ShowBook);
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.12f;
            if (n.ShowHud) RefreshHud(n);
            if (n.ShowBook) RefreshBook(n);
        }

        private void RefreshHud(TOBNight n)
        {
            bool es = TOBLoc.Language == 0; const float W = 560f, LH = 36f;
            hud.sizeDelta = new Vector2(W + 32f, 22f + LH * (n.Rounds.Count + 2));
            hudTitle.text = es ? $"NOCHE {TOBSave.Night} — RONDAS DE VIGILANCIA" : $"NIGHT {TOBSave.Night} — SECURITY ROUNDS"; Place(hudTitle, 16f, -10f, W, LH, TextAnchor.MiddleLeft);
            for (int i = 0; i < n.Rounds.Count; i++)
            {
                while (hudName.Count <= i) { hudName.Add(Label(hud, 23, Color.white, TextAnchor.MiddleLeft)); hudTime.Add(Label(hud, 23, Color.white, TextAnchor.MiddleRight)); }
                var q = n.Rounds[i]; bool open = q.IsOpen(n.Elapsed); float left = q.closeAt - n.Elapsed;
                string mark = q.done ? "[X]" : q.failed ? "[!]" : open ? "[>]" : "[ ]";
                Color c = q.done ? new Color(0.55f, 0.8f, 0.55f, 0.8f) : q.failed ? new Color(0.9f, 0.3f, 0.25f, 0.9f) : open ? (left < 25f ? new Color(1f, 0.38f, 0.32f) : new Color(1f, 0.92f, 0.5f)) : new Color(0.88f, 0.88f, 0.84f, 0.92f);
                hudName[i].text = $"{mark}  {q.Name}"; hudName[i].color = c; Place(hudName[i], 16f, -10f - LH * (i + 1), W, LH, TextAnchor.MiddleLeft);
                hudTime[i].text = q.done ? "" : q.failed ? (es ? "perdida" : "missed") : open ? $"{Mathf.CeilToInt(left)} s" : TOBNight.OpenClock(q); hudTime[i].color = c; Place(hudTime[i], 16f, -10f - LH * (i + 1), W, LH, TextAnchor.MiddleRight);
                hudName[i].gameObject.SetActive(true); hudTime[i].gameObject.SetActive(true);
            }
            for (int i = n.Rounds.Count; i < hudName.Count; i++) { hudName[i].gameObject.SetActive(false); hudTime[i].gameObject.SetActive(false); }
            hudFoot.text = es ? "Revisa que no haya nadie · mantén E · Tab o 3: libreta" : "Check nobody is there · hold E · Tab or 3: notebook";
            Place(hudFoot, 16f, -10f - LH * (n.Rounds.Count + 1), W, LH, TextAnchor.MiddleLeft);
        }

        private void RefreshBook(TOBNight n)
        {
            bool es = TOBLoc.Language == 0; const float W = 980f, LH = 74f;
            book.sizeDelta = new Vector2(W, 190f + LH * n.Rounds.Count);
            bookTitle.text = es ? $"LIBRETA DE RONDAS — NOCHE {TOBSave.Night}    {TOBNight.Clock}" : $"ROUNDS NOTEBOOK — NIGHT {TOBSave.Night}    {TOBNight.Clock}"; Place(bookTitle, 40f, -26f, W - 80f, 46f, TextAnchor.MiddleLeft);
            bookSub.text = es ? $"Faltas: {n.Faults} de {n.FaultLimit}. Con {n.FaultLimit} te despiden." : $"Strikes: {n.Faults} of {n.FaultLimit}. At {n.FaultLimit} you are fired."; Place(bookSub, 40f, -76f, W - 80f, 38f, TextAnchor.MiddleLeft);
            for (int i = 0; i < n.Rounds.Count; i++)
            {
                while (bookRow.Count <= i) { bookRow.Add(Label(book, 28, Ink, TextAnchor.MiddleLeft)); bookTime.Add(Label(book, 28, Ink, TextAnchor.MiddleRight)); bookWhere.Add(Label(book, 20, new Color(0.3f, 0.24f, 0.16f), TextAnchor.MiddleLeft)); bookDir.Add(Label(book, 20, new Color(0.22f, 0.16f, 0.09f), TextAnchor.MiddleRight)); }
                var q = n.Rounds[i]; bool open = q.IsOpen(n.Elapsed);
                string mark = q.done ? "[X]" : q.failed ? "[!]" : open ? "[>]" : "[ ]";
                string when = q.done ? (es ? "revisada" : "checked") : q.failed ? (es ? "PERDIDA" : "MISSED") : open ? (es ? $"quedan {Mathf.CeilToInt(q.closeAt - n.Elapsed)} s" : $"{Mathf.CeilToInt(q.closeAt - n.Elapsed)} s left") : (es ? $"desde las {TOBNight.OpenClock(q)}" : $"from {TOBNight.OpenClock(q)}");
                Color c = q.failed ? new Color(0.6f, 0.05f, 0.05f) : open ? new Color(0.45f, 0.15f, 0.02f) : q.done ? new Color(0.2f, 0.4f, 0.2f) : Ink;
                bookRow[i].text = $"{mark}  {q.Name}"; bookRow[i].color = c; Place(bookRow[i], 40f, -124f - LH * i, W - 80f, 40f, TextAnchor.MiddleLeft);
                bookTime[i].text = when; bookTime[i].color = c; Place(bookTime[i], 40f, -124f - LH * i, W - 80f, 40f, TextAnchor.MiddleRight);
                bookWhere[i].text = q.done || q.failed ? "" : n.Place(q); Place(bookWhere[i], 78f, -124f - LH * i - 34f, 400f, 30f, TextAnchor.MiddleLeft); bookWhere[i].gameObject.SetActive(true);
                bookDir[i].text = q.done || q.failed ? "" : n.Where(q); Place(bookDir[i], 40f, -124f - LH * i - 34f, W - 80f, 30f, TextAnchor.MiddleRight); bookDir[i].gameObject.SetActive(true);
                bookRow[i].gameObject.SetActive(true); bookTime[i].gameObject.SetActive(true);
            }
            for (int i = n.Rounds.Count; i < bookRow.Count; i++) { bookRow[i].gameObject.SetActive(false); bookTime[i].gameObject.SetActive(false); bookWhere[i].gameObject.SetActive(false); bookDir[i].gameObject.SetActive(false); }
            bookFoot.text = es ? "Mantén TAB para verla. Revisa que no haya nadie: mantén E en cada punto." : "Hold TAB to see it. Check nobody is there: hold E at each point."; Place(bookFoot, 40f, -140f - LH * n.Rounds.Count, W - 80f, 34f, TextAnchor.MiddleLeft);
        }
    }
}

using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace TurnOfBlood
{
    /// <summary>
    /// HUD de la camara de vision nocturna (estilo Outlast): REC + tiempo, barra de zoom W–T, pila,
    /// HD / AUTO / F2.4 y marco de enfoque. Solo se ve mientras Mateo mira a traves de la camara.
    /// Se construye por codigo (no requiere prefabs ni fuentes extra).
    /// </summary>
    public sealed class MateoCamcorderHUD : MonoBehaviour
    {
        [SerializeField] private MateoEquipment equipment;
        [SerializeField] private MateoPlayerController player;

        private static readonly Color Red = new(0.95f, 0.08f, 0.06f);
        private static readonly Color White = new(0.92f, 0.95f, 0.92f, 0.95f);

        private const int UiLayer = 5;   // capa "UI" estandar de Unity
        private Camera hudCam;
        private Canvas canvas;
        private CanvasGroup group;
        private Image recDot, zoomFill, battFill;
        private Text timer, batteryText;
        private Sprite square, circle;
        private Font font;

        private void Awake()
        {
            if (equipment == null) equipment = GetComponent<MateoEquipment>();
            if (player == null) player = GetComponent<MateoPlayerController>();
        }

        private void Start() => Build();

        private void Build()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            square = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
            circle = MakeCircle(64);

            // camara superpuesta solo para el HUD (sin post-proceso: la vineta y el grano no lo oscurecen)
            Camera baseCam = player ? player.PlayerCamera : Camera.main;
            var hudCamGo = new GameObject("HUD_Camara");
            hudCamGo.transform.SetParent(baseCam.transform, false);
            hudCam = hudCamGo.AddComponent<Camera>();
            hudCam.clearFlags = CameraClearFlags.Depth;
            hudCam.cullingMask = 1 << UiLayer;
            hudCam.nearClipPlane = 0.01f; hudCam.farClipPlane = 1f;
            var hudData = hudCam.GetUniversalAdditionalCameraData();
            hudData.renderType = CameraRenderType.Overlay;
            hudData.renderPostProcessing = false;
            var baseData = baseCam.GetUniversalAdditionalCameraData();
            if (!baseData.cameraStack.Contains(hudCam)) baseData.cameraStack.Add(hudCam);
            baseCam.cullingMask &= ~(1 << UiLayer);

            var go = new GameObject("HUD_Camara_NV");
            go.layer = UiLayer;
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = hudCam;
            canvas.planeDistance = 0.12f;
            canvas.sortingOrder = 100;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            group = go.AddComponent<CanvasGroup>();
            group.alpha = 0f; group.interactable = false; group.blocksRaycasts = false;
            RectTransform root = (RectTransform)go.transform;

            // REC (arriba izquierda)
            recDot = Img(root, "RecDot", circle, Red, new Vector2(0, 1), new Vector2(120, -92), new Vector2(30, 30));
            Txt(root, "REC", "REC", 40, Red, new Vector2(0, 1), new Vector2(205, -92), new Vector2(140, 50), TextAnchor.MiddleLeft, FontStyle.Bold);
            timer = Txt(root, "Tiempo", "00:00:00:00", 30, Red, new Vector2(0, 1), new Vector2(420, -92), new Vector2(300, 50), TextAnchor.MiddleLeft, FontStyle.Normal);

            // zoom W —— T (arriba centro)
            Txt(root, "W", "W", 36, White, new Vector2(0.5f, 1), new Vector2(-180, -82), new Vector2(40, 50), TextAnchor.MiddleCenter, FontStyle.Bold);
            Txt(root, "T", "T", 36, White, new Vector2(0.5f, 1), new Vector2(180, -82), new Vector2(40, 50), TextAnchor.MiddleCenter, FontStyle.Bold);
            Frame(root, new Vector2(0.5f, 1), new Vector2(0, -82), new Vector2(280, 22), 3f);
            zoomFill = Img(root, "ZoomFill", square, White, new Vector2(0.5f, 1), new Vector2(-136, -82), new Vector2(0, 14));
            zoomFill.rectTransform.pivot = new Vector2(0f, 0.5f);

            // pila (arriba derecha)
            Frame(root, new Vector2(1, 1), new Vector2(-190, -80), new Vector2(150, 50), 3f);
            Img(root, "PilaNub", square, White, new Vector2(1, 1), new Vector2(-108, -80), new Vector2(10, 22));
            battFill = Img(root, "PilaFill", square, White, new Vector2(1, 1), new Vector2(-259, -80), new Vector2(136, 36));
            battFill.rectTransform.pivot = new Vector2(0f, 0.5f);
            batteryText = Txt(root, "Pilas", "3 / 10", 28, White, new Vector2(1, 1), new Vector2(-330, -80), new Vector2(120, 50), TextAnchor.MiddleRight, FontStyle.Normal);
            Txt(root, "NV", "NV", 24, White, new Vector2(1, 1), new Vector2(-190, -130), new Vector2(150, 34), TextAnchor.MiddleCenter, FontStyle.Bold);

            // abajo izquierda
            Frame(root, new Vector2(0, 0), new Vector2(150, 230), new Vector2(84, 44), 3f);
            Txt(root, "HD", "HD", 30, White, new Vector2(0, 0), new Vector2(150, 230), new Vector2(84, 44), TextAnchor.MiddleCenter, FontStyle.Bold);
            Frame(root, new Vector2(0, 0), new Vector2(165, 170), new Vector2(114, 44), 3f);
            Txt(root, "AUTO", "AUTO", 28, White, new Vector2(0, 0), new Vector2(165, 170), new Vector2(114, 44), TextAnchor.MiddleCenter, FontStyle.Bold);
            Txt(root, "F", "F2.4", 30, White, new Vector2(0, 0), new Vector2(165, 112), new Vector2(160, 44), TextAnchor.MiddleLeft, FontStyle.Normal);

            // marco de enfoque (centro)
            Brackets(root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300, 220), 40f, 3f);
        }

        private void LateUpdate()
        {
            if (equipment == null || group == null) return;

            float target = equipment.CamcorderView ? Mathf.Clamp01(equipment.CamcorderBlend * 1.2f) : 0f;
            group.alpha = Mathf.MoveTowards(group.alpha, target, 6f * Time.deltaTime);
            if (group.alpha <= 0f) return;

            float t = equipment.RecordSeconds;
            recDot.enabled = Mathf.Repeat(Time.time, 1f) < 0.6f;
            int h = (int)(t / 3600f), m = (int)(t / 60f) % 60, s = (int)t % 60, f = (int)(t * 30f) % 30;
            timer.text = $"{h:00}:{m:00}:{s:00}:{f:00}";
            zoomFill.rectTransform.sizeDelta = new Vector2(272f * equipment.Zoom01, 14f);
            float b = equipment.Battery01;
            battFill.rectTransform.sizeDelta = new Vector2(136f * b, 36f);
            battFill.color = b < 0.15f ? Red : White;
            batteryText.text = $"{equipment.SpareBatteries} / 10";
        }

        // ---------------------------------------------------------------- utilidades de construccion
        private Image Img(RectTransform parent, string name, Sprite sp, Color c, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image)) { layer = UiLayer };
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.sprite = sp; img.color = c; img.raycastTarget = false;
            return img;
        }

        private Text Txt(RectTransform parent, string name, string s, int sizePx, Color c, Vector2 anchor, Vector2 pos, Vector2 size, TextAnchor align, FontStyle style)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text)) { layer = UiLayer };
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var tx = go.GetComponent<Text>();
            tx.font = font; tx.text = s; tx.fontSize = sizePx; tx.color = c; tx.alignment = align; tx.fontStyle = style;
            tx.raycastTarget = false; tx.horizontalOverflow = HorizontalWrapMode.Overflow;
            return tx;
        }

        private void Frame(RectTransform parent, Vector2 anchor, Vector2 center, Vector2 size, float w)
        {
            Img(parent, "MarcoT", square, White, anchor, center + new Vector2(0, size.y / 2), new Vector2(size.x, w));
            Img(parent, "MarcoB", square, White, anchor, center - new Vector2(0, size.y / 2), new Vector2(size.x, w));
            Img(parent, "MarcoL", square, White, anchor, center - new Vector2(size.x / 2, 0), new Vector2(w, size.y));
            Img(parent, "MarcoR", square, White, anchor, center + new Vector2(size.x / 2, 0), new Vector2(w, size.y));
        }

        private void Brackets(RectTransform parent, Vector2 anchor, Vector2 c, Vector2 size, float len, float w)
        {
            Color col = new(0.85f, 1f, 0.85f, 0.6f);
            foreach (var sx in new[] { -1f, 1f })
            foreach (var sy in new[] { -1f, 1f })
            {
                Vector2 corner = c + new Vector2(sx * size.x / 2, sy * size.y / 2);
                Img(parent, "EnfoqueH", square, col, anchor, corner - new Vector2(sx * len / 2, 0), new Vector2(len, w));
                Img(parent, "EnfoqueV", square, col, anchor, corner - new Vector2(0, sy * len / 2), new Vector2(w, len));
            }
        }

        private static Sprite MakeCircle(int n)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            float r = n / 2f - 1f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f));
                tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(r - d + 0.5f)));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }
    }
}

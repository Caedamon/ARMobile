// File: Assets/Scripts/Game/ArShop/ShopBubble.cs
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game
{
    /// <summary>
    /// A small speech bubble that floats over the shopkeeper's head and always faces the camera. Built in code (a world-space canvas with a
    /// rounded box made at run time, so it needs no art): the stall asks it to Show a line and it pops up, stays a while and fades.
    /// </summary>
    public sealed class ShopBubble : MonoBehaviour
    {
        // The bubble is drawn on a canvas this many pixels wide; PixelSize says how many metres one pixel is on the table.
        const float BodyWidth = 380f;
        const float MinHeight = 96f;
        const float Pad = 26f;
        const float TailH = 34f;

        static Sprite _roundedSprite, _tailSprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _roundedSprite = null; _tailSprite = null; }

        Canvas _canvas;
        CanvasGroup _group;
        RectTransform _root, _body, _outline, _tail;
        TextMeshProUGUI _text;
        float _shownAt, _showUntil;
        bool _visible;

        public bool IsShowing { get { return _visible; } }

        /// <summary>Makes a hidden bubble under a parent. pixelSize = metres per canvas pixel (0.0004 makes the bubble about 15 cm wide).</summary>
        public static ShopBubble Create(Transform parent, float pixelSize, Color paper, Color ink)
        {
            var go = new GameObject("ShopBubble", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var b = go.AddComponent<ShopBubble>();
            b.Build(pixelSize, paper, ink);
            return b;
        }

        void Build(float pixelSize, Color paper, Color ink)
        {
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.WorldSpace;
            _canvas.sortingOrder = 5;
            _group = gameObject.AddComponent<CanvasGroup>();
            _group.interactable = false;
            _group.blocksRaycasts = false;

            _root = (RectTransform)transform;
            _root.sizeDelta = new Vector2(BodyWidth, MinHeight);
            _root.pivot = new Vector2(0.5f, 0f);                  // the tail tip is the pivot: the bubble grows upwards from the head
            _root.localScale = Vector3.one * pixelSize;

            _outline = NewImage("Outline", Rounded(), ink);
            _body = NewImage("Body", Rounded(), paper);
            _tail = NewImage("Tail", Tail(), paper);
            _tail.sizeDelta = new Vector2(46f, TailH);
            _tail.pivot = new Vector2(0.5f, 1f);

            var tgo = new GameObject("Text", typeof(RectTransform));
            tgo.transform.SetParent(_body, false);
            _text = tgo.AddComponent<TextMeshProUGUI>();
            _text.fontSize = 34f;
            _text.color = ink;
            _text.alignment = TextAlignmentOptions.Center;
            _text.fontStyle = FontStyles.Bold;
            _text.raycastTarget = false;
            var trt = _text.rectTransform;
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(Pad, Pad * 0.6f); trt.offsetMax = new Vector2(-Pad, -Pad * 0.6f);

            gameObject.SetActive(false);
        }

        RectTransform NewImage(string name, Sprite sprite, Color colour)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            img.color = colour;
            img.raycastTarget = false;
            return (RectTransform)go.transform;
        }

        // ------------------------------------------------------------------ showing
        /// <summary>Shows a line. seconds 0 = as long as it takes to read.</summary>
        public void Show(string text, float seconds = 0f)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (seconds <= 0f) seconds = Mathf.Clamp(1.8f + text.Length * 0.05f, 2.4f, 6f);

            _text.text = text;
            _text.ForceMeshUpdate();
            float textH = _text.GetPreferredValues(text, BodyWidth - Pad * 2f, 0f).y;
            float h = Mathf.Max(MinHeight, textH + Pad * 1.4f);

            _body.anchorMin = _body.anchorMax = new Vector2(0.5f, 0f);
            _body.pivot = new Vector2(0.5f, 0f);
            _body.sizeDelta = new Vector2(BodyWidth, h);
            _body.anchoredPosition = new Vector2(0f, TailH - 2f);
            _outline.anchorMin = _outline.anchorMax = new Vector2(0.5f, 0f);
            _outline.pivot = new Vector2(0.5f, 0f);
            _outline.sizeDelta = new Vector2(BodyWidth + 10f, h + 10f);
            _outline.anchoredPosition = new Vector2(0f, TailH - 7f);
            _tail.anchorMin = _tail.anchorMax = new Vector2(0.5f, 0f);
            _tail.anchoredPosition = new Vector2(0f, TailH + 2f);

            _shownAt = Time.unscaledTime;
            _showUntil = _shownAt + seconds;
            _visible = true;
            gameObject.SetActive(true);
            Face();
            Animate();
        }

        public void Hide()
        {
            _visible = false;
            if (gameObject != null) gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (!_visible) return;
            if (Time.unscaledTime >= _showUntil) { Hide(); return; }
            Face();
            Animate();
        }

        void Animate()
        {
            float t = Time.unscaledTime - _shownAt;
            float left = _showUntil - Time.unscaledTime;
            float pop = Mathf.Clamp01(t / 0.18f);
            float scale = Mathf.Lerp(0.6f, 1f, 1f - (1f - pop) * (1f - pop));
            _body.localScale = _outline.localScale = _tail.localScale = new Vector3(scale, scale, 1f);
            _group.alpha = Mathf.Min(pop, Mathf.Clamp01(left / 0.4f));
        }

        // faces the camera, staying upright
        void Face()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 d = transform.position - cam.transform.position;
            if (d.sqrMagnitude < 1e-6f) return;
            transform.rotation = Quaternion.LookRotation(d, Vector3.up);
        }

        // ------------------------------------------------------------------ the pictures (drawn once)
        static Sprite Rounded()
        {
            if (_roundedSprite != null) return _roundedSprite;
            const int size = 64; const float radius = 20f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    // distance to the nearest point of the inner box (the box shrunk by the radius)
                    float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                    float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    float dist = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                    float a = Mathf.Clamp01(radius - dist + 0.5f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _roundedSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
            _roundedSprite.hideFlags = HideFlags.HideAndDontSave;
            return _roundedSprite;
        }

        static Sprite Tail()
        {
            if (_tailSprite != null) return _tailSprite;
            const int w = 48, h = 32;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                // a triangle with its tip at the bottom (y = 0), full width at the top
                float half = (w * 0.5f) * (y + 0.5f) / h;
                for (int x = 0; x < w; x++)
                {
                    float d = Mathf.Abs(x + 0.5f - w * 0.5f);
                    float a = Mathf.Clamp01(half - d + 0.5f);
                    px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _tailSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            _tailSprite.hideFlags = HideFlags.HideAndDontSave;
            return _tailSprite;
        }
    }
}

// File: Assets/Scripts/Economy/ShopWidgets.cs
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Economy
{
    /// <summary>
    /// A tappable picture. The shop reads taps from raw touch / mouse input (like the buttons of GameUI do), so there is no Button component
    /// and no EventSystem click: a tap that scrolls the list can never also press the button under the finger.
    /// </summary>
    public sealed class ShopButton : MonoBehaviour
    {
        public Action onClick;
        public Image image;
        public TMP_Text label;
        public Sprite normal, pressed, disabled;
        public Sprite selectedSprite;      // drawn while 'selected' (a chosen tab or card); null: a warm tint instead
        public bool selected;              // the chosen one of a group (tabs, cards). Pressed and disabled looks still win.
        public bool tapSound;              // play the interface tap (GameEventSounds > Interface) when clicked
        public Color fallbackColour = new Color(0.55f, 0.12f, 0.10f, 1f);
        public RectTransform clipTo;       // buttons inside a scrolling list only count while they are inside its window
        public bool interactable = true;   // false: does not react at all
        public bool dimmed;                // looks disabled but still reacts (so the tap can say why it did not work)
        public bool invisible;             // draws nothing (only a faint flash while pressed): a tap area laid over something else
        bool _down;

        public void SetPressed(bool on) { _down = on; Apply(); }

        public void Apply()
        {
            if (image == null) return;
            if (invisible) { image.sprite = null; image.color = new Color(1f, 1f, 1f, _down ? 0.07f : 0f); return; }
            bool off = !interactable || dimmed;
            Sprite s = off && disabled != null ? disabled
                     : (_down && pressed != null ? pressed
                     : (selected && selectedSprite != null ? selectedSprite : normal));
            image.sprite = s;
            if (s != null) image.color = (off && disabled == null) ? new Color(0.55f, 0.55f, 0.55f, 1f) : (_down && pressed == null ? new Color(0.8f, 0.8f, 0.8f, 1f) : Color.white);
            else
            {
                Color c = fallbackColour;
                if (off) c = Color.Lerp(c, new Color(0.25f, 0.25f, 0.25f, 1f), 0.8f);
                else if (_down) c *= 0.8f;
                else if (selected) c = Color.Lerp(c, new Color(0.85f, 0.62f, 0.25f, 1f), 0.45f);
                c.a = 1f;
                image.color = c;
            }
            if (label != null) label.alpha = off ? 0.55f : 1f;
        }
    }

    /// <summary>Small helpers that build the shop's pieces in code. Positions are measured from the top-left corner of the parent, going down.</summary>
    public static class ShopWidgets
    {
        /// <summary>The ornate window sprite is drawn this many times bigger than it is in the file.</summary>
        public const float SpriteScale = 2f;

        /// <summary>The smallest height (in 1080 x 1920 canvas units, about 10 mm on a phone) a touch target of the Settings window gets.</summary>
        public const float MinTouch = 120f;

        public static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }

        /// <summary>x, y from the parent's top-left corner (y grows downwards), size w x h.</summary>
        public static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        /// <summary>Fixed size, centred at (ax, ay) as fractions of the parent.</summary>
        public static void AnchorCentre(RectTransform rt, float ax, float ay, Vector2 size)
        {
            rt.anchorMin = new Vector2(ax, ay); rt.anchorMax = new Vector2(ax, ay);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = size;
        }

        public static Image Img(Transform parent, string name, Sprite sprite, Color fallback, bool raycast)
        {
            var rt = NewRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = raycast;
            if (sprite != null)
            {
                img.sprite = sprite;
                img.color = Color.white;
                if (sprite.border != Vector4.zero)
                {
                    img.type = Image.Type.Sliced;
                    img.pixelsPerUnitMultiplier = 1f / SpriteScale;      // the border is drawn at the same scale as the rest
                }
            }
            else img.color = fallback;
            return img;
        }

        public static TMP_Text Txt(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions align, FontStyles style = FontStyles.Normal)
        {
            var rt = NewRect(name, parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = style;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>Text that shrinks to fit its box (one or a few lines).</summary>
        public static TMP_Text FitTxt(Transform parent, string name, string text, float max, float min, Color color, TextAlignmentOptions align, FontStyles style = FontStyles.Normal)
        {
            var t = Txt(parent, name, text, max, color, align, style);
            t.enableAutoSizing = true;
            t.fontSizeMax = max;
            t.fontSizeMin = min;
            t.overflowMode = TextOverflowModes.Truncate;      // the default font has no '…' character (Ellipsis made TMP warn for every text)
            return t;
        }

        public static ShopButton Btn(Transform parent, string name, string label, Sprite normal, Sprite pressed, Sprite disabled,
                                     float x, float y, float w, float h, float fontSize, Color labelColour, Color fallback)
        {
            var img = Img(parent, name, normal, fallback, true);
            Place(img.rectTransform, x, y, w, h);
            var b = img.gameObject.AddComponent<ShopButton>();
            b.image = img;
            b.normal = normal; b.pressed = pressed; b.disabled = disabled;
            b.fallbackColour = fallback;
            if (!string.IsNullOrEmpty(label))
            {
                b.label = FitTxt(img.transform, "Label", label, fontSize, fontSize * 0.5f, labelColour, TextAlignmentOptions.Center, FontStyles.Bold);
                Stretch(b.label.rectTransform);
                b.label.rectTransform.offsetMin = new Vector2(8f, 4f);
                b.label.rectTransform.offsetMax = new Vector2(-8f, -4f);
            }
            b.Apply();
            return b;
        }

        public static string Gold(int amount) { return amount.ToString("N0"); }
    }
}

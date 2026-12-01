using Fighters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game
{
    /// <summary>
    /// The two Codex pages of one archetype in the Book. It only DRAWS a CodexPageModel (made by CodexPresenter): it knows nothing
    /// about discovery, lore or modifiers. Left page: name, class, portrait, where you meet it, how often. Right page: the lore
    /// and the bonuses and penalties. An archetype that is not discovered yet is drawn as "???". Built in code, like the grave pages;
    /// BookStage calls Create() and draws the result into a page picture like any other page.
    /// </summary>
    public static class CodexSpreadView
    {
        static readonly Color Parchment = new Color(0.93f, 0.87f, 0.72f, 1f);
        static readonly Color Frame = new Color(0.55f, 0.43f, 0.27f, 1f);
        static readonly Color Ink = new Color(0.18f, 0.12f, 0.07f, 1f);
        static readonly Color InkSoft = new Color(0.32f, 0.24f, 0.15f, 1f);
        static readonly Color InkFaint = new Color(0.52f, 0.43f, 0.30f, 1f);
        static readonly Color PictureBack = new Color(0.86f, 0.79f, 0.62f, 1f);
        static readonly Color Good = new Color(0.14f, 0.42f, 0.16f, 1f);
        static readonly Color Bad = new Color(0.62f, 0.13f, 0.10f, 1f);
        static readonly Color Gold = new Color(0.60f, 0.40f, 0.04f, 1f);

        /// <summary>Width of the portrait frame divided by its height. BookStage makes the portrait picture this shape.</summary>
        public const float PortraitAspect = 0.75f;

        /// <param name="portrait">The picture for the left page (null: the frame shows a question mark or stays empty).</param>
        /// <param name="seenAs">"Hero", "Opponent" or "Hero  /  Opponent": taken from the catalog by the caller.</param>
        /// <param name="pageAspect">Width of a page divided by its height, so the picture frame has the right shape.</param>
        public static GameObject Create(Transform parent, bool rightPage, CodexPageModel m, Texture2D portrait, string seenAs, float pageAspect)
        {
            var root = new GameObject(rightPage ? "CodexRight" : "CodexLeft", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            var rt = (RectTransform)root.transform;
            Frac(rt, 0f, 0f, 1f, 1f);

            Img(rt, "Background", Parchment, 0f, 0f, 1f, 1f);
            Img(rt, "FrameLine", Frame, 0.045f, 0.035f, 0.955f, 0.965f);
            Img(rt, "FrameInner", Parchment, 0.051f, 0.041f, 0.949f, 0.959f);

            if (rightPage) BuildRight(rt, m); else BuildLeft(rt, m, portrait, seenAs, pageAspect);
            return root;
        }

        // ------------------------------------------------------------------ left: who they are
        static void BuildLeft(RectTransform rt, CodexPageModel m, Texture2D portrait, string seenAs, float pageAspect)
        {
            Txt(rt, "Name", m.title, 70f, m.discovered ? Ink : InkFaint, TextAlignmentOptions.Center, FontStyles.Bold, 0.08f, 0.870f, 0.92f, 0.945f);
            Txt(rt, "Class", m.classLabel, 40f, InkSoft, TextAlignmentOptions.Center, FontStyles.Italic, 0.10f, 0.822f, 0.90f, 0.870f);

            // a tall picture frame for the whole body (the page is taller than wide, so the width in page fractions is
            // the height times the frame's shape, divided by the page's shape)
            float h = 0.545f, w = Mathf.Min(0.80f, h * PortraitAspect / Mathf.Max(0.3f, pageAspect));
            float x0 = 0.5f - w * 0.5f, x1 = 0.5f + w * 0.5f, y0 = 0.262f, y1 = y0 + h, rim = 0.012f;
            Img(rt, "PictureRim", Frame, x0 - rim, y0 - rim * 0.8f, x1 + rim, y1 + rim * 0.8f);
            Img(rt, "PictureBack", PictureBack, x0, y0, x1, y1);
            if (!m.discovered)
            {
                Txt(rt, "Unknown", "?", 360f, InkFaint, TextAlignmentOptions.Center, FontStyles.Bold, x0, y0, x1, y1);
            }
            else if (portrait != null)
            {
                var go = new GameObject("Portrait", typeof(RectTransform));
                go.transform.SetParent(rt, false);
                var raw = go.AddComponent<RawImage>();
                raw.texture = portrait;
                raw.raycastTarget = false;
                Frac(raw.rectTransform, x0, y0, x1, y1);
            }

            Img(rt, "Divider", Frame, 0.18f, 0.235f, 0.82f, 0.239f);
            if (!m.discovered)
            {
                var hint = Txt(rt, "Hint", !string.IsNullOrEmpty(m.hint) ? m.hint : "Meet one in the arena, or recruit one, to learn who this is.", 38f, InkSoft, TextAlignmentOptions.Center, FontStyles.Italic, 0.12f, 0.085f, 0.88f, 0.220f);
                hint.textWrappingMode = TextWrappingModes.Normal;
                return;
            }

            if (!string.IsNullOrEmpty(seenAs))
            {
                Txt(rt, "SeenLabel", "Seen in the arena as", 30f, InkSoft, TextAlignmentOptions.Center, FontStyles.Normal, 0.10f, 0.188f, 0.90f, 0.228f);
                Txt(rt, "Seen", seenAs, 42f, Ink, TextAlignmentOptions.Center, FontStyles.Bold, 0.08f, 0.128f, 0.92f, 0.188f);
            }
            Txt(rt, "Met", m.isCharacter ? (m.footerLeft ?? "") : "Encountered  " + m.encounters, 34f, InkSoft, TextAlignmentOptions.Center, FontStyles.Normal, 0.08f, 0.070f, 0.50f, 0.125f);
            Txt(rt, "Beaten", m.isCharacter ? (m.footerRight ?? "") : "Defeated  " + m.victories, 34f, InkSoft, TextAlignmentOptions.Center, FontStyles.Normal, 0.50f, 0.070f, 0.92f, 0.125f);
        }

        // ------------------------------------------------------------------ right: what is known
        static void BuildRight(RectTransform rt, CodexPageModel m)
        {
            if (m.isCharacter && m.discovered) { BuildRightCharacter(rt, m); return; }
            Txt(rt, "Title", "Lore", 66f, m.discovered ? Ink : InkFaint, TextAlignmentOptions.Center, FontStyles.Normal, 0.10f, 0.855f, 0.90f, 0.935f);
            Img(rt, "DividerTop", Frame, 0.14f, 0.838f, 0.86f, 0.842f);

            var lore = Txt(rt, "Lore", m.lore, 40f, Ink, TextAlignmentOptions.TopLeft, FontStyles.Normal, 0.12f, 0.440f, 0.88f, 0.825f);
            lore.textWrappingMode = TextWrappingModes.Normal;
            lore.fontSizeMin = 20f;
            lore.richText = true;

            if (!m.discovered)
            {
                lore.alignment = TextAlignmentOptions.Center;
                lore.fontStyle = FontStyles.Italic;
                lore.color = InkSoft;
                return;
            }

            // progress: how many fragments the lore has, or the gold line when everything is known
            if (m.fullyResearched) Txt(rt, "Progress", "Fully researched", 40f, Gold, TextAlignmentOptions.Center, FontStyles.Bold, 0.10f, 0.392f, 0.90f, 0.438f);
            else Txt(rt, "Progress", m.loreProgress, 32f, InkSoft, TextAlignmentOptions.Center, FontStyles.Italic, 0.10f, 0.392f, 0.90f, 0.438f);

            Img(rt, "DividerMid", Frame, 0.14f, 0.385f, 0.86f, 0.389f);
            Txt(rt, "ModifiersLabel", "Modifiers", 44f, InkSoft, TextAlignmentOptions.Center, FontStyles.Normal, 0.10f, 0.330f, 0.90f, 0.382f);

            if (m.modifiersLocked)
            {
                var locked = Txt(rt, "Locked", "Complete the lore to study their strengths and weaknesses.", 36f, InkFaint, TextAlignmentOptions.Center, FontStyles.Italic, 0.14f, 0.12f, 0.86f, 0.318f);
                locked.textWrappingMode = TextWrappingModes.Normal;
                return;
            }

            int rows = 0;
            foreach (var r in m.rows)
            {
                if (rows >= 4) break;
                float top = 0.322f - rows * 0.062f, bottom = top - 0.056f;
                Color c = r.state == CodexRowState.Good ? Good : (r.state == CodexRowState.Bad ? Bad : InkFaint);
                Color lc = r.state == CodexRowState.Hidden ? InkFaint : Ink;
                Txt(rt, "ModLabel" + rows, r.label, 44f, lc, TextAlignmentOptions.Left, FontStyles.Normal, 0.14f, bottom, 0.70f, top);
                Txt(rt, "ModValue" + rows, r.value, 48f, c, TextAlignmentOptions.Right, FontStyles.Bold, 0.66f, bottom, 0.86f, top);
                rows++;
            }
            if (rows == 0)
                Txt(rt, "NoMods", "No special strengths or weaknesses", 38f, InkSoft, TextAlignmentOptions.Center, FontStyles.Italic, 0.12f, 0.20f, 0.88f, 0.322f);
        }

        // ------------------------------------------------------------------ right page of a character (Murray): the whole lore, a profile table, a weakness
        static void BuildRightCharacter(RectTransform rt, CodexPageModel m)
        {
            Txt(rt, "Title", "Lore", 66f, Ink, TextAlignmentOptions.Center, FontStyles.Normal, 0.10f, 0.855f, 0.90f, 0.935f);
            Img(rt, "DividerTop", Frame, 0.14f, 0.838f, 0.86f, 0.842f);

            var lore = Txt(rt, "Lore", m.lore, 40f, Ink, TextAlignmentOptions.TopLeft, FontStyles.Normal, 0.12f, 0.575f, 0.88f, 0.825f);
            lore.textWrappingMode = TextWrappingModes.Normal;
            lore.fontSizeMin = 20f;
            lore.richText = true;

            Img(rt, "DividerMid", Frame, 0.14f, 0.566f, 0.86f, 0.570f);
            Txt(rt, "ModifiersLabel", "Attributes", 44f, InkSoft, TextAlignmentOptions.Center, FontStyles.Normal, 0.10f, 0.510f, 0.90f, 0.562f);

            int rows = 0;
            foreach (var r in m.rows)
            {
                if (rows >= 6) break;
                float top = 0.502f - rows * 0.058f, bottom = top - 0.053f;
                Color c = r.tone == ProfileTone.Good ? Good : r.tone == ProfileTone.Bad ? Bad : r.tone == ProfileTone.Gold ? Gold : r.tone == ProfileTone.Faint ? InkFaint : Ink;
                Txt(rt, "ProfLabel" + rows, r.label, 44f, Ink, TextAlignmentOptions.Left, FontStyles.Normal, 0.14f, bottom, 0.46f, top);
                var v = Txt(rt, "ProfValue" + rows, r.value, 46f, c, TextAlignmentOptions.Right, FontStyles.Bold, 0.44f, bottom, 0.86f, top);
                if (r.tone == ProfileTone.Faint) v.fontStyle = FontStyles.Italic | FontStyles.Bold;
                rows++;
            }

            float below = 0.502f - rows * 0.058f - 0.004f;      // just under the table
            if (!string.IsNullOrEmpty(m.weakness))
            {
                Img(rt, "DividerWeak", Frame, 0.14f, below - 0.002f, 0.86f, below + 0.002f);
                Txt(rt, "WeakLabel", string.IsNullOrEmpty(m.weaknessLabel) ? "Known weaknesses" : m.weaknessLabel, 40f, InkSoft, TextAlignmentOptions.Center, FontStyles.Normal,
                    0.10f, below - 0.058f, 0.90f, below - 0.008f);
                var w = Txt(rt, "Weak", m.weakness, 40f, Bad, TextAlignmentOptions.Top, FontStyles.Italic, 0.12f, 0.060f, 0.88f, Mathf.Max(0.10f, below - 0.062f));
                w.textWrappingMode = TextWrappingModes.Normal;
                w.fontSizeMin = 18f;
            }
        }

        // ------------------------------------------------------------------ small UI helpers (same look as the other pages)
        static Image Img(Transform parent, string name, Color color, float x0, float y0, float x1, float y1)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            Frac(img.rectTransform, x0, y0, x1, y1);
            return img;
        }

        static TMP_Text Txt(Transform parent, string name, string text, float size, Color color,
                            TextAlignmentOptions align, FontStyles style, float x0, float y0, float x1, float y1)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = style;
            t.raycastTarget = false;
            t.enableAutoSizing = true;          // long names and texts shrink to fit instead of spilling off the page
            t.fontSizeMin = 14f;
            t.fontSizeMax = size;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            Frac(t.rectTransform, x0, y0, x1, y1);
            return t;
        }

        static void Frac(RectTransform rt, float x0, float y0, float x1, float y1)
        {
            rt.anchorMin = new Vector2(x0, y0);
            rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}

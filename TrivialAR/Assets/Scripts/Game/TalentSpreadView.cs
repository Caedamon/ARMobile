using System.Collections.Generic;
using Fighters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game
{
    /// <summary>Everything the two Talent pages show. Made by TalentPageModel.Build; TalentSpreadView only draws it.</summary>
    public sealed class TalentPageModel
    {
        public sealed class Node
        {
            public string id, name, description;
            /// <summary>At rank 1 (and only if there is a rank 2): what the next rank gives, with the real numbers. Empty otherwise.</summary>
            public string nextRank;
            public Sprite icon;
            public int rank, maxRank, cost;
            public bool innate, canBuy;
        }

        public string archetypeName;
        public int talentPoints;
        public int selected;
        /// <summary>Every skill is at its highest rank: nothing left to spend points on, so the points are not shown.</summary>
        public bool allMastered;
        public readonly List<Node> nodes = new List<Node>();

        public Node Selected { get { return selected >= 0 && selected < nodes.Count ? nodes[selected] : null; } }

        /// <summary>Null when the archetype has no skills (then there are no Talent pages).</summary>
        public static TalentPageModel Build(FighterData f, ArchetypeDefinition arch, int selected)
        {
            if (f == null || arch == null || arch.skills == null) return null;
            var m = new TalentPageModel { archetypeName = arch.displayName, talentPoints = f.talentPoints };
            foreach (var s in arch.skills)
            {
                if (s.skill == null) continue;
                int rank = TalentRules.RankOf(f, s), maxRank = TalentRules.MaxRankOf(s.skill);
                string next = rank == 1 && maxRank > 1 ? TalentText.Effects(s.skill, 2) : "";
                m.nodes.Add(new Node
                {
                    id = s.skill.Id,
                    name = s.skill.displayName,
                    description = TalentText.DescriptionAt(s.skill, rank),   // rank 2: the numbers in the text are the rank 2 numbers
                    nextRank = next.Length > 0 ? "Next rank: " + next : "",
                    icon = s.skill.icon,
                    rank = rank,
                    maxRank = maxRank,
                    cost = TalentRules.CostOf(f, s),
                    innate = s.innate,
                    canBuy = TalentRules.CanBuy(f, s)
                });
            }
            if (m.nodes.Count == 0) return null;
            m.allMastered = true;
            foreach (var n in m.nodes) if (n.rank < n.maxRank) { m.allMastered = false; break; }
            m.selected = Mathf.Clamp(selected, 0, m.nodes.Count - 1);
            return m;
        }
    }

    /// <summary>
    /// The two Talent pages of the Book (pages 3-4, after the Hero pages). Left: the archetype's skills, one row each, with how far each is learned.
    /// Right: the skill you tapped (picture, description, rank) and the button that learns or upgrades it. All drawn into the page, like the Hero pages;
    /// BookStage finds what a touch hit with HitTest (same rectangles as the drawing).
    /// </summary>
    public static class TalentSpreadView
    {
        static readonly Color Parchment = new Color(0.93f, 0.87f, 0.72f, 1f);
        static readonly Color Frame = new Color(0.55f, 0.43f, 0.27f, 1f);
        static readonly Color Ink = new Color(0.18f, 0.12f, 0.07f, 1f);
        static readonly Color InkSoft = new Color(0.32f, 0.24f, 0.15f, 1f);
        static readonly Color InkFaint = new Color(0.52f, 0.43f, 0.30f, 1f);
        static readonly Color PictureBack = new Color(0.86f, 0.79f, 0.62f, 1f);
        static readonly Color Gold = new Color(0.60f, 0.40f, 0.04f, 1f);
        static readonly Color GoldBright = new Color(0.85f, 0.65f, 0.12f, 1f);
        static readonly Color Good = new Color(0.14f, 0.42f, 0.16f, 1f);
        static readonly Color RowSelected = new Color(0.82f, 0.72f, 0.50f, 1f);

        // Ids: WidgetRow + n = the n-th skill on the left page; WidgetBuy = the Learn / Upgrade button on the right page.
        public const int WidgetRow = 100, WidgetBuy = 200, MaxRows = 7;
        const float RowTop = 0.755f, RowStep = 0.092f, RowHeight = 0.082f;

        public static Rect RowRect(int i) { return new Rect(0.085f, RowTop - i * RowStep - RowHeight, 0.83f, RowHeight); }
        public static Rect BuyRect { get { return new Rect(0.16f, 0.085f, 0.68f, 0.075f); } }

        /// <summary>The skill row (left page) or the buy button (right page) under a point, or -1.</summary>
        public static int HitTest(TalentPageModel m, bool rightPage, float fx, float fy)
        {
            if (m == null) return -1;
            var p = new Vector2(fx, fy);
            if (!rightPage)
            {
                int n = Mathf.Min(MaxRows, m.nodes.Count);
                for (int i = 0; i < n; i++)
                {
                    var r = RowRect(i);
                    r.yMin -= 0.006f; r.yMax += 0.006f;
                    if (r.Contains(p)) return WidgetRow + i;
                }
                return -1;
            }
            var sel = m.Selected;
            if (sel == null || !sel.canBuy) return -1;
            var b = BuyRect;
            b.xMin -= 0.02f; b.xMax += 0.02f; b.yMin -= 0.015f; b.yMax += 0.015f;
            return b.Contains(p) ? WidgetBuy : -1;
        }

        public static GameObject Create(Transform parent, bool rightPage, TalentPageModel m)
        {
            var root = new GameObject(rightPage ? "TalentRight" : "TalentLeft", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            var rt = (RectTransform)root.transform;
            Frac(rt, 0f, 0f, 1f, 1f);

            Img(rt, "Background", Parchment, 0f, 0f, 1f, 1f);
            Img(rt, "FrameLine", Frame, 0.045f, 0.035f, 0.955f, 0.965f);
            Img(rt, "FrameInner", Parchment, 0.051f, 0.041f, 0.949f, 0.959f);

            if (rightPage) BuildRight(rt, m); else BuildLeft(rt, m);
            return root;
        }

        // ------------------------------------------------------------------ left: the skills
        static void BuildLeft(RectTransform rt, TalentPageModel m)
        {
            Txt(rt, "Title", "Talents", 66f, Ink, TextAlignmentOptions.Center, FontStyles.Normal, 0.10f, 0.885f, 0.90f, 0.945f);
            Txt(rt, "Class", m.archetypeName, 40f, InkSoft, TextAlignmentOptions.Center, FontStyles.Italic, 0.10f, 0.842f, 0.90f, 0.886f);
            Color pc = m.talentPoints > 0 ? Gold : InkFaint;
            if (!m.allMastered) Txt(rt, "Points", "Talent points:  " + m.talentPoints, 44f, pc, TextAlignmentOptions.Center, FontStyles.Bold, 0.08f, 0.790f, 0.92f, 0.842f);

            int n = Mathf.Min(MaxRows, m.nodes.Count);
            for (int i = 0; i < n; i++)
            {
                var node = m.nodes[i];
                var r = RowRect(i);
                bool sel = i == m.selected;
                bool have = node.rank > 0;

                if (sel) Img(rt, "RowBack" + i, RowSelected, r.xMin, r.yMin, r.xMax, r.yMax);
                Img(rt, "RowLine" + i, Frame, r.xMin, r.yMin - 0.004f, r.xMax, r.yMin - 0.001f);

                // the icon (square on the page: its width in page fractions is its height divided by the page shape 0.805)
                float ih = r.height * 0.86f, iw = ih / 0.805f;
                float ix0 = r.xMin + 0.015f, iy0 = r.yMin + (r.height - ih) * 0.5f;
                Color rim = node.rank >= node.maxRank ? GoldBright : (node.innate ? Gold : (have ? Frame : InkFaint));
                Img(rt, "IconRim" + i, rim, ix0 - 0.006f, iy0 - 0.005f, ix0 + iw + 0.006f, iy0 + ih + 0.005f);
                Img(rt, "IconBack" + i, PictureBack, ix0, iy0, ix0 + iw, iy0 + ih);
                if (node.icon != null)
                {
                    var icon = Img(rt, "Icon" + i, have ? Color.white : new Color(0.45f, 0.45f, 0.45f, 0.85f), ix0, iy0, ix0 + iw, iy0 + ih);
                    icon.sprite = node.icon;
                    icon.preserveAspect = true;
                }

                float tx = ix0 + iw + 0.03f;
                Txt(rt, "Name" + i, node.name, 44f, have ? Ink : InkFaint, TextAlignmentOptions.Left, sel ? FontStyles.Bold : FontStyles.Normal, tx, r.yMin, 0.74f, r.yMax);
                DrawPips(rt, "Pip" + i + "_", node.rank, node.maxRank, 0.78f, r.yMin + r.height * 0.32f, 0.88f, r.yMin + r.height * 0.68f);
            }
            Txt(rt, "Hint", "Tap a skill to read about it.", 30f, InkFaint, TextAlignmentOptions.Center, FontStyles.Italic, 0.10f, 0.050f, 0.90f, 0.092f);
        }

        // ------------------------------------------------------------------ right: the chosen skill
        static void BuildRight(RectTransform rt, TalentPageModel m)
        {
            var s = m.Selected;
            if (s == null) { Txt(rt, "None", "No skill chosen.", 44f, InkFaint, TextAlignmentOptions.Center, FontStyles.Italic, 0.1f, 0.45f, 0.9f, 0.55f); return; }

            Txt(rt, "Name", s.name, 58f, Ink, TextAlignmentOptions.Center, FontStyles.Bold, 0.08f, 0.885f, 0.92f, 0.945f);
            string state = s.rank <= 0 ? "Not learned yet" : (s.innate ? "Innate" : "Learned");
            Txt(rt, "State", state, 38f, s.rank <= 0 ? InkFaint : Gold, TextAlignmentOptions.Center, FontStyles.Italic, 0.10f, 0.842f, 0.90f, 0.886f);

            // big picture
            float h = 0.22f, w = h / 0.805f, x0 = 0.5f - w * 0.5f, x1 = 0.5f + w * 0.5f, y0 = 0.600f, y1 = y0 + h, rim = 0.010f;
            Color rc = s.rank >= s.maxRank ? GoldBright : (s.innate ? Gold : (s.rank > 0 ? Frame : InkFaint));
            Img(rt, "PictureRim", rc, x0 - rim, y0 - rim * 0.8f, x1 + rim, y1 + rim * 0.8f);
            Img(rt, "PictureBack", PictureBack, x0, y0, x1, y1);
            if (s.icon != null)
            {
                var icon = Img(rt, "Picture", s.rank > 0 ? Color.white : new Color(0.45f, 0.45f, 0.45f, 0.85f), x0, y0, x1, y1);
                icon.sprite = s.icon;
                icon.preserveAspect = true;
            }

            DrawPips(rt, "BigPip", s.rank, s.maxRank, 0.40f, 0.552f, 0.60f, 0.585f);

            bool hasNext = !string.IsNullOrEmpty(s.nextRank);
            var d = Txt(rt, "Description", s.description, 38f, Ink, TextAlignmentOptions.Top, FontStyles.Normal, 0.12f, hasNext ? 0.310f : 0.200f, 0.88f, 0.535f);
            d.textWrappingMode = TextWrappingModes.Normal;

            // rank 1 of 2: one line with what the upgrade gives (rank 0 and the top rank show only the description)
            if (hasNext)
            {
                var nl = Txt(rt, "NextRank", s.nextRank, 34f, InkSoft, TextAlignmentOptions.Center, FontStyles.Italic, 0.10f, 0.195f, 0.90f, 0.300f);
                nl.textWrappingMode = TextWrappingModes.Normal;
            }

            // the button
            string label;
            if (s.rank >= s.maxRank) label = "Maximum rank";
            else if (s.canBuy) label = (s.rank <= 0 ? "Learn" : "Upgrade") + "  (" + s.cost + (s.cost == 1 ? " point)" : " points)");
            else label = m.talentPoints <= 0 ? "No talent points" : "Not enough points";
            DrawButton(rt, label, s.canBuy);
        }

        static void DrawPips(RectTransform rt, string prefix, int rank, int max, float x0, float y0, float x1, float y1)
        {
            float step = (x1 - x0) / Mathf.Max(1, max);
            for (int i = 0; i < max; i++)
            {
                float a = x0 + i * step + step * 0.12f, b = x0 + (i + 1) * step - step * 0.12f;
                Img(rt, prefix + "Rim" + i, Ink, a, y0, b, y1);
                Img(rt, prefix + i, i < rank ? GoldBright : PictureBack, a + 0.004f, y0 + 0.003f, b - 0.004f, y1 - 0.003f);
            }
        }

        static void DrawButton(RectTransform rt, string label, bool on)
        {
            var r = BuyRect;
            Color plate = on ? Good : new Color(Good.r, Good.g, Good.b, 0.28f);
            Img(rt, "BtnRim", on ? Ink : InkFaint, r.xMin - 0.004f, r.yMin - 0.003f, r.xMax + 0.004f, r.yMax + 0.003f);
            Img(rt, "BtnBack", Parchment, r.xMin, r.yMin, r.xMax, r.yMax);
            Img(rt, "Btn", plate, r.xMin, r.yMin, r.xMax, r.yMax);
            Txt(rt, "BtnLabel", label, 46f, on ? Color.white : InkFaint, TextAlignmentOptions.Center, FontStyles.Bold, r.xMin, r.yMin, r.xMax, r.yMax);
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
            t.enableAutoSizing = true;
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

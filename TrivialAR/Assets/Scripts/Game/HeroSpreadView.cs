using System.Collections.Generic;
using Combat;
using Fighters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game
{
    /// <summary>Everything the two Hero pages show. Made by HeroPageModel.Build; HeroSpreadView only draws it.</summary>
    public sealed class HeroPageModel
    {
        public string name, classLine;
        public string[] statNames = { "Might", "Ego", "Education", "Insight" };
        public int[] statValues = new int[4];
        public int[] pending = new int[4];
        public int pointsLeft;          // stat points not yet placed (what is left after the ones you are trying out)
        public int talentPoints;
        public int timesFallen, timesResurrected;   // the hero's record of deaths (shown on their Roster spread, not on this page)
        public string ascensionLine;                // "Born Pathetic, ascended twice" (empty for a hero who never ascended)
        public bool hasPending;
        public bool[] canAdd = new bool[4], canSub = new bool[4];   // which - and + buttons work right now
        public bool canConfirm;                                      // Confirm and Reset
        public bool canSkin;                                         // the hero has another look (FighterSkins): the "Look" button
        public string skinLabel;                                     // the look it would change to ("Forgotten", "Female")
        public StatSheet.Sheet current, preview;

        public struct Row { public string label, now, change; public int dir; }   // dir: +1 better, -1 worse, 0 same
        public readonly List<Row> rows = new List<Row>();

        /// <param name="pending">points the player is trying out on might, ego, education, insight (null = none)</param>
        public static HeroPageModel Build(FighterData f, ArchetypeDefinition archetype, CombatTuning tuning, int[] pending)
        {
            var m = new HeroPageModel();
            m.name = f.displayName;
            m.classLine = (archetype != null ? archetype.displayName : "Fighter") + "  -  Level " + f.level;
            int used = 0;
            for (int i = 0; i < 4; i++)
            {
                m.pending[i] = pending != null && i < pending.Length ? Mathf.Max(0, pending[i]) : 0;
                used += m.pending[i];
            }
            m.statValues[0] = f.might; m.statValues[1] = f.ego; m.statValues[2] = f.education; m.statValues[3] = f.insight;
            m.hasPending = used > 0;
            m.pointsLeft = Mathf.Max(0, f.statPoints - used);
            m.talentPoints = f.talentPoints;
            m.timesFallen = f.TimesFallen;
            m.timesResurrected = f.TimesResurrected;
            int asc = f.AscensionCount;
            m.ascensionLine = asc == 0 ? "" : "Born " + FighterTiers.Label(f.OriginalTier) + ", ascended " + (asc == 1 ? "once" : asc == 2 ? "twice" : asc + " times");
            for (int i = 0; i < 4; i++)
            {
                m.canAdd[i] = m.pointsLeft > 0 && m.statValues[i] + m.pending[i] < ProgressionRules.StatCap;
                m.canSub[i] = m.pending[i] > 0;
            }
            m.canConfirm = m.hasPending;

            m.current = StatSheet.Compute(f, archetype, tuning, null);
            m.preview = StatSheet.Compute(f, archetype, tuning, m.pending);

            var c = m.current; var p = m.preview;
            m.Add("Max health",      c.maxHealth,    p.maxHealth,    "0",   false);
            m.Add("Melee damage",    c.meleeDamage,  p.meleeDamage,  "pct", false);
            m.Add("Crit chance",     c.critChance,   p.critChance,   "pct", false);
            m.Add("Crit damage",     c.critDamage,   p.critDamage,   "x",   false);
            m.Add("Attack speed",    c.attackSpeed,  p.attackSpeed,  "pct", false);
            m.Add("Movement speed",  c.movement,     p.movement,     "pct", false);
            m.Add("Dodge chance",    c.dodge,        p.dodge,        "pct", false);
            m.Add("Poise",           c.poise,        p.poise,        "pct", false);
            m.Add("Experience gain", c.xpGain,       p.xpGain,       "pct", false);
            m.Add("Weapon training", c.training,     p.training,     "pct", false);
            return m;
        }

        void Add(string label, float now, float then, string format, bool unused)
        {
            var r = new Row { label = label, now = Fmt(then, format) };
            float diff = then - now;
            if (Mathf.Abs(diff) > 0.0005f)
            {
                r.dir = diff > 0f ? 1 : -1;
                r.change = (diff > 0f ? "+" : "-") + FmtDiff(Mathf.Abs(diff), format);
            }
            rows.Add(r);
        }

        static string Fmt(float v, string format)
        {
            switch (format)
            {
                case "pct": return Mathf.RoundToInt(v * 100f) + "%";
                case "x":   return "x" + v.ToString("0.00");
                default:    return Mathf.RoundToInt(v).ToString();
            }
        }

        static string FmtDiff(float v, string format)
        {
            switch (format)
            {
                case "pct": return (v * 100f).ToString("0.#") + "%";
                case "x":   return v.ToString("0.00");
                default:    return Mathf.RoundToInt(v).ToString();
            }
        }
    }

    /// <summary>
    /// The two Hero pages in the Book: left = who you are and your four stats, right = what those stats turn into (with the effect of the
    /// points you are trying out). Draws a HeroPageModel, including the - / + / Reset / Confirm buttons ON the left page. BookStage finds which button a touch lands on with HitTest (same rectangles as the drawing).
    /// Built in code like the Codex and grave pages; BookStage draws the result into a page picture.
    /// </summary>
    public static class HeroSpreadView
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

        // ------------------------------------------------------------------ the buttons on the left page
        // Ids: 0-3 = "-" of Might, Ego, Education, Insight; 4-7 = "+" of the same; 8 = Reset; 9 = Confirm.
        // Rectangles are fractions of the PAGE (x, y from the bottom left, width, height). The drawing and the touch test both use these.
        public const int WidgetMinus = 0, WidgetPlus = 4, WidgetReset = 8, WidgetConfirm = 9, WidgetSkin = 10, WidgetCount = 11;

        const float RowTop = 0.548f, RowStep = 0.078f, RowHeight = 0.070f;

        public static Rect WidgetRect(int id)
        {
            if (id >= WidgetMinus && id < WidgetMinus + 4) return new Rect(0.60f, RowTop - (id - WidgetMinus) * RowStep - RowHeight, 0.11f, RowHeight);
            if (id >= WidgetPlus && id < WidgetPlus + 4)   return new Rect(0.74f, RowTop - (id - WidgetPlus) * RowStep - RowHeight, 0.11f, RowHeight);
            if (id == WidgetReset)   return new Rect(0.12f, 0.090f, 0.34f, 0.068f);
            if (id == WidgetConfirm) return new Rect(0.54f, 0.090f, 0.34f, 0.068f);
            if (id == WidgetSkin)    return new Rect(0.70f, 0.640f, 0.20f, 0.065f);   // right of the portrait
            return new Rect(0f, 0f, 0f, 0f);
        }

        static bool WidgetEnabled(HeroPageModel m, int id)
        {
            if (id >= WidgetMinus && id < WidgetMinus + 4) return m.canSub[id - WidgetMinus];
            if (id >= WidgetPlus && id < WidgetPlus + 4)   return m.canAdd[id - WidgetPlus];
            if (id == WidgetSkin) return m.canSkin;
            return m.canConfirm;   // Reset and Confirm
        }

        /// <summary>The working button under a point on the left page (fractions of the page, y from the bottom), or -1. The touch area is a bit bigger than the drawn button.</summary>
        public static int HitTest(HeroPageModel m, float fx, float fy)
        {
            if (m == null) return -1;
            for (int id = 0; id < WidgetCount; id++)
            {
                if (!WidgetEnabled(m, id)) continue;
                var r = WidgetRect(id);
                r.xMin -= 0.018f; r.xMax += 0.018f; r.yMin -= 0.012f; r.yMax += 0.012f;
                if (r.Contains(new Vector2(fx, fy))) return id;
            }
            return -1;
        }

        public static GameObject Create(Transform parent, bool rightPage, HeroPageModel m, Texture2D portrait, float pageAspect)
        {
            var root = new GameObject(rightPage ? "HeroRight" : "HeroLeft", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            var rt = (RectTransform)root.transform;
            Frac(rt, 0f, 0f, 1f, 1f);

            Img(rt, "Background", Parchment, 0f, 0f, 1f, 1f);
            Img(rt, "FrameLine", Frame, 0.045f, 0.035f, 0.955f, 0.965f);
            Img(rt, "FrameInner", Parchment, 0.051f, 0.041f, 0.949f, 0.959f);

            if (rightPage) BuildRight(rt, m); else BuildLeft(rt, m, portrait, pageAspect);
            return root;
        }

        // ------------------------------------------------------------------ left: who you are, and the four stats
        static void BuildLeft(RectTransform rt, HeroPageModel m, Texture2D portrait, float pageAspect)
        {
            Txt(rt, "Title", "The Hero", 66f, Ink, TextAlignmentOptions.Center, FontStyles.Normal, 0.10f, 0.885f, 0.90f, 0.945f);
            Txt(rt, "Name", m.name, 56f, Ink, TextAlignmentOptions.Center, FontStyles.Bold, 0.08f, 0.826f, 0.92f, 0.886f);
            Txt(rt, "Class", m.classLine, 38f, InkSoft, TextAlignmentOptions.Center, FontStyles.Italic, 0.10f, 0.785f, 0.90f, 0.828f);

            float h = 0.195f, w = Mathf.Min(0.60f, h * PortraitAspect / Mathf.Max(0.3f, pageAspect));
            float x0 = 0.5f - w * 0.5f, x1 = 0.5f + w * 0.5f, y0 = 0.580f, y1 = y0 + h, rim = 0.010f;
            Img(rt, "PictureRim", Frame, x0 - rim, y0 - rim * 0.8f, x1 + rim, y1 + rim * 0.8f);
            Img(rt, "PictureBack", PictureBack, x0, y0, x1, y1);
            if (portrait != null)
            {
                var go = new GameObject("Portrait", typeof(RectTransform));
                go.transform.SetParent(rt, false);
                var raw = go.AddComponent<RawImage>();
                raw.texture = portrait;
                raw.raycastTarget = false;
                Frac(raw.rectTransform, x0, y0, x1, y1);
            }

            if (m.canSkin)
            {
                DrawButton(rt, m, WidgetSkin, "Look", Gold);
                var r = WidgetRect(WidgetSkin);
                Txt(rt, "SkinNext", m.skinLabel, 28f, InkSoft, TextAlignmentOptions.Center, FontStyles.Italic, r.xMin - 0.02f, r.yMin - 0.040f, r.xMax + 0.02f, r.yMin - 0.004f);
            }

            Img(rt, "DividerTop", Frame, 0.12f, 0.562f, 0.88f, 0.566f);
            for (int i = 0; i < 4; i++)
            {
                float top = RowTop - i * RowStep, bottom = top - RowHeight;
                Txt(rt, "StatLabel" + i, m.statNames[i], 46f, Ink, TextAlignmentOptions.Left, FontStyles.Normal, 0.12f, bottom, 0.43f, top);
                string v = m.statValues[i].ToString();
                if (m.pending[i] > 0) v += " <color=#246B29>+" + m.pending[i] + "</color>";
                var val = Txt(rt, "StatValue" + i, v, 52f, Ink, TextAlignmentOptions.Center, FontStyles.Bold, 0.42f, bottom, 0.59f, top);
                val.richText = true;
                DrawButton(rt, m, WidgetMinus + i, "-", Frame);
                DrawButton(rt, m, WidgetPlus + i, "+", Good);
            }

            Img(rt, "DividerBottom", Frame, 0.12f, 0.232f, 0.88f, 0.236f);
            Color pc = m.pointsLeft > 0 ? Gold : InkFaint;
            Txt(rt, "Points", "Points to spend:  " + m.pointsLeft, 46f, pc, TextAlignmentOptions.Center, FontStyles.Bold, 0.08f, 0.166f, 0.92f, 0.226f);
            DrawButton(rt, m, WidgetReset, "Reset", Frame);
            DrawButton(rt, m, WidgetConfirm, "Confirm", Gold);
            // (the hero's deaths and resurrections are on their Roster spread, not here: there is no room under the buttons)
            Txt(rt, "Talents", "Talent points:  " + m.talentPoints + (string.IsNullOrEmpty(m.ascensionLine) ? "" : "   -   " + m.ascensionLine),
                32f, InkSoft, TextAlignmentOptions.Center, FontStyles.Italic, 0.10f, 0.048f, 0.90f, 0.086f);
        }

        // A button drawn on the page: a coloured plate with a word, faded when it cannot be used now.
        static void DrawButton(RectTransform rt, HeroPageModel m, int id, string label, Color color)
        {
            var r = WidgetRect(id);
            bool on = WidgetEnabled(m, id);
            Color plate = on ? color : new Color(color.r, color.g, color.b, 0.28f);
            Img(rt, "BtnRim" + id, on ? Ink : InkFaint, r.xMin - 0.004f, r.yMin - 0.003f, r.xMax + 0.004f, r.yMax + 0.003f);
            Img(rt, "BtnBack" + id, Parchment, r.xMin, r.yMin, r.xMax, r.yMax);
            Img(rt, "Btn" + id, plate, r.xMin, r.yMin, r.xMax, r.yMax);
            float size = label.Length == 1 ? 76f : 44f;
            Txt(rt, "BtnLabel" + id, label, size, on ? Color.white : InkFaint, TextAlignmentOptions.Center, FontStyles.Bold, r.xMin, r.yMin, r.xMax, r.yMax);
        }

        // ------------------------------------------------------------------ right: what the stats do
        static void BuildRight(RectTransform rt, HeroPageModel m)
        {
            Txt(rt, "Title", "Combat Statistics", 60f, Ink, TextAlignmentOptions.Center, FontStyles.Normal, 0.10f, 0.885f, 0.90f, 0.945f);
            Txt(rt, "Sub", m.hasPending ? "with the points you are trying out" : "including your class", 34f, InkSoft, TextAlignmentOptions.Center, FontStyles.Italic, 0.10f, 0.845f, 0.90f, 0.888f);
            Img(rt, "DividerTop", Frame, 0.14f, 0.835f, 0.86f, 0.839f);

            int n = Mathf.Min(10, m.rows.Count);
            for (int i = 0; i < n; i++)
            {
                var r = m.rows[i];
                float top = 0.828f - i * 0.071f, bottom = top - 0.066f;
                Txt(rt, "RowLabel" + i, r.label, 42f, Ink, TextAlignmentOptions.Left, FontStyles.Normal, 0.12f, bottom, 0.52f, top);
                string v = r.now;
                if (r.dir != 0) v += "  <color=#" + (r.dir > 0 ? "246B29" : "9E2118") + ">(" + r.change + ")</color>";
                var val = Txt(rt, "RowValue" + i, v, 44f, r.dir > 0 ? Good : (r.dir < 0 ? Bad : Ink), TextAlignmentOptions.Right, FontStyles.Bold, 0.46f, bottom, 0.88f, top);
                val.richText = true;
            }

            Img(rt, "DividerBottom", Frame, 0.14f, 0.108f, 0.86f, 0.112f);
            string note = m.hasPending ? "Press Confirm on the left page to keep these points." : "Quality, weapon and training add to these in a fight.";
            var t = Txt(rt, "Note", note, 32f, m.hasPending ? Gold : InkFaint, TextAlignmentOptions.Center, FontStyles.Italic, 0.12f, 0.050f, 0.88f, 0.104f);
            t.textWrappingMode = TextWrappingModes.Normal;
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

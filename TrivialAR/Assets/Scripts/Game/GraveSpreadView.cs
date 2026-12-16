using System.Collections.Generic;
using Fighters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game
{
    /// <summary>What one Roster spread shows: a living hero of the roster. Made by GameController (it knows the archetypes and the graves).</summary>
    public sealed class RosterHeroModel
    {
        public struct Talent { public string name; public int rank; }

        public FighterData hero;
        public bool active;                     // the hero who fights now
        public int reserveIndex = -1;           // place in SaveData.reserve (-1 = the active hero)
        public string title = "";               // epithet / earned title under the name ("" = none)
        public string classLine = "";           // "Paladin  -  Elite  -  Level 7"
        public readonly List<Talent> talents = new List<Talent>();   // learned talents (rank 1 or more)
        public FallenFighter memorial;          // their memorial in the Hall of the Fallen, if they have died before (null = never)
        public string bestStyle = "";
        public int bestStyleLevel;
    }

    /// <summary>
    /// The two graveyard pages of one fallen hero in the Book. Left page: the memorial (gravestone, name, title, how they fell).
    /// Right page: the legacy (victories, bosses, streak, mastery, last opponent). Built in code, so there is no prefab to set up;
    /// BookStage calls Create() and draws the result into a page picture like any other page.
    /// A hero who fell more than once also gets a second spread, the Chronicle of Deaths (chronicle = true): every death with its frozen epitaph.
    /// </summary>
    public static class GraveSpreadView
    {
        static readonly Color Parchment = new Color(0.93f, 0.87f, 0.72f, 1f);
        static readonly Color Frame = new Color(0.55f, 0.43f, 0.27f, 1f);
        static readonly Color Ink = new Color(0.18f, 0.12f, 0.07f, 1f);
        static readonly Color InkSoft = new Color(0.32f, 0.24f, 0.15f, 1f);
        static readonly Color Stone = new Color(0.66f, 0.64f, 0.60f, 1f);
        static readonly Color StoneEdge = new Color(0.30f, 0.28f, 0.25f, 1f);
        static readonly Color Earth = new Color(0.36f, 0.27f, 0.17f, 1f);
        static readonly Color Resurrected = new Color(0.10f, 0.45f, 0.22f, 1f);

        // ------------------------------------------------------------------ buttons on the pages (BookStage finds them with HitTest; same rectangles as the drawing)
        // Rectangles are fractions of the PAGE (x, y from the bottom left, width, height).
        public const int WidgetResurrect = 400;                 // on the left memorial page of a hero who is still dead
        public const int WidgetReserve = 500;                   // "Make active" of inactive hero 0-2 (index into SaveData.reserve) on their Roster page
        public const int ReserveMax = SaveData.RosterMax - 1;   // the inactive heroes (the active one makes the roster full)
        static readonly Rect ResurrectRect = new Rect(0.27f, 0.052f, 0.46f, 0.066f);

        /// <summary>A memorial that can still be used with a Scroll of Resurrection.</summary>
        public static bool CanResurrect(FallenFighter f) { return f != null && !f.resurrected; }

        /// <summary>The Resurrect button on the left memorial page under a point (fractions of the page, y from the bottom), or -1. The touch area is a bit bigger than the drawn button.</summary>
        public static int HitTestMemorial(FallenFighter f, float fx, float fy)
        {
            if (!CanResurrect(f)) return -1;
            return Grown(ResurrectRect).Contains(new Vector2(fx, fy)) ? WidgetResurrect : -1;
        }

        static readonly Rect MakeActiveRect = new Rect(0.27f, 0.052f, 0.46f, 0.066f);

        /// <summary>The "Make active" button on the left Roster page of an inactive hero under a point, or -1.</summary>
        public static int HitTestRoster(RosterHeroModel m, float fx, float fy)
        {
            if (m == null || m.active || m.reserveIndex < 0 || m.reserveIndex >= ReserveMax) return -1;
            return Grown(MakeActiveRect).Contains(new Vector2(fx, fy)) ? WidgetReserve + m.reserveIndex : -1;
        }

        static Rect Grown(Rect r) { r.xMin -= 0.018f; r.xMax += 0.018f; r.yMin -= 0.012f; r.yMax += 0.012f; return r; }

        /// <summary>resurrectScrolls: -1 = no Resurrect button; 0 = the button is drawn faded (no scroll); more = how many scrolls are owned.</summary>
        public static GameObject Create(Transform parent, bool rightPage, FallenFighter f, bool chronicle = false, int resurrectScrolls = -1)
        {
            var root = new GameObject(rightPage ? "GraveRight" : "GraveLeft", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            var rt = (RectTransform)root.transform;
            Frac(rt, 0f, 0f, 1f, 1f);

            Img(rt, "Background", Parchment, 0f, 0f, 1f, 1f);
            Img(rt, "FrameLine", Frame, 0.045f, 0.035f, 0.955f, 0.965f);
            Img(rt, "FrameInner", Parchment, 0.051f, 0.041f, 0.949f, 0.959f);

            if (chronicle) BuildChronicle(rt, f, rightPage);
            else if (rightPage) BuildRight(rt, f); else BuildLeft(rt, f, resurrectScrolls);
            return root;
        }

        // ------------------------------------------------------------------ left: the memorial
        static void BuildLeft(RectTransform rt, FallenFighter f, int resurrectScrolls)
        {
            Txt(rt, "Title", "HALL OF THE FALLEN", 64f, Ink, TextAlignmentOptions.Center, FontStyles.Bold, 0.10f, 0.855f, 0.90f, 0.93f);
            Txt(rt, "InMemory", "In memory of", 38f, InkSoft, TextAlignmentOptions.Center, FontStyles.Normal, 0.10f, 0.805f, 0.90f, 0.85f);

            // the gravestone: an arch (circle) on a block, standing on a mound, with a darker rim made by drawing a slightly bigger one first
            Color stone = Color.Lerp(Stone, Color.Lerp(FighterTiers.Tint(f.tier), Color.black, 0.35f), 0.22f);
            const float x0 = 0.35f, x1 = 0.65f, rim = 0.008f;
            Img(rt, "Mound", Earth, 0.27f, 0.450f, 0.73f, 0.484f);
            Img(rt, "StoneRimBody", StoneEdge, x0 - rim, 0.465f, x1 + rim, 0.670f);
            Circle(rt, "StoneRimArch", StoneEdge, x0 - rim, 0.552f - rim * 0.8f, x1 + rim, 0.792f + rim * 0.8f);
            Img(rt, "StoneBody", stone, x0, 0.470f, x1, 0.670f);
            Circle(rt, "StoneArch", stone, x0, 0.552f, x1, 0.792f);
            Txt(rt, "RIP", "R.I.P.", 56f, StoneEdge, TextAlignmentOptions.Center, FontStyles.Bold, x0 + 0.02f, 0.575f, x1 - 0.02f, 0.700f);
            Txt(rt, "StoneLevel", "Lv " + f.level, 36f, StoneEdge, TextAlignmentOptions.Center, FontStyles.Normal, x0 + 0.03f, 0.500f, x1 - 0.03f, 0.570f);

            Txt(rt, "Name", f.displayName, 62f, Ink, TextAlignmentOptions.Center, FontStyles.Bold, 0.08f, 0.372f, 0.92f, 0.440f);
            Txt(rt, "Epithet", GraveText.Epithet(f), 42f, InkSoft, TextAlignmentOptions.Center, FontStyles.Italic, 0.08f, 0.325f, 0.92f, 0.372f);

            var tierText = Txt(rt, "TierLevel", FighterTiers.Label(f.tier) + "  -  Level " + f.level, 38f,
                Color.Lerp(FighterTiers.Tint(f.tier), Color.black, 0.4f), TextAlignmentOptions.Center, FontStyles.Bold, 0.08f, 0.277f, 0.92f, 0.325f);

            Img(rt, "Divider", Frame, 0.18f, 0.262f, 0.82f, 0.266f);

            // with a Resurrect button under it the epitaph gets a little less room (it shrinks to fit)
            bool button = resurrectScrolls >= 0 && CanResurrect(f);
            var epitaph = Txt(rt, "Epitaph", GraveText.Epitaph(f), 46f, Ink, TextAlignmentOptions.Center, FontStyles.Italic, 0.12f, button ? 0.130f : 0.085f, 0.88f, 0.250f);
            epitaph.textWrappingMode = TextWrappingModes.Normal;
            if (button) DrawButton(rt, "Resurrect", ResurrectRect, resurrectScrolls > 0 ? Resurrected : Frame, resurrectScrolls > 0);

            // a hero who lives again keeps his memorial: it is stamped, not taken away
            if (f.resurrected)
            {
                var stamp = Txt(rt, "ResurrectedStamp", "RESURRECTED", 74f, Resurrected, TextAlignmentOptions.Center, FontStyles.Bold, 0.04f, 0.585f, 0.96f, 0.700f);
                stamp.rectTransform.localEulerAngles = new Vector3(0f, 0f, 11f);
                stamp.outlineWidth = 0.18f;
                stamp.outlineColor = new Color32(250, 244, 226, 255);
            }
        }

        // ------------------------------------------------------------------ right: the legacy
        static void BuildRight(RectTransform rt, FallenFighter f)
        {
            Txt(rt, "Title", "Legacy", 70f, Ink, TextAlignmentOptions.Center, FontStyles.Normal, 0.10f, 0.855f, 0.90f, 0.93f);
            Img(rt, "DividerTop", Frame, 0.14f, 0.835f, 0.86f, 0.839f);

            string style = string.IsNullOrEmpty(f.bestStyle) || f.bestStyleLevel <= 0 ? "Mastery" : f.bestStyle + " mastery";
            string[] labels = { "Victories", "Defeated bosses", "Longest streak", style, "Times fallen", "Times resurrected" };
            string[] values = { f.wins.ToString(), f.detailed ? f.bossesDefeated.ToString() : "-", f.detailed ? f.bestStreak.ToString() : "-",
                                f.detailed && f.bestStyleLevel > 0 ? f.bestStyleLevel.ToString() : "-",
                                f.TimesFallen.ToString(), f.TimesResurrected.ToString() };
            for (int i = 0; i < labels.Length; i++)
            {
                float top = 0.805f - i * 0.066f, bottom = top - 0.058f;
                Txt(rt, "Label" + i, labels[i], 44f, Ink, TextAlignmentOptions.Left, FontStyles.Normal, 0.12f, bottom, 0.74f, top);
                Txt(rt, "Value" + i, values[i], 46f, i == 5 && f.TimesResurrected > 0 ? Resurrected : Ink, TextAlignmentOptions.Right, FontStyles.Bold, 0.70f, bottom, 0.88f, top);
            }

            Img(rt, "DividerMid", Frame, 0.14f, 0.392f, 0.86f, 0.396f);

            Txt(rt, "EncounterLabel", f.TimesFallen > 1 ? "Latest encounter" : "Final encounter", 36f, InkSoft, TextAlignmentOptions.Center, FontStyles.Normal, 0.10f, 0.340f, 0.90f, 0.386f);
            Txt(rt, "Opponent", GraveText.Opponent(f), 54f, Ink, TextAlignmentOptions.Center, FontStyles.Bold, 0.08f, 0.268f, 0.92f, 0.340f);
            Txt(rt, "Occasion", GraveText.Occasion(f), 34f, InkSoft, TextAlignmentOptions.Center, FontStyles.Normal, 0.08f, 0.218f, 0.92f, 0.268f);

            var legend = Txt(rt, "Legend", GraveText.Legend(f), 46f, Ink, TextAlignmentOptions.Center, FontStyles.Italic, 0.12f, 0.085f, 0.88f, 0.208f);
            legend.textWrappingMode = TextWrappingModes.Normal;
        }

        // ------------------------------------------------------------------ the chronicle: every death of a hero who fell more than once
        // Up to six deaths (the latest six), three to a page. The words are the ones frozen in each record at the time of death.
        const int ChronicleMax = 6;

        static void BuildChronicle(RectTransform rt, FallenFighter f, bool rightPage)
        {
            int total = f.deaths != null ? f.deaths.Count : 0;
            int first = Mathf.Max(0, total - ChronicleMax);
            int shown = total - first;
            int leftCount = (shown + 1) / 2;
            int from = rightPage ? first + leftCount : first;
            int count = rightPage ? shown - leftCount : leftCount;

            Txt(rt, "Title", rightPage ? "Chronicle" : "Chronicle of Deaths", 62f, Ink, TextAlignmentOptions.Center, FontStyles.Bold, 0.10f, 0.865f, 0.90f, 0.935f);
            string sub = rightPage ? "continued" : f.displayName + ":  fallen " + f.TimesFallen + (f.TimesFallen == 1 ? " time" : " times") +
                                                   ",  returned " + f.TimesResurrected + (f.TimesResurrected == 1 ? " time" : " times");
            Txt(rt, "Sub", sub, 34f, InkSoft, TextAlignmentOptions.Center, FontStyles.Italic, 0.08f, 0.818f, 0.92f, 0.866f);
            if (!rightPage && first > 0)
                Txt(rt, "Earlier", "(" + first + " earlier death" + (first == 1 ? "" : "s") + " not shown)", 28f, InkSoft, TextAlignmentOptions.Center, FontStyles.Normal, 0.08f, 0.785f, 0.92f, 0.822f);

            for (int k = 0; k < count; k++)
            {
                var r = f.deaths[from + k];
                float top = 0.790f - k * 0.238f;
                if (k > 0) Img(rt, "Divider" + k, Frame, 0.14f, top + 0.008f, 0.86f, top + 0.011f);

                Txt(rt, "Head" + k, "Death " + r.number + "  -  Level " + r.heroLevel + "  -  Battle " + r.BattleNumber, 40f, Ink, TextAlignmentOptions.Center, FontStyles.Bold,
                    0.08f, top - 0.050f, 0.92f, top);
                string by = string.IsNullOrEmpty(r.killerName) ? "an unknown foe" : (r.killerIsBoss && !r.killerName.StartsWith("Boss ") ? "Boss " : "") + r.killerName;
                if (!string.IsNullOrEmpty(r.killerArchetype)) by += "  (" + r.killerArchetype + ")";
                Txt(rt, "By" + k, by + "  -  " + GraveText.ModeName(r.mode), 32f, InkSoft, TextAlignmentOptions.Center, FontStyles.Normal, 0.06f, top - 0.098f, 0.94f, top - 0.050f);
                var ep = Txt(rt, "Epitaph" + k, r.epitaph, 36f, Ink, TextAlignmentOptions.Center, FontStyles.Italic, 0.10f, top - 0.190f, 0.90f, top - 0.098f);
                ep.textWrappingMode = TextWrappingModes.Normal;
                bool latestAndDead = from + k == total - 1 && !r.resurrected;
                Txt(rt, "Fate" + k, r.resurrected ? "Resurrected" : (latestAndDead ? "Rests in the Hall of the Fallen" : "Rests"), 30f,
                    r.resurrected ? Resurrected : InkSoft, TextAlignmentOptions.Center, r.resurrected ? FontStyles.Bold : FontStyles.Normal,
                    0.10f, top - 0.228f, 0.90f, top - 0.190f);
            }
        }

        // ------------------------------------------------------------------ the Roster: your living heroes (SaveData.RosterMax in all), one spread each
        // Left page: who they are (name, title, class, quality, level), the four stats and the talents they have learned; "Make active" for one who waits.
        // Right page: their legacy, like the right page of a memorial. m == null: nobody is alive (the spread says so).
        public static GameObject CreateRoster(Transform parent, bool rightPage, RosterHeroModel m)
        {
            var root = new GameObject(rightPage ? "RosterRight" : "RosterLeft", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            var rt = (RectTransform)root.transform;
            Frac(rt, 0f, 0f, 1f, 1f);

            Img(rt, "Background", Parchment, 0f, 0f, 1f, 1f);
            Img(rt, "FrameLine", Frame, 0.045f, 0.035f, 0.955f, 0.965f);
            Img(rt, "FrameInner", Parchment, 0.051f, 0.041f, 0.949f, 0.959f);

            if (m == null || m.hero == null)
            {
                if (!rightPage)
                {
                    Txt(rt, "Title", "THE ROSTER", 64f, Ink, TextAlignmentOptions.Center, FontStyles.Bold, 0.10f, 0.865f, 0.90f, 0.935f);
                    var none = Txt(rt, "None", "No living heroes. Choose a new one, or bring one back from Memento Mori.", 40f, InkSoft,
                                   TextAlignmentOptions.Center, FontStyles.Italic, 0.12f, 0.40f, 0.88f, 0.60f);
                    none.textWrappingMode = TextWrappingModes.Normal;
                }
                return root;
            }
            if (rightPage) BuildRosterRight(rt, m); else BuildRosterLeft(rt, m);
            return root;
        }

        static void BuildRosterLeft(RectTransform rt, RosterHeroModel m)
        {
            var h = m.hero;
            Color tint = Color.Lerp(FighterTiers.Tint(h.tier), Color.black, 0.4f);
            Txt(rt, "Name", h.displayName, 60f, Ink, TextAlignmentOptions.Center, FontStyles.Bold, 0.08f, 0.875f, 0.92f, 0.940f);
            if (!string.IsNullOrEmpty(m.title))
                Txt(rt, "Title", m.title, 42f, InkSoft, TextAlignmentOptions.Center, FontStyles.Italic, 0.08f, 0.830f, 0.92f, 0.876f);
            Txt(rt, "Class", m.classLine, 38f, tint, TextAlignmentOptions.Center, FontStyles.Bold, 0.08f, 0.784f, 0.92f, 0.830f);
            Img(rt, "DividerTop", Frame, 0.14f, 0.770f, 0.86f, 0.774f);

            Txt(rt, "StatsHead", "Stats", 44f, Ink, TextAlignmentOptions.Left, FontStyles.Bold, 0.12f, 0.712f, 0.88f, 0.762f);
            string[] names = { "Might", "Ego", "Education", "Insight" };
            int[] values = { h.might, h.ego, h.education, h.insight };
            for (int i = 0; i < 4; i++)
            {
                float top = 0.708f - i * 0.054f, bottom = top - 0.050f;
                Txt(rt, "StatLabel" + i, names[i], 40f, Ink, TextAlignmentOptions.Left, FontStyles.Normal, 0.16f, bottom, 0.70f, top);
                Txt(rt, "StatValue" + i, values[i].ToString(), 42f, Ink, TextAlignmentOptions.Right, FontStyles.Bold, 0.70f, bottom, 0.86f, top);
            }
            Img(rt, "DividerMid", Frame, 0.14f, 0.480f, 0.86f, 0.484f);

            Txt(rt, "TalentsHead", "Talents", 44f, Ink, TextAlignmentOptions.Left, FontStyles.Bold, 0.12f, 0.422f, 0.88f, 0.472f);
            const int maxRows = 6;
            int shown = Mathf.Min(maxRows, m.talents.Count);
            for (int i = 0; i < shown; i++)
            {
                float top = 0.418f - i * 0.044f, bottom = top - 0.042f;
                Txt(rt, "TalentName" + i, m.talents[i].name, 36f, Ink, TextAlignmentOptions.Left, FontStyles.Normal, 0.16f, bottom, 0.74f, top);
                Txt(rt, "TalentRank" + i, m.talents[i].rank.ToString(), 38f, Ink, TextAlignmentOptions.Right, FontStyles.Bold, 0.74f, bottom, 0.86f, top);
            }
            if (m.talents.Count == 0)
                Txt(rt, "NoTalents", "None learned yet", 34f, InkSoft, TextAlignmentOptions.Left, FontStyles.Italic, 0.16f, 0.374f, 0.86f, 0.418f);
            else if (m.talents.Count > maxRows)
                Txt(rt, "MoreTalents", "and " + (m.talents.Count - maxRows) + " more", 30f, InkSoft, TextAlignmentOptions.Left, FontStyles.Italic, 0.16f, 0.418f - maxRows * 0.044f - 0.036f, 0.86f, 0.418f - maxRows * 0.044f);

            if (m.active)
                Txt(rt, "Active", "ACTIVE HERO", 46f, Resurrected, TextAlignmentOptions.Center, FontStyles.Bold, MakeActiveRect.xMin - 0.1f, MakeActiveRect.yMin, MakeActiveRect.xMax + 0.1f, MakeActiveRect.yMax);
            else if (m.reserveIndex >= 0)
                DrawButton(rt, "Make active", MakeActiveRect, Frame, true);
        }

        static void BuildRosterRight(RectTransform rt, RosterHeroModel m)
        {
            var h = m.hero;
            Txt(rt, "Title", "Legacy", 70f, Ink, TextAlignmentOptions.Center, FontStyles.Normal, 0.10f, 0.855f, 0.90f, 0.93f);
            Img(rt, "DividerTop", Frame, 0.14f, 0.835f, 0.86f, 0.839f);

            string style = string.IsNullOrEmpty(m.bestStyle) || m.bestStyleLevel <= 0 ? "Mastery" : m.bestStyle + " mastery";
            string[] labels = { "Victories", "Defeated bosses", "Longest streak", style, "Times fallen", "Times resurrected" };
            string[] values = { h.wins.ToString(), h.bossesDefeated.ToString(), h.bestStreak.ToString(), m.bestStyleLevel > 0 ? m.bestStyleLevel.ToString() : "-",
                                h.TimesFallen.ToString(), h.TimesResurrected.ToString() };
            for (int i = 0; i < labels.Length; i++)
            {
                float top = 0.805f - i * 0.066f, bottom = top - 0.058f;
                Txt(rt, "Label" + i, labels[i], 44f, Ink, TextAlignmentOptions.Left, FontStyles.Normal, 0.12f, bottom, 0.74f, top);
                Txt(rt, "Value" + i, values[i], 46f, i == 5 && h.TimesResurrected > 0 ? Resurrected : Ink, TextAlignmentOptions.Right, FontStyles.Bold, 0.70f, bottom, 0.88f, top);
            }
            Img(rt, "DividerMid", Frame, 0.14f, 0.392f, 0.86f, 0.396f);

            var f = m.memorial;
            if (f != null)
            {
                // a hero who has died before: the last death, in the words frozen on the memorial
                Txt(rt, "EncounterLabel", "Latest encounter", 36f, InkSoft, TextAlignmentOptions.Center, FontStyles.Normal, 0.10f, 0.340f, 0.90f, 0.386f);
                Txt(rt, "Opponent", GraveText.Opponent(f), 54f, Ink, TextAlignmentOptions.Center, FontStyles.Bold, 0.08f, 0.268f, 0.92f, 0.340f);
                Txt(rt, "Occasion", GraveText.Occasion(f), 34f, InkSoft, TextAlignmentOptions.Center, FontStyles.Normal, 0.08f, 0.218f, 0.92f, 0.268f);
                var legend = Txt(rt, "Legend", GraveText.Legend(f), 46f, Ink, TextAlignmentOptions.Center, FontStyles.Italic, 0.12f, 0.085f, 0.88f, 0.208f);
                legend.textWrappingMode = TextWrappingModes.Normal;
            }
            else
            {
                var never = Txt(rt, "Never", "Has never fallen. Long may it last.", 44f, InkSoft, TextAlignmentOptions.Center, FontStyles.Italic, 0.12f, 0.20f, 0.88f, 0.34f);
                never.textWrappingMode = TextWrappingModes.Normal;
            }
        }

        // A button drawn on the page: a coloured plate with a word, faded when it cannot be used now (the same look as the Hero page buttons).
        static void DrawButton(RectTransform rt, string label, Rect r, Color color, bool on)
        {
            Color plate = on ? color : new Color(color.r, color.g, color.b, 0.28f);
            Color faint = new Color(InkSoft.r, InkSoft.g, InkSoft.b, 0.55f);
            Img(rt, "BtnRim_" + label, on ? Ink : faint, r.xMin - 0.004f, r.yMin - 0.003f, r.xMax + 0.004f, r.yMax + 0.003f);
            Img(rt, "BtnBack_" + label, Parchment, r.xMin, r.yMin, r.xMax, r.yMax);
            Img(rt, "Btn_" + label, plate, r.xMin, r.yMin, r.xMax, r.yMax);
            Txt(rt, "BtnLabel_" + label, label, 42f, on ? Color.white : faint, TextAlignmentOptions.Center, FontStyles.Bold, r.xMin + 0.01f, r.yMin, r.xMax - 0.01f, r.yMax);
        }

        // ------------------------------------------------------------------ small UI helpers (same look as the other pages)
        static Sprite _circle;

        static Sprite CircleSprite()
        {
            if (_circle != null) return _circle;
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            float r = n * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - r) * (x + 0.5f - r) + (y + 0.5f - r) * (y + 0.5f - r));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(r - d)));
                }
            tex.Apply(false, true);
            _circle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return _circle;
        }

        static void Circle(Transform parent, string name, Color color, float x0, float y0, float x1, float y1)
        {
            var img = Img(parent, name, color, x0, y0, x1, y1);
            img.sprite = CircleSprite();
        }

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
            t.enableAutoSizing = true;          // long names and sentences shrink to fit instead of spilling off the page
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

    /// <summary>
    /// The words on a hero's graves: how they fell, against whom, and what they leave behind.
    /// The epitaph, the closing line and the epithet of a death are generated ONCE, when it happens (Freeze), and stored in its DeathRecord.
    /// Epitaph(f), Legend(f) and Epithet(f) only read what is stored, so new text variations never change an old memorial.
    /// (The Generate... methods are the generators; an old memorial without stored text is frozen from them when the save is loaded.)
    /// </summary>
    public static class GraveText
    {
        // ---- small helpers
        static int Seed(FallenFighter f)
        {
            unchecked
            {
                uint h = 2166136261;
                string s = (f.displayName ?? "") + "|" + f.fights + "|" + f.wins;
                if (f.deaths != null && f.deaths.Count > 1) s += "|d" + f.deaths.Count;      // a later death of the same hero reads differently (the first death keeps its old seed)
                for (int i = 0; i < s.Length; i++) { h ^= s[i]; h *= 16777619; }
                return (int)(h & 0x7fffffff);
            }
        }

        static string Pick(int seed, int salt, System.Collections.Generic.List<string> list)
        {
            return list[((seed >> (salt & 7)) + salt * 7) % list.Count];
        }

        static string Subj(Pronoun p) { return p == Pronoun.She ? "She" : (p == Pronoun.It ? "It" : "He"); }
        static string Poss(Pronoun p) { return p == Pronoun.She ? "her" : (p == Pronoun.It ? "its" : "his"); }
        static string PossCap(Pronoun p) { return p == Pronoun.She ? "Her" : (p == Pronoun.It ? "Its" : "His"); }

        static string Ordinal(int n)
        {
            int m100 = n % 100;
            if (m100 >= 11 && m100 <= 13) return n + "th";
            switch (n % 10) { case 1: return n + "st"; case 2: return n + "nd"; case 3: return n + "rd"; default: return n + "th"; }
        }

        static string KillerClean(FallenFighter f)
        {
            string n = f.killerName ?? "";
            if (n.StartsWith("Boss ")) n = n.Substring(5);
            return n.Trim();
        }

        // "the boss Cryptkeeper", "the undead Soul-Eater", "the robot TKR-8 The Obsolete", "Astrid the Unlucky"
        static string Who(FallenFighter f)
        {
            string n = KillerClean(f);
            if (n.Length == 0) return "an unknown foe";
            if (f.killerIsBoss) return "the boss " + n;
            if (f.killerKind == FallenKind.Undead) return "the undead " + n;
            if (f.killerKind == FallenKind.Robot) return "the robot " + n;
            return n;
        }

        public static int SeedPublic(FallenFighter f) { return Seed(f); }
        public static string WhoPublic(FallenFighter f) { return KillerClean(f).Length > 0 ? Who(f) : "an unknown foe"; }

        public static string ModeName(FightMode m)
        {
            switch (m)
            {
                case FightMode.Boss: return "Boss Fight";
                case FightMode.Group: return "Team Battle";
                case FightMode.GroupDeathMatch: return "Group Death Match";
                case FightMode.LastHero: return "Last Hero Standing";
                case FightMode.Expansion: return "Expansion Arena";
                default: return "Arena Fight to the Death";
            }
        }

        static string ModeLabel(FallenFighter f)
        {
            if (!f.detailed) return "";
            switch (f.mode)
            {
                case FightMode.Boss: return "Boss Fight";
                case FightMode.Group: return "Team Battle";
                case FightMode.GroupDeathMatch: return "Group Death Match";
                case FightMode.LastHero: return "Last Hero Standing";
                case FightMode.Expansion: return "Expansion Arena";
                default: return "Arena Fight to the Death";
            }
        }

        // ---- the pieces shown on the pages
        /// <summary>The epithet under the name: the one frozen at death (a hero who is alive again after his first death shows "The Returned").</summary>
        public static string Epithet(FallenFighter f)
        {
            var living = DeathLegacy.LivingEpithet(f);
            if (living != null) return living;
            var r = f.Latest;
            return r != null && !string.IsNullOrEmpty(r.epithet) ? r.epithet : GenerateEpithet(f);
        }

        public static string GenerateEpithet(FallenFighter f)
        {
            var legacy = DeathLegacy.PickText(LegacyKind.Epithet, DeathLegacy.Context(f));      // a rule for repeated deaths wins over the normal text
            if (legacy != null) return legacy;
            if (!f.detailed) return f.wins == 0 ? "The Unproven" : "The Fallen";
            if (f.bossesDefeated >= 3) return "The Boss Breaker";
            if (f.bestStreak >= 8) return "The Unbroken";
            if (f.wins >= 50) return "The Legendary";
            if (f.wins >= 20) return "The Undying";
            if (f.wins >= 10) return "The Veteran";
            if (f.bossesDefeated >= 1) return "The Boss Slayer";
            if (f.wins >= 3) return "The Rising";
            if (f.wins >= 1) return "The Hopeful";
            return "The Unproven";
        }

        public static string Opponent(FallenFighter f)
        {
            string n = KillerClean(f);
            if (n.Length == 0) return "Unknown";
            return f.killerIsBoss ? "Boss " + n : n;
        }

        public static string Occasion(FallenFighter f)
        {
            string mode = ModeLabel(f);
            string battle = "Battle " + Mathf.Max(1, f.fights);
            return mode.Length == 0 ? battle : battle + "  -  " + mode;
        }

        /// <summary>The epitaph frozen at the time of death.</summary>
        public static string Epitaph(FallenFighter f)
        {
            var r = f.Latest;
            return r != null && !string.IsNullOrEmpty(r.epitaph) ? r.epitaph : GenerateEpitaph(f);
        }

        public static string GenerateEpitaph(FallenFighter f)
        {
            var legacy = DeathLegacy.PickText(LegacyKind.Epitaph, DeathLegacy.Context(f));      // a rule for repeated deaths wins over the normal text
            if (legacy != null) return legacy;
            var p = f.Pron();
            string who = Who(f);
            string poss = Poss(p);
            string nth = f.fights > 1 ? Ordinal(f.fights) + " battle" : "very first battle";
            int seed = Seed(f);
            var o = new System.Collections.Generic.List<string>();

            if (!f.detailed)
            {
                o.Add("Fell against " + who + ".");
                o.Add("Lost " + poss + " life against " + who + ".");
                return Pick(seed, 1, o);
            }

            switch (f.mode)
            {
                case FightMode.Boss:
                    o.Add("Challenged " + who + " and paid for it with " + poss + " life.");
                    o.Add("Fell in a Boss Fight against " + who + ", in " + poss + " " + nth + ".");
                    o.Add("Slain by " + who + " in " + poss + " " + nth + ".");
                    break;
                case FightMode.Group:
                    o.Add("Fell in a Team Battle against " + who + ", in " + poss + " " + nth + ".");
                    o.Add("Lost " + poss + " life in a Team Battle, struck down by " + who + ".");
                    break;
                case FightMode.GroupDeathMatch:
                    o.Add("Fell in a Group Death Match, struck down by " + who + ".");
                    o.Add("Met " + poss + " end in a Group Death Match, in " + poss + " " + nth + ".");
                    break;
                case FightMode.LastHero:
                    o.Add("Fell in Last Hero Standing, beaten by " + who + " in " + poss + " " + nth + ".");
                    o.Add("Lost " + poss + " life in Last Hero Standing against " + who + ".");
                    break;
                case FightMode.Expansion:
                    o.Add("Held the line in the Expansion Arena until " + who + " broke through.");
                    o.Add("Fell in the Expansion Arena, struck down by " + who + " in " + poss + " " + nth + ".");
                    break;
                default:
                    o.Add("Fell against " + who + " in an Arena Fight to the Death!");
                    o.Add("Lost " + poss + " life against " + who + ".");
                    o.Add("Tragic defeat in " + poss + " " + nth + " against " + who + ".");
                    o.Add("Met " + poss + " end at the hands of " + who + " in the arena.");
                    break;
            }

            // a line only a ghoul or a machine would get
            if (f.heroKind == FallenKind.Undead) o.Add("Put back in the grave by " + who + " in " + poss + " " + nth + ".");
            if (f.heroKind == FallenKind.Robot) o.Add("Powered down for good by " + who + " in " + poss + " " + nth + ".");

            return Pick(seed, 2, o);
        }

        // ------------------------------------------------------------------ the closing line (right page): the tone follows the career
        // {killer} = who killed them.  Order: special cases of quality and record > boss fights > undead / robot jokes > how many victories.
        static readonly string[] Unproven =
        {
            "A promising career, tragically short on promises.", "Entered the arena. Never left.", "Glory awaited. Unfortunately, so did {killer}.",
            "History will remember... probably someone else.", "Came. Saw. Died.", "The shortest chapter in the book of legends.",
            "Great ambitions. Questionable execution."
        };
        static readonly string[] Rising =
        {
            "A spark of greatness, extinguished too soon.", "Not every legend is given time to grow.", "The arena demanded more than they could give.",
            "A warrior's journey, unfinished.", "Perhaps greatness awaited in another life."
        };
        static readonly string[] Veteran =
        {
            "Many came before. Few stood as long.", "Death was patient, but never forgotten.", "The arena claimed another of its finest.",
            "Victory became a habit. Defeat became eternal.", "Even the finest blade eventually breaks."
        };
        static readonly string[] Legendary =
        {
            "Death claimed the warrior, but not the legend.", "Generations shall speak of the battles fought here.",
            "The arena has lost a champion. History has gained a legend.", "Let those who follow strive to equal this legacy.",
            "Even Death stood in silent admiration."
        };
        static readonly string[] Undead =
        {
            "Returned to a more traditional state of death.", "Dead. Again.", "Apparently, immortality has its limitations.",
            "Death finally corrected its administrative error.", "The grave welcomes back an old acquaintance.",
            "The second funeral was considerably less expensive.", "Once risen, twice fallen.", "Rest in peace. This time, please."
        };
        static readonly string[] Robot =
        {
            "Fatal error: Fighter.exe has stopped responding.", "Warranty expired during combat.", "Critical system failure. No backup found.",
            "Permanently disconnected from the arena.", "Combat simulation terminated unexpectedly.", "Reboot unsuccessful.",
            "Final diagnostic: excessive structural damage.", "Spare parts may be available in the arena.",
            "No further software updates are planned.", "Have you tried turning it off and on again?"
        };
        static readonly string[] BossFirst =
        {
            "Ambition exceeded ability.", "A courageous decision. A terrible outcome.", "Perhaps a smaller opponent would have been advisable.",
            "Some challenges are best left unchallenged."
        };
        static readonly string[] BossSlayer =
        {
            "Even the hunter eventually becomes the hunted.", "Another giant stood between the warrior and eternity.",
            "The slayer has fallen, but the slain are not forgotten.", "Death finally found a worthy opponent."
        };

        /// <summary>The closing line frozen at the time of death.</summary>
        public static string Legend(FallenFighter f)
        {
            var r = f.Latest;
            return r != null && !string.IsNullOrEmpty(r.legend) ? r.legend : GenerateLegend(f);
        }

        public static string GenerateLegend(FallenFighter f)
        {
            var legacy = DeathLegacy.PickText(LegacyKind.Legend, DeathLegacy.Context(f));      // a rule for repeated deaths wins over the normal text
            if (legacy != null) return legacy;
            int seed = Seed(f);
            string line = null;

            // 1. Quality against destiny (the game's tiers: Elite = "legendary", High quality = "epic")
            var special = new System.Collections.Generic.List<string>();
            if (f.tier == FighterTier.Elite && f.wins == 0) special.Add("Legendary potential. Pathetic results.");
            if (f.tier == FighterTier.Elite && f.fights <= 1) special.Add("A legend in name alone.");
            if (f.tier == FighterTier.HighQuality && f.wins == 0) special.Add("An epic disappointment.");
            if (f.tier == FighterTier.Pathetic && f.wins >= 20) special.Add("Greatness was earned, not granted.");
            if (f.tier == FighterTier.Pathetic && f.detailed && f.bossesDefeated >= 1) special.Add("Against all expectations, a giant fell.");
            if (f.tier == FighterTier.Normal && f.wins >= 50) special.Add("There was nothing ordinary about this warrior.");
            if (special.Count > 0) line = Pick(seed, 3, special);

            // 2. Boss fights: a first challenge or a slayer meeting the end
            if (line == null && f.killerIsBoss)
                line = Pick(seed, 4, new System.Collections.Generic.List<string>(f.bossesDefeated >= 1 ? BossSlayer : BossFirst));

            // 3. Undead and robots get their own jokes most of the time
            if (line == null && (f.heroKind == FallenKind.Undead || f.heroKind == FallenKind.Robot) && (seed % 100) < 70)
                line = Pick(seed, 5, new System.Collections.Generic.List<string>(f.heroKind == FallenKind.Undead ? Undead : Robot));

            // 4. Otherwise by victories
            if (line == null)
            {
                string[] pool = f.wins <= 0 ? Unproven : (f.wins < 10 ? Rising : (f.wins < 50 ? Veteran : Legendary));
                line = Pick(seed, 6, new System.Collections.Generic.List<string>(pool));
            }

            string killer = KillerClean(f).Length > 0 ? Who(f) : "an unknown foe";
            return line.Replace("{killer}", killer);
        }

        // ------------------------------------------------------------------ freezing
        /// <summary>Writes the epitaph, legend and epithet of the LATEST death into its record, unless they are already there. Never changes a text that exists.</summary>
        public static void Freeze(FallenFighter f)
        {
            if (f == null || f.deaths == null || f.deaths.Count == 0) return;
            FreezeAt(f, f.deaths.Count - 1);
        }

        /// <summary>The same for the death with this index (the memorial is looked at as it was then).</summary>
        public static void FreezeAt(FallenFighter f, int index)
        {
            if (f == null || f.deaths == null || index < 0 || index >= f.deaths.Count) return;
            var r = f.deaths[index];
            if (!string.IsNullOrEmpty(r.epitaph) && !string.IsNullOrEmpty(r.legend) && !string.IsNullOrEmpty(r.epithet)) return;

            var view = index == f.deaths.Count - 1 ? f : f.ViewAt(index);
            if (string.IsNullOrEmpty(r.epithet)) r.epithet = GenerateEpithet(view);
            if (string.IsNullOrEmpty(r.epitaph)) r.epitaph = GenerateEpitaph(view);
            if (string.IsNullOrEmpty(r.legend)) r.legend = GenerateLegend(view);
        }
    }
}

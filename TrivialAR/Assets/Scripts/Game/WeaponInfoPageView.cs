using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Weaponary;

namespace Game
{
    /// <summary>
    /// Right page of an Armoury spread: name, kind of weapon, Damage / Reach bars (a Block bar for shields), a row of quality buttons
    /// (Low / Normal / Magical / Legendary) that show the same weapon at each quality, and the description. The page layout lives in the WeaponInfoPage
    /// prefab; the quality buttons are added here in code, in the empty row where the Speed bar used to be. The description is a field on the
    /// WeaponDefinition asset. The Armoury has ONE page per weapon: the quality is only previewed, nothing is stored on the weapon.
    /// </summary>
    public sealed class WeaponInfoPageView : MonoBehaviour
    {
        [Header("Parts (edit them in the prefab)")]
        [SerializeField] TMP_Text nameText;
        [SerializeField] TMP_Text typeText;
        [SerializeField] RectTransform[] statFills = new RectTransform[3];    // Damage, Reach, (Speed: hidden)
        [SerializeField] TMP_Text[] statValues = new TMP_Text[3];
        [SerializeField] TMP_Text attacksText;
        [SerializeField] TMP_Text descriptionText;

        [Header("Wording")]
        [SerializeField] string attacksFormat = "Moves:  {0}";
        [SerializeField] string noDescription = "Nobody has written about this weapon yet.";

        // ------------------------------------------------------------------ the quality buttons
        // Ids for BookStage's touch test. Rectangles are fractions of the PAGE (x, y from the bottom left); the drawing and the touch test share them.
        public const int WidgetQuality = 300;
        const float ChipsY = 0.585f, ChipsH = 0.065f, ChipsX = 0.08f, ChipW = 0.19f, ChipGap = 0.0267f;

        public static Rect QualityRect(int q)
        {
            return new Rect(ChipsX + q * (ChipW + ChipGap), ChipsY, ChipW, ChipsH);
        }

        /// <summary>Does this weapon have anything to preview? (A weapon has damage, a shield has its block; books have neither.)</summary>
        public static bool HasQualityPreview(WeaponDefinition def)
        {
            return def != null && (!def.hideStats || def.weaponClass == WeaponClass.ShieldOnly);
        }

        /// <summary>The quality button under a point of the right page (fractions of the page, y from the bottom), or -1. A bit bigger than drawn.</summary>
        public static int HitTest(WeaponDefinition def, float fx, float fy)
        {
            if (!HasQualityPreview(def)) return -1;
            for (int q = 0; q < 4; q++)
            {
                var r = QualityRect(q);
                r.xMin -= ChipGap * 0.5f; r.xMax += ChipGap * 0.5f; r.yMin -= 0.02f; r.yMax += 0.02f;
                if (r.Contains(new Vector2(fx, fy))) return WidgetQuality + q;
            }
            return -1;
        }

        /// <summary>Damage and speed of a weapon, the way the Book shows them (at Normal quality).</summary>
        public static void Measure(WeaponDefinition def, out float damage, out float reach, out float speedPercent)
        {
            damage = def != null ? def.baseDamage * def.damageScalar : 0f;
            reach = def != null ? def.reach * 100f : 0f;
            speedPercent = 100f;
            if (def == null || def.moveset == null || def.moveset.attacks == null || def.moveset.attacks.Count == 0) return;

            float sum = 0f, weights = 0f;
            foreach (var a in def.moveset.attacks)
            {
                if (a == null) continue;
                sum += a.speed * a.weight;
                weights += a.weight;
            }
            if (weights > 0f) speedPercent = sum / weights * 100f;
        }

        public void Fill(WeaponDefinition def, float maxDamage, float maxReach, float maxSpeed)
        {
            Fill(def, maxDamage, maxReach, maxSpeed, WeaponQuality.Normal, null);
        }

        /// <summary>Fills the page for one weapon at the quality being previewed. tuning (optional) gives the shield's block numbers.</summary>
        public void Fill(WeaponDefinition def, float maxDamage, float maxReach, float maxSpeed, WeaponQuality quality, Combat.CombatTuning tuning)
        {
            if (def == null) return;
            var cfg = WeaponQualityConfig.Current;
            var tier = cfg.Get(quality);

            HideSpeedRow();
            if (nameText != null)
            {
                nameText.text = def.displayName;
                if (tier.pageColour.a > 0.01f) nameText.color = tier.pageColour;      // Normal keeps the page's own ink
            }
            if (typeText != null) typeText.text = string.IsNullOrEmpty(def.armouryType) ? ClassLabel(def.weaponClass) : def.armouryType;

            if (def.weaponClass == WeaponClass.ShieldOnly)
            {
                // a shield's strength is how much of a blocked hit it takes away
                if (tuning == null) tuning = Combat.CombatTuning.Default();
                float factor = cfg.ScaleShieldFactor(tuning.blockDamageFactor, cfg.DefenceMul(quality));
                float block = Mathf.Clamp01(1f - factor);
                SetLabel("Label0", "Block");
                SetStat(0, block, 1f, Mathf.RoundToInt(block * 100f) + "%");
                SetStat(1, 0f, 1f, "-");
            }
            else if (def.hideStats)
            {
                // a book hits nothing by itself: dashes instead of numbers
                for (int i = 0; i < 2; i++) SetStat(i, 0f, 1f, "-");
            }
            else
            {
                float dmg, reach, speed;
                Measure(def, out dmg, out reach, out speed);
                dmg *= cfg.DamageMul(quality);                    // quality changes damage ...
                SetStat(0, dmg, maxDamage * Mathf.Max(1f, cfg.barHeadroom), Mathf.RoundToInt(dmg).ToString());
                SetStat(1, reach, maxReach, Mathf.RoundToInt(reach).ToString());   // ... and never reach
            }

            BuildQualityRow(def, quality);

            // The attack names (Chop, Slice ...) are a combat detail, not something to show the player.
            if (attacksText != null) attacksText.gameObject.SetActive(false);
            if (descriptionText != null)
            {
                descriptionText.text = string.IsNullOrEmpty(def.description) ? noDescription : def.description;
                if (Economy.ExpansionLoot.IsBlueprint(def.name)) descriptionText.text += "\n\n<b>Blueprint obtained</b>";   // Loot1: nothing is noted without one
            }
        }

        // ------------------------------------------------------------------ drawing
        // The Speed bar is not shown any more: hide its label, track and value (they are siblings in the page prefab, named Label2 / Bar2 / Value2)
        void HideSpeedRow()
        {
            if (statValues != null && statValues.Length > 2 && statValues[2] != null) statValues[2].gameObject.SetActive(false);
            if (statFills != null && statFills.Length > 2 && statFills[2] != null)
            {
                var bar = statFills[2].transform.parent;
                if (bar != null)
                {
                    bar.gameObject.SetActive(false);
                    if (bar.parent != null)
                    {
                        var label = bar.parent.Find("Label2");
                        if (label != null) label.gameObject.SetActive(false);
                    }
                }
            }
        }

        void SetLabel(string objectName, string text)
        {
            var t = transform.Find(objectName);
            if (t == null) return;
            var tmp = t.GetComponent<TMP_Text>();
            if (tmp != null) tmp.text = text;
        }

        void SetStat(int i, float value, float max, string label)
        {
            if (statValues != null && i < statValues.Length && statValues[i] != null) statValues[i].text = label;
            if (statFills != null && i < statFills.Length && statFills[i] != null)
            {
                var r = statFills[i];
                r.anchorMin = new Vector2(0f, r.anchorMin.y);
                r.anchorMax = new Vector2(Mathf.Clamp01(max > 0f ? value / max : 0f), r.anchorMax.y);
                r.offsetMin = Vector2.zero;
                r.offsetMax = Vector2.zero;
            }
        }

        static readonly Color ChipBack = new Color(0.80f, 0.72f, 0.55f, 0.55f);
        static readonly Color Ink = new Color(0.18f, 0.12f, 0.07f, 1f);
        static readonly Color Paper = new Color(0.96f, 0.92f, 0.82f, 1f);

        void BuildQualityRow(WeaponDefinition def, WeaponQuality selected)
        {
            var old = transform.Find("QualityRow");
            if (old != null) Destroy(old.gameObject);
            if (!HasQualityPreview(def)) return;

            var cfg = WeaponQualityConfig.Current;
            var row = new GameObject("QualityRow", typeof(RectTransform));
            row.transform.SetParent(transform, false);
            var rowRt = (RectTransform)row.transform;
            rowRt.anchorMin = Vector2.zero; rowRt.anchorMax = Vector2.one;
            rowRt.offsetMin = Vector2.zero; rowRt.offsetMax = Vector2.zero;

            for (int q = 0; q < 4; q++)
            {
                var tier = cfg.Get((WeaponQuality)q);
                bool on = q == (int)selected;
                Color accent = tier.pageColour.a > 0.01f ? tier.pageColour : Ink;
                var r = QualityRect(q);

                var chip = new GameObject("Chip" + q, typeof(RectTransform), typeof(Image));
                chip.transform.SetParent(row.transform, false);
                var rt = (RectTransform)chip.transform;
                rt.anchorMin = new Vector2(r.xMin, r.yMin);
                rt.anchorMax = new Vector2(r.xMax, r.yMax);
                rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
                var img = chip.GetComponent<Image>();
                img.color = on ? accent : ChipBack;
                img.raycastTarget = false;

                var label = new GameObject("Label", typeof(RectTransform));
                label.transform.SetParent(chip.transform, false);
                var lrt = (RectTransform)label.transform;
                lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
                lrt.offsetMin = Vector2.zero; lrt.offsetMax = Vector2.zero;
                var tmp = label.AddComponent<TextMeshProUGUI>();
                if (typeText != null) { tmp.font = typeText.font; tmp.fontSharedMaterial = typeText.fontSharedMaterial; }
                tmp.text = string.IsNullOrEmpty(tier.shortLabel) ? tier.label : tier.shortLabel;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = 14f; tmp.fontSizeMax = 30f;
                tmp.fontStyle = on ? FontStyles.Bold : FontStyles.Normal;
                tmp.color = on ? Paper : accent;
                tmp.raycastTarget = false;
            }
        }

        public static string ClassLabel(WeaponClass c)
        {
            switch (c)
            {
                case WeaponClass.TwoHand:          return "Two-handed";
                case WeaponClass.DualOneHand:      return "Dual wield";
                case WeaponClass.OneHandAndShield: return "One-handed, with shield";
                case WeaponClass.ShieldOnly:       return "Shield";
                default:                           return "One-handed";
            }
        }

        // "1H Chop!" -> "Chop", "Dualwield Stab!" -> "Stab", "Shield bash!" -> "Shield bash"
        static string MoveNames(WeaponDefinition def)
        {
            if (def.moveset == null || def.moveset.attacks == null || def.moveset.attacks.Count == 0)
                return def.attackClips != null && def.attackClips.Count > 0 ? def.attackClips.Count + " attacks" : "-";

            var seen = new List<string>();
            foreach (var a in def.moveset.attacks)
            {
                if (a == null || string.IsNullOrEmpty(a.label)) continue;
                string n = a.label.Trim().TrimEnd('!').Trim();
                foreach (var p in new[] { "1H ", "2H ", "Dualwield ", "Dual ", "Unarmed " })
                    if (n.StartsWith(p)) { n = n.Substring(p.Length); break; }
                if (n.Length > 0 && !seen.Contains(n)) seen.Add(n);
            }
            if (seen.Count == 0) return "-";
            var sb = new StringBuilder();
            for (int i = 0; i < seen.Count; i++) { if (i > 0) sb.Append(", "); sb.Append(seen[i]); }
            return sb.ToString();
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Fighters
{
    /// <summary>
    /// Historical growth (stats overhaul, Phase 1): works out and saves what every level-up adds, exactly once per level, from the
    /// attributes the fighter has at that moment. Numbers come from GrowthProfile; the archetype's base stats and growth multipliers
    /// from ArchetypeDefinition.baseStats. Used by ProgressionRules (players and generated enemies), FighterIdentity and StatSheet.
    /// </summary>
    public static class GrowthRules
    {
        /// <summary>Raise when the estimate for pre-overhaul heroes changes. Heroes already estimated are left alone.</summary>
        public const int MigrationVersion = 1;

        // FighterCatalog registers itself here (OnEnable), so code without a catalog (ProgressionRules) can find a fighter's archetype.
        static Func<string, ArchetypeDefinition> _resolver;

        public static void RegisterArchetypeResolver(Func<string, ArchetypeDefinition> resolver)
        {
            if (resolver != null) _resolver = resolver;
        }

        public static ArchetypeDefinition ArchetypeOf(FighterData d)
        {
            if (d == null || _resolver == null || string.IsNullOrEmpty(d.modelId)) return null;
            try { return _resolver(d.modelId); }
            catch (Exception) { return null; }
        }

        static GrowthProfile P(GrowthProfile p) { return p != null ? p : GrowthProfile.Current; }

        /// <summary>What one level adds for these attributes (fractions kept).</summary>
        public static GrowthGain GainFor(float might, float ego, float education, float insight, ArchetypeDefinition archetype, GrowthProfile profile = null)
        {
            var p = P(profile);
            var b = archetype != null && archetype.HasBaseStats ? archetype.baseStats : null;
            var g = new GrowthGain
            {
                hp = (p.hpBase + p.hpPerMight * might) * (b != null ? b.hpGrowth : 1f),
                physical = (p.physicalBase + p.physicalPerMight * might) * (b != null ? b.physicalGrowth : 1f),
                magical = (p.magicalBase + p.magicalPerEducation * education) * (b != null ? b.magicalGrowth : 1f),
                healing = (p.healingBase + p.healingPerEducation * education) * (b != null ? b.healingGrowth : 1f),
                armour = (p.armourBase + p.armourPerEgo * ego) * (b != null ? b.armourGrowth : 1f),
                resistance = (p.resistanceBase + p.resistancePerInsight * insight) * (b != null ? b.resistanceGrowth : 1f),
            };
            g.hp = Mathf.Max(0f, g.hp); g.physical = Mathf.Max(0f, g.physical); g.magical = Mathf.Max(0f, g.magical);
            g.healing = Mathf.Max(0f, g.healing); g.armour = Mathf.Max(0f, g.armour); g.resistance = Mathf.Max(0f, g.resistance);
            return g;
        }

        /// <summary>
        /// Gives a fighter its growth record if it has none. A level 1 fighter simply starts native. A fighter above level 1 without a
        /// record comes from a save made before the overhaul: its past levels are estimated ONCE (approved policy: every attribute starts
        /// at GrowthProfile.migrationStartAttribute, 7, and rises evenly to today's value) and marked Estimated. Safe to call any number of times.
        /// </summary>
        public static void EnsureInitialised(FighterData d, GrowthProfile profile = null)
        {
            if (d == null) return;
            if (d.growth == null) d.growth = new HeroGrowth();
            if (d.growth.IsInitialised) return;

            var p = P(profile);
            int level = Math.Max(1, d.level);
            if (level <= 1)
            {
                d.growth.lastGrowthLevel = 1;
                d.growth.origin = (int)GrowthOrigin.Native;
                d.growth.profileVersion = p.version;
                return;
            }
            Estimate(d, ArchetypeOf(d), p);
        }

        static void Estimate(FighterData d, ArchetypeDefinition archetype, GrowthProfile p)
        {
            BackupSaveOnce();
            var g = d.growth;
            int level = Math.Max(1, d.level);
            int levels = level - 1;
            float s = p.migrationStartAttribute;
            for (int k = 0; k < levels; k++)
            {
                float t = (float)k / levels;   // the attributes the hero had when it left level k+1
                g.Add(GainFor(Mathf.Lerp(s, d.might, t), Mathf.Lerp(s, d.ego, t), Mathf.Lerp(s, d.education, t), Mathf.Lerp(s, d.insight, t), archetype, p));
            }
            g.lastGrowthLevel = level;
            g.origin = (int)GrowthOrigin.Estimated;
            g.estimatedLevels = levels;
            g.migrationVersion = MigrationVersion;
            g.profileVersion = p.version;
            Debug.Log("[Growth] Estimated " + levels + " past levels for " + d.displayName + " (level " + level + "): +" + Mathf.RoundToInt(g.hp) + " HP.");
        }

        /// <summary>
        /// Call right BEFORE d.level++ (ProgressionRules does). Adds the growth for the level being reached, using the attributes the
        /// fighter has now, unless that level was already grown. Returns what was added (zero if nothing).
        /// </summary>
        public static GrowthGain ApplyLevelUp(FighterData d, GrowthProfile profile = null)
        {
            if (d == null) return default(GrowthGain);
            var p = P(profile);
            EnsureInitialised(d, p);
            int next = d.level + 1;
            if (next <= d.growth.lastGrowthLevel) return default(GrowthGain);   // exactly once per level

            var gain = GainFor(d.might, d.ego, d.education, d.insight, ArchetypeOf(d), p);
            d.growth.Add(gain);
            d.growth.lastGrowthLevel = next;
            d.growth.profileVersion = p.version;
            if (d.growth.origin == (int)GrowthOrigin.None) d.growth.origin = (int)GrowthOrigin.Native;
            return gain;
        }

        /// <summary>True while combat uses the new HP (GrowthProfile, off by default until Phase 2) (base + might + growth). False = the old 120 + 16 x MIGHT + 8 per level.</summary>
        public static bool GrowthHpInCombat { get { return StatTuning.On; } }   // StatTuning's master switch

        /// <summary>Max HP before percentage modifiers (skills). might = the MIGHT to use (the Hero pages pass a previewed value).</summary>
        public static float UnmodifiedMaxHP(FighterData d, ArchetypeDefinition archetype, int might)
        {
            var p = GrowthProfile.Current;
            if (!StatTuning.On) return StatRules.HpBase + StatRules.HpPerMight * might + StatRules.LegacyHpPerLevel * (Math.Max(1, d.level) - 1);
            EnsureInitialised(d, p);
            float baseHp = archetype != null && archetype.HasBaseStats ? archetype.baseStats.maxHealth : p.legacyBaseHp;
            return baseHp + p.immediateHpPerMight * might + d.growth.hp;
        }

        /// <summary>Level-up lines ("Maximum HP +27"), largest first in the usual order. Zeros are left out.</summary>
        public static List<string> Lines(GrowthGain g)
        {
            var lines = new List<string>();
            Line(lines, "Maximum HP", g.hp);
            Line(lines, "Physical power", g.physical);
            Line(lines, "Magical power", g.magical);
            Line(lines, "Healing power", g.healing);
            Line(lines, "Armour", g.armour);
            Line(lines, "Resistance", g.resistance);
            return lines;
        }

        static void Line(List<string> lines, string label, float v)
        {
            if (v < 0.05f) return;
            lines.Add(label + " +" + Format(v));
        }

        public static string Format(float v)
        {
            return v.ToString(Mathf.Abs(v - Mathf.Round(v)) < 0.05f ? "0" : "0.0", System.Globalization.CultureInfo.InvariantCulture);
        }

        static bool _backedUp;

        // Before the first estimate of a session, keep a copy of the save as it was (once, never overwritten).
        static void BackupSaveOnce()
        {
            if (_backedUp || !Application.isPlaying) return;   // editor tools (Growth Report) never touch the save
            _backedUp = true;
            try
            {
                string save = Path.Combine(Application.persistentDataPath, "save.json");
                string bak = Path.Combine(Application.persistentDataPath, "save.pre-growth.bak");
                if (File.Exists(save) && !File.Exists(bak))
                {
                    File.Copy(save, bak);
                    Debug.Log("[Growth] Kept a copy of the save from before the stats overhaul: " + bak);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Growth] Could not back up the save: " + e.Message);
            }
        }
    }
}

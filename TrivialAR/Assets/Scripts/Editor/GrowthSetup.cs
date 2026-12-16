#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Fighters;
using UnityEditor;
using UnityEngine;

// Put in Assets/Scripts/Editor/
// Stats overhaul, Phase 1 (historical growth). Menus:
//   Tools > Kaiju > Stats > Set Up Growth Profile                    creates Assets/Resources/GrowthProfile.asset if missing (never overwrites)
//   Tools > Kaiju > Stats > Set Archetype Base Stats                 fills archetypes that have no base stats yet (never overwrites)
//   Tools > Kaiju > Stats > Set Archetype Base Stats (overwrite)      writes the table below over every archetype again (DESTRUCTIVE to hand edits)
//   Tools > Kaiju > Stats > Set Up Stat Tuning                       creates Assets/Resources/StatTuning.asset if missing (never overwrites)
//   Tools > Kaiju > Stats > Set Archetype Growth Multipliers         fills archetypes whose multipliers are all still 1 (never overwrites)
//   Tools > Kaiju > Stats > Set Archetype Growth Multipliers (overwrite)   writes the table below again (DESTRUCTIVE to hand edits)
//   Tools > Kaiju > Testing > Growth Report                          generates test fighters in memory and writes LabReports/growth_report.csv
// All are safe to run twice. None of them reads or writes the save file.
namespace KaijuTools
{
    public static class GrowthSetup
    {
        const string ProfilePath = "Assets/Resources/GrowthProfile.asset";

        // HP, Physical, Magical, Healing, Armour, Resistance. The first ten are Carl's provisional values; the rest are the Phase 0 proposals.
        static readonly Dictionary<string, float[]> Table = new Dictionary<string, float[]>
        {
            { "Farmer",              new float[] { 140, 12,  2,  5,  5,  5 } },
            { "Paladin_with_Helmet", new float[] { 160, 12, 12, 12, 10, 10 } },
            { "Barbarian",           new float[] { 180, 18,  2,  2,  5,  3 } },
            { "Ninja",               new float[] {  90, 15,  3,  2,  3,  5 } },
            { "Cleric",              new float[] { 100,  5, 18, 22,  4, 12 } },
            { "Lorekeeper",          new float[] {  80,  3, 22, 10,  2, 15 } },
            { "Robot_One",           new float[] { 150, 15,  2,  5, 15,  5 } },
            { "OrcBrute",            new float[] { 220, 20,  1,  1, 12,  3 } },
            { "Skeleton_Warrior",    new float[] { 120, 14,  5,  3,  8,  8 } },
            { "Monstrosity",         new float[] { 250, 22,  3,  2,  8,  3 } },

            { "4GTN",                new float[] { 110, 16,  2,  2, 10,  6 } },
            { "Engineer",            new float[] { 120, 10,  8, 10,  8,  6 } },
            { "OrcRaider",           new float[] { 170, 16,  1,  1,  8,  3 } },
            { "RogueHooded",         new float[] {  95, 14,  3,  2,  3,  5 } },
            { "SpaceRanger",         new float[] { 110, 14,  4,  4,  8,  8 } },
            { "Tiefling",            new float[] { 100, 10, 16,  4,  4, 12 } },
            { "Vampire",             new float[] { 120, 15, 10,  8,  4, 10 } },

            { "Caveman",             new float[] { 180, 16,  1,  2,  4,  2 } },
            { "Fallen_Paladin",      new float[] { 140, 15, 12,  4, 10, 10 } },
            { "Necromancer",         new float[] {  85,  4, 20,  8,  2, 14 } },
            { "Skeleton_Minion",     new float[] {  80,  9,  2,  0,  4,  6 } },
            { "Skeleton_Rogue",      new float[] {  90, 13,  2,  0,  3,  6 } },
            { "Werewolf_Wolf",       new float[] { 150, 18,  1,  4,  4,  4 } },

            { "BlackKnight",         new float[] { 240, 20,  4,  2, 18,  8 } },
            { "Clanker",             new float[] { 280, 18,  1,  2, 20,  4 } },
            { "FrostGolem",          new float[] { 300, 18,  8,  2, 14, 14 } },
            { "Skeleton_Golem",      new float[] { 260, 20,  4,  2, 12,  8 } },

            // roster additions, approved by Carl 14 Dec 2026 (Robot_Two = Scout Automaton)
            { "Knight",              new float[] { 150, 14,  2,  4, 14,  6 } },
            { "Mage",                new float[] {  80,  3, 22,  6,  2, 14 } },
            { "Skeleton_Mage",       new float[] {  85,  4, 20,  0,  3, 12 } },
            { "Druid",               new float[] { 110,  8, 14, 16,  6, 10 } },
            { "Witch",               new float[] {  90,  5, 18,  6,  3, 12 } },
            { "Robot_Two",           new float[] { 110, 13,  2,  4, 10,  4 } },
            { "CombatMech",          new float[] { 170, 17,  2,  3, 16,  4 } },
        };

        // Growth multipliers: HP, Physical, Magical, Healing, Armour, Resistance. Carl's nine (13 Dec review) and eighteen proposals.
        // Changing them only affects levels gained AFTER the change: growth already saved on a hero is never recalculated.
        static readonly Dictionary<string, float[]> GrowthTable = new Dictionary<string, float[]>
        {
            { "Farmer",              new float[] { 1.2f, 1.0f, 0.6f, 1.0f, 1.0f, 1.0f } },
            { "Barbarian",           new float[] { 1.3f, 1.4f, 0.4f, 0.5f, 1.0f, 0.7f } },
            { "Paladin_with_Helmet", new float[] { 1.2f, 1.1f, 1.1f, 1.2f, 1.3f, 1.3f } },
            { "Ninja",               new float[] { 0.7f, 1.3f, 0.6f, 0.6f, 0.6f, 1.0f } },
            { "Cleric",              new float[] { 0.8f, 0.5f, 1.4f, 1.6f, 0.7f, 1.3f } },
            { "Lorekeeper",          new float[] { 0.6f, 0.4f, 1.6f, 1.2f, 0.5f, 1.5f } },
            { "Robot_One",           new float[] { 1.2f, 1.2f, 0.6f, 0.8f, 1.5f, 0.8f } },
            { "OrcBrute",            new float[] { 1.4f, 1.4f, 0.4f, 0.5f, 1.3f, 0.7f } },
            { "Monstrosity",         new float[] { 1.6f, 1.4f, 0.5f, 0.8f, 1.2f, 0.7f } },

            { "Skeleton_Warrior",    new float[] { 0.9f, 1.3f, 0.6f, 0.4f, 1.1f, 1.0f } },
            { "4GTN",                new float[] { 0.9f, 1.3f, 0.5f, 0.5f, 1.1f, 0.8f } },
            { "Engineer",            new float[] { 1.0f, 0.8f, 1.0f, 1.2f, 1.1f, 0.9f } },
            { "OrcRaider",           new float[] { 1.3f, 1.3f, 0.4f, 0.5f, 1.1f, 0.7f } },
            { "RogueHooded",         new float[] { 0.7f, 1.3f, 0.6f, 0.5f, 0.6f, 1.0f } },
            { "SpaceRanger",         new float[] { 0.9f, 1.2f, 0.8f, 0.6f, 1.0f, 1.0f } },
            { "Tiefling",            new float[] { 0.8f, 0.7f, 1.5f, 0.6f, 0.6f, 1.3f } },
            { "Vampire",             new float[] { 1.0f, 1.2f, 1.1f, 1.0f, 0.7f, 1.1f } },
            { "Caveman",             new float[] { 1.4f, 1.3f, 0.3f, 0.6f, 0.8f, 0.5f } },
            { "Fallen_Paladin",      new float[] { 1.1f, 1.2f, 1.1f, 0.5f, 1.3f, 1.2f } },
            { "Necromancer",         new float[] { 0.6f, 0.4f, 1.7f, 0.9f, 0.5f, 1.4f } },
            { "Skeleton_Minion",     new float[] { 0.6f, 0.8f, 0.4f, 0.0f, 0.8f, 0.8f } },
            { "Skeleton_Rogue",      new float[] { 0.6f, 1.2f, 0.4f, 0.0f, 0.6f, 0.8f } },
            { "Werewolf_Wolf",       new float[] { 1.2f, 1.5f, 0.3f, 0.8f, 0.8f, 0.6f } },
            { "BlackKnight",         new float[] { 1.5f, 1.4f, 0.5f, 0.4f, 1.6f, 1.0f } },
            { "Clanker",             new float[] { 1.7f, 1.3f, 0.3f, 0.4f, 1.7f, 0.6f } },
            { "FrostGolem",          new float[] { 1.8f, 1.3f, 1.0f, 0.4f, 1.3f, 1.4f } },
            { "Skeleton_Golem",      new float[] { 1.6f, 1.5f, 0.6f, 0.3f, 1.2f, 1.0f } },

            // roster additions, approved by Carl 14 Dec 2026. Skeleton_Mage healing growth is 0 on purpose (kept as 0, never a default).
            { "Knight",              new float[] { 1.2f, 1.2f, 0.5f, 0.6f, 1.4f, 0.9f } },
            { "Mage",                new float[] { 0.6f, 0.4f, 1.7f, 0.8f, 0.5f, 1.4f } },
            { "Skeleton_Mage",       new float[] { 0.6f, 0.4f, 1.6f, 0.0f, 0.6f, 1.2f } },
            { "Druid",               new float[] { 1.0f, 0.7f, 1.3f, 1.4f, 0.8f, 1.1f } },
            { "Witch",               new float[] { 0.7f, 0.5f, 1.6f, 0.7f, 0.6f, 1.3f } },
            { "Robot_Two",           new float[] { 1.0f, 1.2f, 0.5f, 0.6f, 1.2f, 0.7f } },
            { "CombatMech",          new float[] { 1.3f, 1.3f, 0.4f, 0.4f, 1.5f, 0.6f } },
        };

        [MenuItem("Tools/Kaiju/Stats/Set Archetype Growth Multipliers")]
        public static void SetGrowthMultipliers() { ApplyGrowth(false); }

        [MenuItem("Tools/Kaiju/Stats/Set Archetype Growth Multipliers (overwrite)")]
        public static void SetGrowthMultipliersOverwrite()
        {
            if (!EditorUtility.DisplayDialog("Overwrite archetype growth multipliers?",
                "Every archetype in the table gets the table's growth multipliers again. Hand edits are lost. Growth already saved on heroes is not touched.",
                "Overwrite", "Cancel")) return;
            ApplyGrowth(true);
        }

        static void ApplyGrowth(bool overwrite)
        {
            int set = 0, kept = 0, characters = 0;
            var missing = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:ArchetypeDefinition"))
            {
                var a = AssetDatabase.LoadAssetAtPath<ArchetypeDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (a == null) continue;
                if (a.isCharacter) { characters++; continue; }
                float[] v;
                if (!GrowthTable.TryGetValue(a.Id, out v)) { missing.Add(a.Id); continue; }
                if (a.baseStats == null) a.baseStats = new ArchetypeBaseStats();
                var b = a.baseStats;
                bool untouched = b.hpGrowth == 1f && b.physicalGrowth == 1f && b.magicalGrowth == 1f && b.healingGrowth == 1f && b.armourGrowth == 1f && b.resistanceGrowth == 1f;
                if (!untouched && !overwrite) { kept++; continue; }

                Undo.RecordObject(a, "Set archetype growth multipliers");
                b.hpGrowth = v[0]; b.physicalGrowth = v[1]; b.magicalGrowth = v[2];
                b.healingGrowth = v[3]; b.armourGrowth = v[4]; b.resistanceGrowth = v[5];
                EditorUtility.SetDirty(a);
                set++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Growth] Growth multipliers set on " + set + " archetypes, " + kept + " already had their own (left alone), " + characters + " characters skipped."
                      + (missing.Count > 0 ? " Not in the table (left alone): " + string.Join(", ", missing.ToArray()) : ""));
        }

        [MenuItem("Tools/Kaiju/Stats/Set Up Growth Profile")]
        public static void SetUpProfile()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            var p = AssetDatabase.LoadAssetAtPath<GrowthProfile>(ProfilePath);
            if (p == null)
            {
                p = ScriptableObject.CreateInstance<GrowthProfile>();
                AssetDatabase.CreateAsset(p, ProfilePath);
                AssetDatabase.SaveAssets();
                Debug.Log("[Growth] Created " + ProfilePath);
            }
            else Debug.Log("[Growth] " + ProfilePath + " already exists. Left as it is.");
            Selection.activeObject = p;
        }

        const string TuningPath = "Assets/Resources/StatTuning.asset";

        [MenuItem("Tools/Kaiju/Stats/Set Up Stat Tuning")]
        public static void SetUpTuning()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            var t = AssetDatabase.LoadAssetAtPath<StatTuning>(TuningPath);
            if (t == null)
            {
                t = ScriptableObject.CreateInstance<StatTuning>();
                AssetDatabase.CreateAsset(t, TuningPath);
                AssetDatabase.SaveAssets();
                Debug.Log("[Growth] Created " + TuningPath + " (New Stats In Combat is off: tick it to fight with the new stats).");
            }
            else Debug.Log("[Growth] " + TuningPath + " already exists. Left as it is.");
            Selection.activeObject = t;
        }

        [MenuItem("Tools/Kaiju/Stats/Set Archetype Base Stats")]
        public static void SetBaseStats() { Apply(false); }

        [MenuItem("Tools/Kaiju/Stats/Set Archetype Base Stats (overwrite)")]
        public static void SetBaseStatsOverwrite()
        {
            if (!EditorUtility.DisplayDialog("Overwrite archetype base stats?",
                "Every archetype in the table gets the table's base stats again. Hand edits to base stats are lost. Growth multipliers are left alone.",
                "Overwrite", "Cancel")) return;
            Apply(true);
        }

        static void Apply(bool overwrite)
        {
            int set = 0, kept = 0, characters = 0;
            var missing = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:ArchetypeDefinition"))
            {
                var a = AssetDatabase.LoadAssetAtPath<ArchetypeDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (a == null) continue;
                if (a.isCharacter) { characters++; continue; }   // Murray and friends do not fight
                float[] v;
                if (!Table.TryGetValue(a.Id, out v)) { missing.Add(a.Id); continue; }
                if (a.baseStats == null) a.baseStats = new ArchetypeBaseStats();
                if (a.baseStats.hasBaseStats && !overwrite) { kept++; continue; }

                Undo.RecordObject(a, "Set archetype base stats");
                a.baseStats.maxHealth = v[0];
                a.baseStats.physicalPower = v[1];
                a.baseStats.magicalPower = v[2];
                a.baseStats.healingPower = v[3];
                a.baseStats.armour = v[4];
                a.baseStats.resistance = v[5];
                a.baseStats.hasBaseStats = true;
                EditorUtility.SetDirty(a);
                set++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Growth] Base stats set on " + set + " archetypes, " + kept + " already had them (left alone), " + characters + " characters skipped."
                      + (missing.Count > 0 ? " Not in the table (left alone): " + string.Join(", ", missing.ToArray()) : ""));
        }

        // ------------------------------------------------------------------ report and checks

        static readonly int[] Levels = { 1, 5, 10, 20, 30, 50 };

        [MenuItem("Tools/Kaiju/Testing/Growth Report")]
        public static void Report()
        {
            var profile = GrowthProfile.Current;
            var inv = CultureInfo.InvariantCulture;
            var csv = new StringBuilder();
            csv.AppendLine("growthProfileVersion," + profile.version + ",seed,12345");
            var header = new StringBuilder("archetype,level,might,ego,education,insight,maxHP_unmodified,oldMaxHP,growthHP,physical,magical,healing,armour,resistance,mirrorHit,mirrorHitsToKill,oldMirrorHitsToKill");
            foreach (WeaponScaling m in System.Enum.GetValues(typeof(WeaponScaling)))
                foreach (var qn in QualityNames) header.Append(",attack_").Append(m.ToString().Substring(0, 1)).Append("_").Append(qn);
            csv.AppendLine(header.ToString());
            var tuning = StatTuning.Current;
            const float sword = 25f;   // a Normal one-handed sword, for the mirror columns

            int archetypes = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:ArchetypeDefinition"))
            {
                var a = AssetDatabase.LoadAssetAtPath<ArchetypeDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (a == null || a.isCharacter || a.modelIds == null || a.modelIds.Count == 0) continue;
                archetypes++;
                foreach (int level in Levels)
                {
                    var d = TestFighter(a.modelIds[0], 7, 7, 7, 7);
                    ProgressionRules.ScaleToLevel(d, level, new System.Random(12345));   // seeded: the same report every time
                    // the new max HP, worked out here so the report shows it even while GrowthProfile keeps combat on the old HP
                    float hp = (a.HasBaseStats ? a.baseStats.maxHealth : profile.legacyBaseHp) + profile.immediateHpPerMight * d.might + d.growth.hp;
                    float oldHp = StatRules.HpBase + StatRules.HpPerMight * d.might + StatRules.LegacyHpPerLevel * (d.level - 1);
                    float b = 0;
                    var bs = a.HasBaseStats ? a.baseStats : null;
                    csv.AppendLine(string.Join(",", new[]
                    {
                        a.Id, level.ToString(), d.might.ToString(), d.ego.ToString(), d.education.ToString(), d.insight.ToString(),
                        hp.ToString("0.0", inv), oldHp.ToString("0.0", inv), d.growth.hp.ToString("0.0", inv),
                        ((bs != null ? bs.physicalPower : b) + d.growth.physical).ToString("0.0", inv),
                        ((bs != null ? bs.magicalPower : b) + d.growth.magical).ToString("0.0", inv),
                        ((bs != null ? bs.healingPower : b) + d.growth.healing).ToString("0.0", inv),
                        ((bs != null ? bs.armour : b) + d.growth.armour).ToString("0.0", inv),
                        ((bs != null ? bs.resistance : b) + d.growth.resistance).ToString("0.0", inv),
                        MirrorHit(d, bs, tuning, sword).ToString("0.0", inv),
                        (hp / Mathf.Max(1f, MirrorHit(d, bs, tuning, sword) * StatTuning.ArmourFactor((bs != null ? bs.armour : 0f) + d.growth.armour, d.level, 0f, 0f, false))).ToString("0.0", inv),
                        (oldHp / (sword * (1f + 0.05f * d.might))).ToString("0.0", inv),
                    }) + AlternativeColumns(d, bs, tuning, sword, inv));
                }
            }

            var checks = RunChecks();
            csv.AppendLine();
            csv.AppendLine("check,result");
            foreach (var c in checks) csv.AppendLine(c);

            string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "LabReports");
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, "growth_report.csv");
            File.WriteAllText(file, csv.ToString());
            Debug.Log("[Growth] Report for " + archetypes + " archetypes written to " + file + "\n" + string.Join("\n", checks.ToArray()));
        }

        // One plain sword hit of this fighter with the new stats, no crit, style, skills or defences (what DamageCalculator.Compute does).
        static float MirrorHit(FighterData d, ArchetypeBaseStats bs, StatTuning t, float weapon)
        {
            return AttackWith(d, bs, t, weapon, 1f, t.weaponScaling);
        }

        // HitMath with a given quality and weapon scaling alternative (a one-handed weapon, proficiency 5 for D).
        static float AttackWith(FighterData d, ArchetypeBaseStats bs, StatTuning t, float weapon, float quality, WeaponScaling mode)
        {
            float w = weapon * quality * HitMath.WeaponScale(d.level, d.might, t);
            float power = (bs != null ? bs.physicalPower : 0f) + d.growth.physical;
            return HitMath.AttackBase(w, quality, power, t.physicalCoefficient, ProgressionRules.OneHand, 5f, mode, t);
        }

        static readonly float[] Qualities = { 0.8f, 1f, 1.25f, 1.6f };
        static readonly string[] QualityNames = { "Low", "Normal", "Magical", "Legendary" };

        // Mathematical estimate: the attack base of a Normal sword at each quality under each weapon scaling alternative.
        static string AlternativeColumns(FighterData d, ArchetypeBaseStats bs, StatTuning t, float weapon, CultureInfo inv)
        {
            var sb = new StringBuilder();
            foreach (WeaponScaling m in System.Enum.GetValues(typeof(WeaponScaling)))
                foreach (float q in Qualities) sb.Append(",").Append(AttackWith(d, bs, t, weapon, q, m).ToString("0.0", inv));
            return sb.ToString();
        }

        static FighterData TestFighter(string modelId, int might, int ego, int education, int insight)
        {
            return new FighterData { displayName = "Test " + modelId, modelId = modelId, might = might, ego = ego, education = education, insight = insight, level = 1 };
        }

        /// <summary>Small self-checks of the growth rules. Pure data, nothing saved.</summary>
        static List<string> RunChecks()
        {
            var r = new List<string>();

            // 1. Exactly once: growing the same level twice adds nothing the second time.
            var d = TestFighter("Farmer", 10, 5, 5, 5);
            var first = GrowthRules.ApplyLevelUp(d);
            var again = GrowthRules.ApplyLevelUp(d);   // level not advanced: must be ignored
            r.Add("exactly once per level," + (!first.IsZero && again.IsZero ? "PASS" : "FAIL"));

            // 2. Non-retroactive: spending points after a level does not change what that level gave.
            d = TestFighter("Farmer", 10, 5, 5, 5);
            var rng = new System.Random(1);
            ProgressionRules.AddXp(d, ProgressionRules.XpToNext(1), rng);
            float hpAfterLevel = d.growth.hp;
            d.might += 5;
            r.Add("spending points keeps past growth," + (Mathf.Approximately(d.growth.hp, hpAfterLevel) ? "PASS" : "FAIL"));

            // 3. History matters (Test E): same final attributes, different order, different growth.
            var early = TestFighter("Farmer", 5, 5, 5, 5);
            var late = TestFighter("Farmer", 5, 5, 5, 5);
            for (int i = 0; i < 10; i++)
            {
                if (i == 0) early.might += 10;   // spends everything on MIGHT at once
                if (i == 9) late.might += 10;    // spends it at the very end
                GrowthRules.ApplyLevelUp(early); early.level++;
                GrowthRules.ApplyLevelUp(late); late.level++;
            }
            r.Add("allocation order changes growth (early " + early.growth.hp.ToString("0") + " HP vs late " + late.growth.hp.ToString("0") + ")," +
                  (early.might == late.might && early.growth.hp > late.growth.hp ? "PASS" : "FAIL"));

            // 4. Several levels from one reward are grown one by one.
            d = TestFighter("Farmer", 10, 5, 5, 5);
            int xp = ProgressionRules.XpToNext(1) + ProgressionRules.XpToNext(2) + ProgressionRules.XpToNext(3);
            var up = ProgressionRules.AddXp(d, xp, new System.Random(1));
            r.Add("multi-level reward grows every level (" + up.levelsGained + " levels)," +
                  (up.levelsGained == 3 && d.growth.lastGrowthLevel == 4 && Mathf.Approximately(d.growth.hp, 3 * (20 + 2 * 10)) ? "PASS" : "FAIL"));

            // 5. Migration estimate runs once and is stable.
            d = TestFighter("Farmer", 12, 9, 6, 8);
            d.level = 20;
            d.growth = new HeroGrowth();   // as read from an old save
            GrowthRules.EnsureInitialised(d);
            float est = d.growth.hp;
            GrowthRules.EnsureInitialised(d);
            r.Add("migration estimate is idempotent (" + est.ToString("0") + " HP over 19 levels)," +
                  (d.growth.Origin == GrowthOrigin.Estimated && Mathf.Approximately(est, d.growth.hp) && d.growth.lastGrowthLevel == 20 ? "PASS" : "FAIL"));

            // 6. A copy (as resurrection makes it) keeps the exact growth.
            var copy = JsonUtility.FromJson<FighterData>(JsonUtility.ToJson(d));
            r.Add("JSON copy keeps growth (resurrection)," + (copy.growth != null && Mathf.Approximately(copy.growth.hp, d.growth.hp) && copy.growth.lastGrowthLevel == 20 ? "PASS" : "FAIL"));

            return r;
        }
    }
}
#endif

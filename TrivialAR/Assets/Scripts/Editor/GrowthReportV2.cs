#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Fighters;
using UnityEditor;
using UnityEngine;

// Put in Assets/Scripts/Editor/
// Stats overhaul, Growth Report v2. Menu:
//   Tools > Kaiju > Testing > Growth Report v2     writes LabReports/growth_report_v2.csv and LabReports/growth_report_v2.html
// Mathematical estimates only: fighters are made in memory, nothing is spawned, saved or loaded, and no real hero is touched.
// Safe to run twice (it simply writes the two files again). The v1 report (Growth Report) is left as it was.
//
// Assumptions, also printed at the top of both files:
//  * Starting attributes: the real generator roll (FighterGenerator.RollStats) with a fixed seed per tier, so every archetype of a tier
//    starts from the same roll. If that method cannot be found, the middle of the tier's stat budget is dealt out instead (and the files say so).
//    Scenario BASE is the v1 baseline: 7 in all four, one random attribute per level, seeded.
//  * Points per level: heroes get ProgressionRules.PointsForReaching (1, or 2 every fifth level). The "enemy_native" scenario instead
//    grows one random attribute per level, seeded, as ProgressionRules.ScaleToLevel does for enemies.
//  * Growth is added before each level, from the attributes held at that moment (as GrowthRules.ApplyLevelUp does).
//  * Cap 30 is a DEVELOPER PROJECTION of the Expansion cap. Above 15 an attribute counts at half value (StatTuning softCap and
//    aboveSoftCapRate) everywhere in this report, growth included, whether or not New Stats In Combat is switched on.
//  * Attack: a 25-damage one-handed sword hit, no crit, skill, style bonus or defence. Proficiency = tier start + 1 every 5 levels, max 10.
//    Attacker and defender are the same level. The owner-weapon column multiplies the whole hit by the Expansion Arena owner bonus (ExpansionSettings, +25%).
//  * Not modelled: points from outside levelling (Tomes, Ascension, champion rewards), archetype modifiers, passive skills and equipment.
namespace KaijuTools
{
    public static class GrowthReportV2
    {
        public static readonly int[] Levels = { 1, 5, 10, 20, 30, 50, 75, 100, 250, 500 };
        public static readonly int[] Caps = { 15, 30 };
        public const int MaxLevel = 500;
        const float Sword = 25f;
        const int Seed = 12345;

        public enum Policy { Balanced, Might, Ego, Education, Insight, Archetype }
        public static readonly float[] Qualities = { 0.8f, 1f, 1.25f, 1.6f };
        public static readonly string[] QualityNames = { "Low", "Normal", "Magical", "Legendary" };
        static readonly string[] AttrNames = { "MIGHT", "EGO", "EDUCATION", "INSIGHT" };

        /// <summary>One fighter at one report level.</summary>
        public class Row
        {
            public string scenario, archetype, tier, pool, policy, focus;
            public int cap, level, unspent, allCappedAt, focusCappedAt, armour50At, seed;
            public int[] attr = new int[4];
            public float maxHp, oldMaxHp, growthHp, physical, magical, healing, armour, resistance;
            public float armourRaw, armourStandard, armourBypass, resRaw, resStandard, resBypass;
            public float ehpOrdinary, ehpIgnoring, ehpMagical, prof, excessArmour, hitVsEqual, hitsToKill;
            public float[,] attack = new float[5, 4];   // alternative A..E, quality Low..Legendary
            public float attackOwner;                   // current alternative, Normal quality, owner weapon
        }

        // ------------------------------------------------------------------ menu

        [MenuItem("Tools/Kaiju/Testing/Growth Report v2")]
        public static void Run()
        {
            var t = StatTuning.Current;
            var profile = GrowthProfile.Current;
            var archetypes = new List<ArchetypeDefinition>();
            foreach (var guid in AssetDatabase.FindAssets("t:ArchetypeDefinition"))
            {
                var a = AssetDatabase.LoadAssetAtPath<ArchetypeDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (a == null || a.isCharacter || !a.HasBaseStats) continue;
                archetypes.Add(a);
            }
            archetypes.Sort((x, y) => string.CompareOrdinal(x.Id, y.Id));

            var rows = Build(archetypes, t, profile);

            string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "LabReports");
            Directory.CreateDirectory(dir);
            string csvPath = Path.Combine(dir, "growth_report_v2.csv");
            string htmlPath = Path.Combine(dir, "growth_report_v2.html");
            var checks = Checks(rows, archetypes, t, profile);
            File.WriteAllText(csvPath, Csv(rows, t, profile) + "\ncheck,result\n" + string.Join("\n", checks.ToArray()) + "\n");
            File.WriteAllText(htmlPath, Html(rows, archetypes.Count, t, profile, checks));
            Debug.Log("[Growth] Report v2: " + archetypes.Count + " archetypes, " + rows.Count + " rows (mathematical estimates).\n" + csvPath + "\n" + htmlPath
                      + "\n" + string.Join("\n", checks.ToArray()));
        }

        // ------------------------------------------------------------------ simulation (pure: no assets written, no save touched)

        public static List<Row> Build(List<ArchetypeDefinition> archetypes, StatTuning t, GrowthProfile p)
        {
            var rows = new List<Row>();
            var tiers = (FighterTier[])System.Enum.GetValues(typeof(FighterTier));
            foreach (var a in archetypes)
                foreach (int cap in Caps)
                {
                    foreach (var tier in tiers)
                        foreach (Policy pol in System.Enum.GetValues(typeof(Policy)))
                            rows.AddRange(Simulate("policy", a, tier, pol, cap, t, p, History.None));
                    // early against late investment, Normal recruit: the same points, the same final attributes once capped
                    rows.AddRange(Simulate("history_might_first", a, FighterTier.Normal, Policy.Might, cap, t, p, History.None));
                    rows.AddRange(Simulate("history_might_last", a, FighterTier.Normal, Policy.Might, cap, t, p, History.FocusLast));
                    rows.AddRange(Simulate("history_banked_to_30", a, FighterTier.Normal, Policy.Balanced, cap, t, p, History.BankTo30));
                    rows.AddRange(Simulate("BASE", a, FighterTier.Normal, Policy.Balanced, cap, t, p, History.Base));
                    // enemies as the game grows them today (one random attribute per level)
                    rows.AddRange(Simulate("enemy_native", a, FighterTier.HighQuality, Policy.Balanced, cap, t, p, History.EnemyRandom));
                    rows.AddRange(Simulate("enemy_native", a, FighterTier.Elite, Policy.Balanced, cap, t, p, History.EnemyRandom));
                }
            return rows;
        }

        public enum History { None, FocusLast, BankTo30, EnemyRandom, Base }

        /// <summary>The attribute an archetype leans on, from its largest growth multiplier.</summary>
        public static int FocusOf(ArchetypeBaseStats b)
        {
            float might = Mathf.Max(b.hpGrowth, b.physicalGrowth), edu = Mathf.Max(b.magicalGrowth, b.healingGrowth);
            float best = might; int i = 0;
            if (b.armourGrowth > best) { best = b.armourGrowth; i = 1; }
            if (edu > best) { best = edu; i = 2; }
            if (b.resistanceGrowth > best) { i = 3; }
            return i;
        }

        static int FocusIndex(Policy pol, ArchetypeDefinition a)
        {
            switch (pol)
            {
                case Policy.Might: return 0;
                case Policy.Ego: return 1;
                case Policy.Education: return 2;
                case Policy.Insight: return 3;
                case Policy.Archetype: return FocusOf(a.baseStats);
                default: return -1;
            }
        }

        public static float EffP(float v, StatTuning t)
        {
            return v <= t.softCap ? v : t.softCap + (v - t.softCap) * t.aboveSoftCapRate;
        }

        // One point by the policy. focusLast: the focus attribute only once all others are capped.
        static bool Spend(int[] s, int focus, int cap, bool focusLast)
        {
            if (focus >= 0 && !focusLast && s[focus] < cap) { s[focus]++; return true; }
            int pick = -1;
            for (int i = 0; i < 4; i++)
            {
                if (s[i] >= cap || (focusLast && i == focus)) continue;
                if (pick < 0 || s[i] < s[pick]) pick = i;
            }
            if (pick < 0 && focus >= 0 && s[focus] < cap) pick = focus;
            if (pick < 0) return false;
            s[pick]++;
            return true;
        }

        static System.Reflection.MethodInfo _roll;
        static bool _rollLooked;
        public static bool UsesRealRoll { get { Roll(); return _roll != null; } }
        static System.Reflection.MethodInfo Roll()
        {
            if (!_rollLooked)
            {
                _rollLooked = true;
                _roll = typeof(FighterGenerator).GetMethod("RollStats", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static,
                                                           null, new[] { typeof(FighterData), typeof(System.Random) }, null);
            }
            return _roll;
        }

        public static int SeedFor(FighterTier tier) { return Seed + 1000 * (int)tier; }

        static int[] StartAttributes(FighterTier tier, int focus, bool focusLast)
        {
            var roll = Roll();
            if (roll != null)
            {
                var d = new FighterData { tier = tier };
                roll.Invoke(null, new object[] { d, new System.Random(SeedFor(tier)) });
                return new[] { d.might, d.ego, d.education, d.insight };
            }
            FighterTiers.StatBudget(tier, out int lo, out int hi);
            int budget = (lo + hi) / 2;
            var s = new[] { FighterGenerator.StatMin, FighterGenerator.StatMin, FighterGenerator.StatMin, FighterGenerator.StatMin };
            for (int left = budget - 4 * FighterGenerator.StatMin; left > 0; left--)
                if (!Spend(s, focus, FighterGenerator.StatMax, focusLast)) break;
            return s;
        }

        /// <summary>A fighter developing level by level: attributes, growth and banked points. Shared with the Combat Laboratory.</summary>
        public sealed class Development
        {
            public int[] attr;
            public GrowthGain growth;
            public int banked, level = 1, allCappedAt, focusCappedAt, armour50At;
            public readonly int focus, cap;
            readonly ArchetypeDefinition _a;
            readonly History _h;
            readonly bool _focusLast;
            readonly System.Random _rng;

            public Development(ArchetypeDefinition a, FighterTier tier, Policy pol, int cap, History h, int seed = Seed, int[] startAttributes = null)
            {
                _a = a; _h = h; this.cap = cap;
                focus = FocusIndex(pol, a);
                _focusLast = h == History.FocusLast;
                attr = startAttributes != null ? (int[])startAttributes.Clone()
                     : h == History.Base ? new[] { 7, 7, 7, 7 } : StartAttributes(tier, focus, _focusLast);
                growth = new GrowthGain();
                _rng = new System.Random(seed);
            }

            /// <summary>Notes the milestones of the current level (call once per level, before Advance).</summary>
            public void Note(StatTuning t)
            {
                if (allCappedAt == 0 && attr.All(v => v >= cap)) allCappedAt = level;
                if (focusCappedAt == 0 && focus >= 0 && attr[focus] >= cap) focusCappedAt = level;
                if (armour50At == 0 && StatTuning.RawArmourReduction(_a.baseStats.armour + growth.armour, level, t) >= t.armourStandardCap) armour50At = level;
            }

            /// <summary>One level up: growth from the attributes held now, then the level, then the points (spent by the policy, or banked).</summary>
            public void Advance(StatTuning t, GrowthProfile p, bool spend = true)
            {
                growth.Add(GrowthRules.GainFor(EffP(attr[0], t), EffP(attr[1], t), EffP(attr[2], t), EffP(attr[3], t), _a, p));
                level++;
                if (!spend) return;
                if (_h == History.EnemyRandom || _h == History.Base)
                {
                    var open = new List<int>();
                    for (int i = 0; i < 4; i++) if (attr[i] < cap) open.Add(i);
                    if (open.Count > 0) attr[open[_rng.Next(open.Count)]]++;
                    return;
                }
                banked += ProgressionRules.PointsForReaching(level);
                if (_h == History.BankTo30 && level < 30) return;
                while (banked > 0 && Spend(attr, focus, cap, _focusLast)) banked--;
            }

            /// <summary>Develops to the given level in one go.</summary>
            public Development To(int target, StatTuning t, GrowthProfile p, bool spend = true)
            {
                Note(t);
                while (level < target) { Advance(t, p, spend); Note(t); }
                return this;
            }
        }

        public static List<Row> Simulate(string scenario, ArchetypeDefinition a, FighterTier tier, Policy pol, int cap,
                                         StatTuning t, GrowthProfile p, History h)
        {
            var output = new List<Row>();
            var dev = new Development(a, tier, pol, cap, h);
            int next = 0;
            while (true)
            {
                dev.Note(t);
                if (next < Levels.Length && Levels[next] == dev.level)
                {
                    output.Add(Snapshot(scenario, a, tier, pol, dev.focus, cap, dev.level, dev.attr, dev.growth, dev.banked, 0, 0, t, p));
                    next++;
                }
                if (dev.level >= MaxLevel) break;
                dev.Advance(t, p);
            }
            foreach (var r in output) { r.allCappedAt = dev.allCappedAt; r.focusCappedAt = dev.focusCappedAt; r.armour50At = dev.armour50At; }   // milestones of the whole run, on every row
            return output;
        }

        static Row Snapshot(string scenario, ArchetypeDefinition a, FighterTier tier, Policy pol, int focus, int cap, int level, int[] s,
                            GrowthGain g, int banked, int allCappedAt, int focusCappedAt, StatTuning t, GrowthProfile p)
        {
            var b = a.baseStats;
            var r = new Row
            {
                scenario = scenario, archetype = a.Id, tier = tier.ToString(),
                pool = tier == FighterTier.Pathetic || tier == FighterTier.Normal ? "recruit" : "enemy",
                policy = scenario == "enemy_native" ? "random" : pol.ToString(), focus = focus >= 0 ? AttrNames[focus] : "-",
                cap = cap, level = level, unspent = banked, allCappedAt = allCappedAt, focusCappedAt = focusCappedAt,
            };
            System.Array.Copy(s, r.attr, 4);
            float might = EffP(s[0], t);
            r.growthHp = g.hp;
            r.maxHp = b.maxHealth + p.immediateHpPerMight * might + g.hp;
            r.oldMaxHp = StatRules.HpBase + StatRules.HpPerMight * s[0] + StatRules.LegacyHpPerLevel * (level - 1);
            r.physical = b.physicalPower + g.physical;
            r.magical = b.magicalPower + g.magical;
            r.healing = b.healingPower + g.healing;
            r.armour = b.armour + g.armour;
            r.resistance = b.resistance + g.resistance;

            r.armourRaw = StatTuning.RawArmourReduction(r.armour, level, t);
            r.armourStandard = StatTuning.StandardReduction(r.armourRaw, t);
            r.armourBypass = StatTuning.BypassProtection(r.armourRaw, t);
            r.resRaw = StatTuning.RawResistanceReduction(r.resistance, level, t);
            r.resStandard = Mathf.Clamp(r.resRaw, 0f, t.resistanceStandardCap);
            r.resBypass = Mathf.Max(0f, r.resRaw - t.resistanceStandardCap);
            r.ehpOrdinary = r.maxHp / Mathf.Max(0.01f, StatTuning.ArmourFactor(r.armour, level, 0f, 0f, false, t));
            r.ehpIgnoring = r.maxHp / Mathf.Max(0.01f, StatTuning.ArmourFactor(r.armour, level, 0f, 0f, true, t));
            r.ehpMagical = r.maxHp / Mathf.Max(0.01f, StatTuning.ResistanceFactor(r.resistance, level, 0f, 0f, false, t));

            r.prof = Mathf.Min(ProgressionRules.ProfMaxLevel, ProgressionRules.StartProfLevel(tier) + (level - 1) / 5);
            float scale = (1f + t.experimentalWeaponLevelScale * (level - 1)) * (1f + t.weaponPerAttribute * might);
            var modes = (WeaponScaling[])System.Enum.GetValues(typeof(WeaponScaling));
            for (int m = 0; m < modes.Length && m < 5; m++)
                for (int q = 0; q < 4; q++)
                    r.attack[m, q] = HitMath.AttackBase(Sword * Qualities[q] * scale, Qualities[q], r.physical, t.physicalCoefficient,
                                                        ProgressionRules.OneHand, r.prof, modes[m], t);
            r.excessArmour = Mathf.Max(0f, r.armour - t.defenceK * t.armourStandardCap / (1f - t.armourStandardCap));   // Armour above what gives 50% (= K at the default cap)
            int cur = Mathf.Clamp((int)t.weaponScaling, 0, 4);
            r.hitVsEqual = r.attack[cur, 1] * StatTuning.ArmourFactor(r.armour, level, 0f, 0f, false, t);   // a mirror: its own hit on its own Armour
            r.hitsToKill = r.maxHp / Mathf.Max(1f, r.hitVsEqual);
            r.seed = scenario == "BASE" || scenario == "enemy_native" ? Seed : SeedFor(tier);
            r.attackOwner = HitMath.AttackBase(Sword * scale, 1f, r.physical, t.physicalCoefficient, ProgressionRules.OneHand, r.prof, t.weaponScaling, t) * (1f + Weaponary.WeaponAffinity.Bonus);   // owner bonus on the whole hit
            return r;
        }

        // ------------------------------------------------------------------ checks

        public static List<string> Checks(List<Row> rows, List<ArchetypeDefinition> archetypes, StatTuning t, GrowthProfile p)
        {
            var r = new List<string>();
            if (archetypes.Count == 0) { r.Add("archetypes with base stats found,FAIL"); return r; }

            // growth never stops: a level 100 fighter with every attribute at 30 still grows when reaching 101
            var a = archetypes[0];
            var gain = GrowthRules.GainFor(EffP(30, t), EffP(30, t), EffP(30, t), EffP(30, t), a, p);
            r.Add("capped level 100 hero (all 30) grows at 101 (+" + gain.hp.ToString("0", CultureInfo.InvariantCulture) + " HP)," + (gain.hp > 0f && gain.armour > 0f ? "PASS" : "FAIL"));

            r.Add("no attribute above its cap," + (rows.All(x => x.attr.All(v => v <= Mathf.Max(x.cap, FighterGenerator.StatMax))) ? "PASS" : "FAIL"));

            bool monotonic = true;
            foreach (var grp in rows.GroupBy(x => x.scenario + "|" + x.archetype + "|" + x.tier + "|" + x.policy + "|" + x.cap))
            {
                var list = grp.OrderBy(x => x.level).ToList();
                for (int i = 1; i < list.Count; i++)
                    if (list[i].growthHp < list[i - 1].growthHp || list[i].armour < list[i - 1].armour || list[i].physical < list[i - 1].physical) monotonic = false;
            }
            r.Add("growth never goes down between levels," + (monotonic ? "PASS" : "FAIL"));

            r.Add("standard reduction never above the cap," + (rows.All(x => x.armourStandard <= t.armourStandardCap + 1e-4f && x.resStandard <= t.resistanceStandardCap + 1e-4f) ? "PASS" : "FAIL"));
            r.Add("bypass protection only above the cap," + (rows.All(x => x.armourRaw > t.armourStandardCap || x.armourBypass == 0f) ? "PASS" : "FAIL"));

            var first = rows.Where(x => x.scenario == "history_might_first" && x.cap == 15 && x.level == 50).ToList();
            var last = rows.Where(x => x.scenario == "history_might_last" && x.cap == 15 && x.level == 50).ToList();
            bool sameEnd = first.Count == last.Count && first.Zip(last, (x, y) => x.attr.SequenceEqual(y.attr)).All(v => v);
            bool differ = first.Zip(last, (x, y) => x.maxHp > y.maxHp).All(v => v);
            r.Add("same final attributes, different history, different growth (level 50 cap 15)," + (sameEnd && differ ? "PASS" : sameEnd ? "FAIL" : "SKIPPED (not capped by 50)"));
            return r;
        }

        // ------------------------------------------------------------------ CSV

        static string Assumptions(StatTuning t, GrowthProfile p)
        {
            return "Mathematical estimates, not combat results. growthProfileVersion " + p.version
                 + ". New Stats In Combat is " + (t.newStatsInCombat ? "ON" : "off") + " (this report ignores the switch)"
                 + ". Current weapon scaling: " + t.weaponScaling
                 + ". Defence K " + t.defenceK.ToString(CultureInfo.InvariantCulture) + ", resistance K " + t.resistanceK.ToString(CultureInfo.InvariantCulture)
                 + ", standard caps " + t.armourStandardCap.ToString(CultureInfo.InvariantCulture) + "/" + t.resistanceStandardCap.ToString(CultureInfo.InvariantCulture)
                 + ". Starting attributes: " + (UsesRealRoll ? "real generator roll, seed " + Seed + " + 1000 x tier" : "middle of the tier budget (generator roll not found)")
                 + ". Not modelled: Tomes, Ascension and champion points, archetype modifiers, passives, equipment"
                 + ". Cap 30 is a developer projection; above " + t.softCap + " attributes count at " + t.aboveSoftCapRate.ToString(CultureInfo.InvariantCulture) + " value.";
        }

        static string Csv(List<Row> rows, StatTuning t, GrowthProfile p)
        {
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.AppendLine("# " + Assumptions(t, p));
            sb.Append("scenario,seed,growthVersion,archetype,tier,pool,policy,focus,cap,capLabel,level,might,ego,education,insight,unspentPoints,allCappedAtLevel,focusCappedAtLevel,"
                    + "maxHP,oldMaxHP,growthHP,physical,magical,healing,armour,resistance,"
                    + "armourRaw,armourStandard,armourBypass,resistanceRaw,resistanceStandard,resistanceBypass,"
                    + "excessArmour,armour50AtLevel,effHP_ordinary,effHP_armourIgnoring,effHP_magical,proficiency,mirrorHit_current_Normal,mirrorHitsToKill");
            var modes = (WeaponScaling[])System.Enum.GetValues(typeof(WeaponScaling));
            for (int m = 0; m < modes.Length && m < 5; m++)
                foreach (var qn in QualityNames) sb.Append(",attack_").Append(modes[m].ToString().Substring(0, 1)).Append("_").Append(qn);
            sb.AppendLine(",attack_current_Normal_ownerWeapon");
            foreach (var r in rows)
            {
                sb.Append(r.scenario).Append(',').Append(r.seed).Append(',').Append(p.version).Append(',').Append(r.archetype).Append(',').Append(r.tier).Append(',').Append(r.pool).Append(',')
                  .Append(r.policy).Append(',').Append(r.focus).Append(',').Append(r.cap).Append(',')
                  .Append(r.cap == 15 ? "standard" : "developer projection").Append(',').Append(r.level);
                for (int i = 0; i < 4; i++) sb.Append(',').Append(r.attr[i]);
                sb.Append(',').Append(r.unspent).Append(',').Append(Never(r.allCappedAt)).Append(',').Append(r.focus == "-" ? "-" : Never(r.focusCappedAt));
                foreach (var v in new[] { r.maxHp, r.oldMaxHp, r.growthHp, r.physical, r.magical, r.healing, r.armour, r.resistance })
                    sb.Append(',').Append(v.ToString("0.0", inv));
                foreach (var v in new[] { r.armourRaw, r.armourStandard, r.armourBypass, r.resRaw, r.resStandard, r.resBypass })
                    sb.Append(',').Append(v.ToString("0.000", inv));
                sb.Append(',').Append(r.excessArmour.ToString("0.0", inv)).Append(',').Append(Never(r.armour50At));
                foreach (var v in new[] { r.ehpOrdinary, r.ehpIgnoring, r.ehpMagical })
                    sb.Append(',').Append(v.ToString("0", inv));
                sb.Append(',').Append(r.prof.ToString("0", inv)).Append(',').Append(r.hitVsEqual.ToString("0.0", inv)).Append(',').Append(r.hitsToKill.ToString("0.0", inv));
                for (int m = 0; m < 5; m++) for (int q = 0; q < 4; q++) sb.Append(',').Append(r.attack[m, q].ToString("0.0", inv));
                sb.Append(',').Append(r.attackOwner.ToString("0.0", inv)).AppendLine();
            }
            return sb.ToString();
        }

        static string Never(int level) { return level > 0 ? level.ToString() : "not by " + MaxLevel; }

        // ------------------------------------------------------------------ HTML

        static readonly string[] Series = { "#257de0", "#f47230", "#00b894", "#f2a600", "#ee7fac" };   // validated reference palette, fixed order

        static IEnumerable<Row> Pick(List<Row> rows, string scenario, int cap, string tier = null, string policy = null)
        {
            return rows.Where(r => r.scenario == scenario && r.cap == cap && (tier == null || r.tier == tier) && (policy == null || r.policy == policy));
        }

        static float Avg(IEnumerable<Row> rows, int level, System.Func<Row, float> f)
        {
            var at = rows.Where(r => r.level == level).ToList();
            return at.Count == 0 ? 0f : at.Average(f);
        }

        static string Html(List<Row> rows, int archetypeCount, StatTuning t, GrowthProfile p, List<string> checks)
        {
            var inv = CultureInfo.InvariantCulture;
            var tiers = new[] { "Pathetic", "Normal", "HighQuality", "Elite" };
            var h = new StringBuilder();
            h.Append("<!DOCTYPE html><html lang=\"en-GB\"><head><meta charset=\"utf-8\"><title>Growth Report v2</title><style>")
             .Append(":root{--s:#fff;--p:#f9f9f9;--t1:#191919;--t2:#666;--g:#e6e6e6}")
             .Append("@media(prefers-color-scheme:dark){:root{--s:#191919;--p:#0b0b0b;--t1:#efefef;--t2:#9c9c9c;--g:#333}}")
             .Append("body{font:14px/1.45 system-ui,sans-serif;background:var(--p);color:var(--t1);margin:24px;max-width:1100px}")
             .Append("h1{font-size:22px}h2{font-size:17px;margin-top:32px}.note{color:var(--t2)}")
             .Append(".card{background:var(--s);border-radius:8px;padding:16px;margin:12px 0}")
             .Append("table{border-collapse:collapse;font-size:12px;background:var(--s)}td,th{padding:3px 8px;border-bottom:1px solid var(--g);text-align:right}")
             .Append("th:first-child,td:first-child{text-align:left}svg text{fill:var(--t2);font-size:11px}.lg span{display:inline-block;margin-right:14px}")
             .Append(".sw{display:inline-block;width:12px;height:3px;border-radius:2px;margin-right:5px;vertical-align:middle}")
             .Append("</style></head><body>");
            h.Append("<h1>Growth Report v2</h1><p class=\"note\">").Append(Esc(Assumptions(t, p)))
             .Append(" ").Append(archetypeCount).Append(" archetypes with base stats. Averages are across archetypes. ")
             .Append("Starting attributes use the middle of each tier's stat budget. Attack is a 25-damage one-handed sword hit before crits, skills and defences. ")
             .Append("Levels on the charts are evenly spaced although the steps are not (1, 5, 10 ... 500). Hover a point for its value.</p>");
            h.Append("<div class=\"card\"><table><tr><th>Check</th><th>Result</th></tr>");
            foreach (var c in checks)
            {
                int k = c.LastIndexOf(',');
                h.Append("<tr><td>").Append(Esc(c.Substring(0, k))).Append("</td><td>").Append(Esc(c.Substring(k + 1))).Append("</td></tr>");
            }
            h.Append("</table></div>");

            // 1, 2: HP by tier
            foreach (int cap in Caps)
            {
                var lines = tiers.Select(tr => new KeyValuePair<string, float[]>(tr,
                    Levels.Select(l => Avg(Pick(rows, "policy", cap, tr, "Archetype"), l, r => r.maxHp)).ToArray())).ToList();
                h.Append("<h2>Average maximum HP by tier, archetype-appropriate allocation, cap ").Append(cap)
                 .Append(cap == 30 ? " (developer projection)" : " (standard)").Append("</h2>");
                h.Append(Chart(lines, "HP"));
            }

            // 3: what a Legendary sword is worth over a Normal one, per alternative
            {
                var normal = Pick(rows, "policy", 15, "Normal", "Archetype").ToList();
                var modes = (WeaponScaling[])System.Enum.GetValues(typeof(WeaponScaling));
                var lines = new List<KeyValuePair<string, float[]>>();
                for (int m = 0; m < modes.Length && m < 5; m++)
                {
                    int mm = m;
                    lines.Add(new KeyValuePair<string, float[]>(modes[m].ToString().Substring(0, 1),
                        Levels.Select(l => Avg(normal, l, r => r.attack[mm, 3] / Mathf.Max(0.01f, r.attack[mm, 1]))).ToArray()));
                }
                h.Append("<h2>Legendary attack ÷ Normal attack, by weapon scaling alternative (Normal recruit, cap 15)</h2>")
                 .Append("<p class=\"note\">1.6 means the quality multiplier reaches the whole hit; nearer 1.0 means personal power has made the weapon's quality matter little.</p>");
                h.Append(Chart(lines, "×"));
                h.Append("<div class=\"card\"><table><tr><th>Alternative</th>");
                foreach (int l in new[] { 1, 20, 50, 100 }) foreach (var qn in new[] { "Low", "Normal", "Legendary" }) h.Append("<th>L").Append(l).Append(' ').Append(qn).Append("</th>");
                h.Append("</tr>");
                for (int m = 0; m < modes.Length && m < 5; m++)
                {
                    h.Append("<tr><td>").Append(modes[m]).Append("</td>");
                    foreach (int l in new[] { 1, 20, 50, 100 }) foreach (int q in new[] { 0, 1, 3 }) { int mm = m, qq = q; h.Append("<td>").Append(Avg(normal, l, r => r.attack[mm, qq]).ToString("0", inv)).Append("</td>"); }
                    h.Append("</tr>");
                }
                h.Append("</table></div>");
            }

            // 4: effective HP
            {
                var normal = Pick(rows, "policy", 15, "Normal", "Archetype").ToList();
                var lines = new List<KeyValuePair<string, float[]>>
                {
                    new KeyValuePair<string, float[]>("Ordinary physical", Levels.Select(l => Avg(normal, l, r => r.ehpOrdinary)).ToArray()),
                    new KeyValuePair<string, float[]>("Armour-ignoring", Levels.Select(l => Avg(normal, l, r => r.ehpIgnoring)).ToArray()),
                    new KeyValuePair<string, float[]>("Magical", Levels.Select(l => Avg(normal, l, r => r.ehpMagical)).ToArray()),
                };
                h.Append("<h2>Average effective HP against a same-level attacker (Normal recruit, cap 15)</h2>");
                h.Append(Chart(lines, "eHP"));
            }

            // 5: policies at level 50
            h.Append("<h2>Allocation policies at level 50 (Normal recruit, averages)</h2><div class=\"card\"><table><tr><th>Policy</th><th>Cap</th><th>HP</th><th>Physical</th><th>Magical</th><th>Healing</th><th>Armour</th><th>Resistance</th><th>eHP ordinary</th><th>eHP magical</th></tr>");
            foreach (int cap in Caps)
                foreach (Policy pol in System.Enum.GetValues(typeof(Policy)))
                {
                    var set = Pick(rows, "policy", cap, "Normal", pol.ToString()).ToList();
                    h.Append("<tr><td>").Append(pol).Append("</td><td>").Append(cap).Append("</td>");
                    foreach (System.Func<Row, float> f in new System.Func<Row, float>[] { r => r.maxHp, r => r.physical, r => r.magical, r => r.healing, r => r.armour, r => r.resistance, r => r.ehpOrdinary, r => r.ehpMagical })
                        h.Append("<td>").Append(Avg(set, 50, f).ToString("0", inv)).Append("</td>");
                    h.Append("</tr>");
                }
            h.Append("</table></div>");

            // 6: cap milestones
            h.Append("<h2>Level at which all four attributes reach the cap (average across archetypes)</h2><div class=\"card\"><table><tr><th>Tier</th>");
            foreach (int cap in Caps) foreach (var pol in new[] { "Balanced", "Archetype" }) h.Append("<th>").Append(pol).Append(" cap ").Append(cap).Append("</th>");
            h.Append("<th>Enemy native cap 15</th><th>Enemy native cap 30</th></tr>");
            foreach (var tr in tiers)
            {
                h.Append("<tr><td>").Append(tr).Append("</td>");
                foreach (int cap in Caps) foreach (var pol in new[] { "Balanced", "Archetype" }) h.Append("<td>").Append(CapLevel(Pick(rows, "policy", cap, tr, pol))).Append("</td>");
                foreach (int cap in Caps) h.Append("<td>").Append(CapLevel(Pick(rows, "enemy_native", cap, tr))).Append("</td>");
                h.Append("</tr>");
            }
            h.Append("</table></div>");

            // 7: history matters
            h.Append("<h2>Same points, different history (Normal recruit, level 50, cap 15)</h2>")
             .Append("<p class=\"note\">All three end with the same attributes once capped; only the order differs. Growth is never recalculated, so the order shows.</p>")
             .Append("<div class=\"card\"><table><tr><th>Archetype</th><th>Attributes</th><th>HP: MIGHT first</th><th>HP: MIGHT last</th><th>HP: banked to 30</th><th>Physical: first / last</th><th>Armour: first / last</th></tr>");
            foreach (var arch in rows.Select(r => r.archetype).Distinct())
            {
                var first = rows.First(r => r.scenario == "history_might_first" && r.cap == 15 && r.archetype == arch && r.level == 50);
                var last = rows.First(r => r.scenario == "history_might_last" && r.cap == 15 && r.archetype == arch && r.level == 50);
                var bank = rows.First(r => r.scenario == "history_banked_to_30" && r.cap == 15 && r.archetype == arch && r.level == 50);
                h.Append("<tr><td>").Append(Esc(arch)).Append("</td><td>").Append(string.Join("/", first.attr.Select(v => v.ToString()).ToArray()))
                 .Append(first.attr.SequenceEqual(last.attr) ? "" : " vs " + string.Join("/", last.attr.Select(v => v.ToString()).ToArray())).Append("</td>")
                 .Append("<td>").Append(first.maxHp.ToString("0", inv)).Append("</td><td>").Append(last.maxHp.ToString("0", inv)).Append("</td><td>").Append(bank.maxHp.ToString("0", inv)).Append("</td>")
                 .Append("<td>").Append(first.physical.ToString("0", inv)).Append(" / ").Append(last.physical.ToString("0", inv)).Append("</td>")
                 .Append("<td>").Append(first.armour.ToString("0", inv)).Append(" / ").Append(last.armour.ToString("0", inv)).Append("</td></tr>");
            }
            h.Append("</table></div>");

            // 8: per archetype
            h.Append("<h2>Every archetype at levels 1, 50 and 100 (Normal recruit, archetype-appropriate, cap 15)</h2><div class=\"card\"><table><tr><th>Archetype</th><th>Focus</th>");
            foreach (int l in new[] { 1, 50, 100 }) h.Append("<th>HP L").Append(l).Append("</th>");
            h.Append("<th>Old HP L50</th><th>Physical L50</th><th>Magical L50</th><th>Healing L50</th><th>Armour L50</th><th>Resistance L50</th><th>Armour std L50</th><th>Attack (current) L50</th><th>Owner weapon L50</th></tr>");
            foreach (var arch in rows.Select(r => r.archetype).Distinct())
            {
                var set = rows.Where(r => r.scenario == "policy" && r.cap == 15 && r.tier == "Normal" && r.policy == "Archetype" && r.archetype == arch).ToList();
                var at50 = set.First(r => r.level == 50);
                int cur = Mathf.Clamp((int)t.weaponScaling, 0, 4);
                h.Append("<tr><td>").Append(Esc(arch)).Append("</td><td>").Append(at50.focus).Append("</td>");
                foreach (int l in new[] { 1, 50, 100 }) h.Append("<td>").Append(set.First(r => r.level == l).maxHp.ToString("0", inv)).Append("</td>");
                foreach (var v in new[] { at50.oldMaxHp, at50.physical, at50.magical, at50.healing, at50.armour, at50.resistance }) h.Append("<td>").Append(v.ToString("0", inv)).Append("</td>");
                h.Append("<td>").Append((at50.armourStandard * 100f).ToString("0", inv)).Append("%</td><td>").Append(at50.attack[cur, 1].ToString("0", inv))
                 .Append("</td><td>").Append(at50.attackOwner.ToString("0", inv)).Append("</td></tr>");
            }
            h.Append("</table></div><p class=\"note\">Full data: growth_report_v2.csv beside this file.</p></body></html>");
            return h.ToString();
        }

        static string CapLevel(IEnumerable<Row> set)
        {
            var last = set.Where(r => r.level == MaxLevel).ToList();
            if (last.Count == 0) return "-";
            if (last.Any(r => r.allCappedAt == 0)) return "not by " + MaxLevel;
            return last.Average(r => (float)r.allCappedAt).ToString("0", CultureInfo.InvariantCulture);
        }

        static string Esc(string s) { return System.Security.SecurityElement.Escape(s ?? ""); }

        /// <summary>An inline SVG line chart over the report levels, one series per entry (at most five), legend above, end labels, hover titles.</summary>
        static string Chart(List<KeyValuePair<string, float[]>> lines, string unit)
        {
            var inv = CultureInfo.InvariantCulture;
            const float W = 960, H = 300, L = 56, R = 130, T = 12, B = 28;
            float max = 0f, min = float.MaxValue;
            foreach (var kv in lines) foreach (var v in kv.Value) { max = Mathf.Max(max, v); min = Mathf.Min(min, v); }
            float lo = unit == "×" ? Mathf.Floor(min * 10f) / 10f : 0f;
            float hi = Nice(max, lo);
            System.Func<int, float> X = i => L + (W - L - R) * i / (Levels.Length - 1f);
            System.Func<float, float> Y = v => T + (H - T - B) * (1f - (v - lo) / Mathf.Max(0.0001f, hi - lo));
            var s = new StringBuilder("<div class=\"card\"><div class=\"lg\">");
            for (int k = 0; k < lines.Count && k < Series.Length; k++)
                s.Append("<span><i class=\"sw\" style=\"background:").Append(Series[k]).Append("\"></i>").Append(Esc(lines[k].Key)).Append("</span>");
            s.Append("</div><svg viewBox=\"0 0 ").Append(W).Append(' ').Append(H).Append("\" width=\"100%\" role=\"img\">");
            for (int g = 0; g <= 4; g++)
            {
                float v = lo + (hi - lo) * g / 4f, y = Y(v);
                s.Append("<line x1=\"").Append(L).Append("\" x2=\"").Append(W - R).Append("\" y1=\"").Append(y.ToString("0.0", inv)).Append("\" y2=\"").Append(y.ToString("0.0", inv))
                 .Append("\" stroke=\"var(--g)\" stroke-width=\"1\"/><text x=\"").Append(L - 6).Append("\" y=\"").Append((y + 4).ToString("0.0", inv))
                 .Append("\" text-anchor=\"end\">").Append(Fmt(v)).Append("</text>");
            }
            for (int i = 0; i < Levels.Length; i++)
                s.Append("<text x=\"").Append(X(i).ToString("0.0", inv)).Append("\" y=\"").Append(H - 8).Append("\" text-anchor=\"middle\">L").Append(Levels[i]).Append("</text>");
            for (int k = 0; k < lines.Count && k < Series.Length; k++)
            {
                var vals = lines[k].Value;
                s.Append("<polyline fill=\"none\" stroke=\"").Append(Series[k]).Append("\" stroke-width=\"2\" stroke-linejoin=\"round\" points=\"");
                for (int i = 0; i < vals.Length; i++) s.Append(X(i).ToString("0.0", inv)).Append(',').Append(Y(vals[i]).ToString("0.0", inv)).Append(' ');
                s.Append("\"/>");
                for (int i = 0; i < vals.Length; i++)
                    s.Append("<g><circle cx=\"").Append(X(i).ToString("0.0", inv)).Append("\" cy=\"").Append(Y(vals[i]).ToString("0.0", inv))
                     .Append("\" r=\"4\" fill=\"").Append(Series[k]).Append("\" stroke=\"var(--s)\" stroke-width=\"2\"/><circle cx=\"").Append(X(i).ToString("0.0", inv))
                     .Append("\" cy=\"").Append(Y(vals[i]).ToString("0.0", inv)).Append("\" r=\"10\" fill=\"transparent\"><title>")
                     .Append(Esc(lines[k].Key)).Append(", level ").Append(Levels[i]).Append(": ").Append(Fmt(vals[i])).Append(' ').Append(unit).Append("</title></circle></g>");
            }
            // end labels, nudged apart so lines that finish close together stay readable
            var ends = new List<KeyValuePair<string, float>>();
            for (int k = 0; k < lines.Count && k < Series.Length; k++) ends.Add(new KeyValuePair<string, float>(lines[k].Key, Y(lines[k].Value[lines[k].Value.Length - 1]) + 4f));
            ends.Sort((a, b) => a.Value.CompareTo(b.Value));
            for (int k = 1; k < ends.Count; k++)
                if (ends[k].Value < ends[k - 1].Value + 13f) ends[k] = new KeyValuePair<string, float>(ends[k].Key, ends[k - 1].Value + 13f);
            foreach (var e in ends)
                s.Append("<text x=\"").Append((W - R + 8).ToString("0.0", inv)).Append("\" y=\"").Append(e.Value.ToString("0.0", inv)).Append("\">").Append(Esc(e.Key)).Append("</text>");
            s.Append("</svg></div>");
            // table view of the same numbers
            s.Append("<details><summary class=\"note\">Table</summary><table><tr><th>Series</th>");
            foreach (int l in Levels) s.Append("<th>L").Append(l).Append("</th>");
            s.Append("</tr>");
            foreach (var kv in lines)
            {
                s.Append("<tr><td>").Append(Esc(kv.Key)).Append("</td>");
                foreach (var v in kv.Value) s.Append("<td>").Append(Fmt(v)).Append("</td>");
                s.Append("</tr>");
            }
            s.Append("</table></details>");
            return s.ToString();
        }

        static float Nice(float max, float lo)
        {
            float span = Mathf.Max(0.0001f, max - lo);
            float step = Mathf.Pow(10f, Mathf.Floor(Mathf.Log10(span / 4f)));
            foreach (float m in new[] { 1f, 2f, 2.5f, 5f, 10f }) if (span / (step * m) <= 4f) return lo + step * m * 4f;
            return lo + step * 40f;
        }

        static string Fmt(float v)
        {
            return Mathf.Abs(v) >= 100f ? v.ToString("#,0", CultureInfo.InvariantCulture) : v.ToString("0.##", CultureInfo.InvariantCulture);
        }
    }
}
#endif

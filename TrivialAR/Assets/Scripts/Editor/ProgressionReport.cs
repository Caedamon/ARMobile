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
// Tools > Kaiju > Testing > Progression and Defence Report: a report only, nothing in the game changes. Safe to run twice (same seeds, same files).
//  1. Recruitment quality: many starting rolls per quality (the real FighterGenerator roll, one seed per roll), never one seed per quality:
//     average, spread and distribution of the starting attributes, and the level-1 statistics they give every archetype.
//  2. Progression: the same rolls developed level by level (historical growth: each level's gain uses the attributes held at that level),
//     averaged at the milestones, for Standard (cap 15) and Expansion (cap 30, projection) separately, and the difference between allocation
//     histories (points spent as they come, focus attribute last, banked until 30).
//  3. Defence saturation: at each milestone, the share of archetypes whose Armour or Magical Resistance has reached the ordinary reduction cap,
//     with the average ordinary reduction and the average bypass protection above the cap (the approved two-layer system, unchanged).
// LabReports/progression_report.html and .csv.
namespace KaijuTools
{
    public static class ProgressionReport
    {
        const int Rolls = 50;
        const int BaseSeed = 424242;
        static readonly int[] Milestones = { 1, 10, 20, 30, 50, 100, 200, 500 };
        static readonly int[] Caps = { 15, 30 };
        static readonly string[] Attr = { "MIGHT", "EGO", "EDUCATION", "INSIGHT" };

        sealed class Acc
        {
            public int n;
            public double sum, sumSq, min = double.MaxValue, max = double.MinValue;
            public void Add(double v) { n++; sum += v; sumSq += v * v; if (v < min) min = v; if (v > max) max = v; }
            public double Mean { get { return n > 0 ? sum / n : 0; } }
            public double Sd { get { return n > 1 ? System.Math.Sqrt(System.Math.Max(0, (sumSq - sum * sum / n) / (n - 1))) : 0; } }
        }

        [MenuItem("Tools/Kaiju/Testing/Progression and Defence Report")]
        public static void Run()
        {
            var archetypes = new List<ArchetypeDefinition>();
            foreach (var guid in AssetDatabase.FindAssets("t:ArchetypeDefinition"))
            {
                var a = AssetDatabase.LoadAssetAtPath<ArchetypeDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (a != null && !a.isCharacter && a.HasBaseStats) archetypes.Add(a);
            }
            archetypes.Sort((x, y) => string.CompareOrdinal(x.Id, y.Id));
            if (archetypes.Count == 0) { Debug.LogWarning("[Progression] No archetypes with base stats."); return; }
            Run(archetypes);
        }

        public static void Run(List<ArchetypeDefinition> archetypes)
        {
            var t = StatTuning.Current;
            var p = GrowthProfile.Current;
            var roll = typeof(FighterGenerator).GetMethod("RollStats", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static,
                                                          null, new[] { typeof(FighterData), typeof(System.Random) }, null);
            var tiers = (FighterTier[])System.Enum.GetValues(typeof(FighterTier));

            // ---- 1. starting rolls
            var starts = new Dictionary<FighterTier, List<int[]>>();
            foreach (var tier in tiers)
            {
                var l = new List<int[]>();
                for (int i = 0; i < Rolls; i++)
                {
                    var d = new FighterData { tier = tier };
                    if (roll != null) roll.Invoke(null, new object[] { d, new System.Random(BaseSeed + 1000 * (int)tier + i) });
                    else { int lo, hi; FighterTiers.StatBudget(tier, out lo, out hi); int each = (lo + hi) / 8; d.might = d.ego = d.education = d.insight = each; }
                    l.Add(new[] { d.might, d.ego, d.education, d.insight });
                }
                starts[tier] = l;
            }

            var csv = new StringBuilder("# Progression and Defence Report. " + Rolls + " starting rolls per quality (seed " + BaseSeed + " + 1000 x quality + roll), "
                                        + (roll != null ? "the real FighterGenerator roll" : "FALLBACK: middle of the budget (the roll was not found)") + ". growthProfileVersion " + p.version + "\n");
            var h = new StringBuilder();
            h.Append("<!DOCTYPE html><html lang=\"en-GB\"><head><meta charset=\"utf-8\"><title>Progression and Defence Report</title><style>")
             .Append(":root{--s:#fff;--p:#f9f9f9;--t1:#191919;--t2:#666;--g:#e6e6e6}@media(prefers-color-scheme:dark){:root{--s:#191919;--p:#0b0b0b;--t1:#efefef;--t2:#9c9c9c;--g:#333}}")
             .Append("body{font:14px/1.45 system-ui,sans-serif;background:var(--p);color:var(--t1);margin:24px}h1{font-size:22px}h2{font-size:17px}.note{color:var(--t2)}")
             .Append("table{border-collapse:collapse;font-size:12px;background:var(--s);margin-bottom:12px}td,th{padding:3px 8px;border-bottom:1px solid var(--g);text-align:right;white-space:nowrap}")
             .Append("th:first-child,td:first-child{text-align:left}</style></head><body><h1>Progression and Defence Report</h1>")
             .Append("<p class=\"note\">A report to find problems, not a rebalance: nothing in the game changes. ").Append(Rolls).Append(" starting rolls per quality (")
             .Append(roll != null ? "the real recruitment roll" : "<b>fallback: the roll method was not found, every roll is the middle of the budget</b>").Append("), ")
             .Append(archetypes.Count).Append(" archetypes, growth profile version ").Append(p.version).Append(". Growth is historical: every level's gain uses the attributes held at that level. ")
             .Append("Cap 15 is the Standard Arena; cap 30 is the Expansion Arena projection.</p>");

            // ---- 1a. attributes
            h.Append("<h2>1. Starting attributes by quality</h2><table><tr><th>Quality</th>");
            foreach (var a in Attr) h.Append("<th>").Append(a).Append(" mean (min to max)</th>");
            h.Append("<th>Total mean (sd)</th><th>Total min to max</th><th>Total distribution</th></tr>");
            csv.Append("section,quality,attribute,mean,sd,min,max\n");
            foreach (var tier in tiers)
            {
                var l = starts[tier];
                h.Append("<tr><td>").Append(tier).Append("</td>");
                for (int k = 0; k < 4; k++)
                {
                    var acc = new Acc(); foreach (var s in l) acc.Add(s[k]);
                    h.Append("<td>").Append(F1(acc.Mean)).Append(" (").Append(acc.min).Append(" to ").Append(acc.max).Append(")</td>");
                    csv.Append("start,").Append(tier).Append(',').Append(Attr[k]).Append(',').Append(F2(acc.Mean)).Append(',').Append(F2(acc.Sd)).Append(',').Append(acc.min).Append(',').Append(acc.max).Append('\n');
                }
                var tot = new Acc(); foreach (var s in l) tot.Add(s.Sum());
                var hist = l.GroupBy(s => s.Sum()).OrderBy(g => g.Key).Select(g => g.Key + ": " + g.Count()).ToArray();
                h.Append("<td>").Append(F1(tot.Mean)).Append(" (").Append(F1(tot.Sd)).Append(")</td><td>").Append(tot.min).Append(" to ").Append(tot.max)
                 .Append("</td><td style=\"text-align:left\">").Append(string.Join(", ", hist)).Append("</td></tr>");
                csv.Append("start,").Append(tier).Append(",TOTAL,").Append(F2(tot.Mean)).Append(',').Append(F2(tot.Sd)).Append(',').Append(tot.min).Append(',').Append(tot.max).Append('\n');
            }
            h.Append("</table>");

            // ---- 1b. level-1 statistics, all archetypes x all rolls
            h.Append("<h2>Level 1 statistics by quality (every archetype, every roll)</h2><table><tr><th>Quality</th><th>Max HP mean (min to max)</th><th>Physical</th><th>Magical</th><th>Armour</th><th>Resistance</th></tr>");
            csv.Append("section,quality,stat,mean,sd,min,max\n");
            foreach (var tier in tiers)
            {
                var accs = new[] { new Acc(), new Acc(), new Acc(), new Acc(), new Acc() };
                foreach (var a in archetypes)
                    foreach (var s in starts[tier])
                    {
                        var v = Stats(a, s, new GrowthGain(), t, p);
                        for (int k = 0; k < 5; k++) accs[k].Add(v[k]);
                    }
                h.Append("<tr><td>").Append(tier).Append("</td>");
                string[] names = { "maxHp", "physical", "magical", "armour", "resistance" };
                for (int k = 0; k < 5; k++)
                {
                    h.Append("<td>").Append(F0(accs[k].Mean)).Append(" (").Append(F0(accs[k].min)).Append(" to ").Append(F0(accs[k].max)).Append(")</td>");
                    csv.Append("level1,").Append(tier).Append(',').Append(names[k]).Append(',').Append(F2(accs[k].Mean)).Append(',').Append(F2(accs[k].Sd)).Append(',').Append(F1(accs[k].min)).Append(',').Append(F1(accs[k].max)).Append('\n');
                }
                h.Append("</tr>");
            }
            h.Append("</table><p class=\"note\">Base stats and the immediate HP per MIGHT; no growth yet.</p>");

            // ---- 2 and 3. development, per cap
            csv.Append("section,cap,quality,history,level,maxHpMean,physicalMean,magicalMean,armourMean,resistanceMean,armourAtCap%,resistanceAtCap%,armourReductionMean,armourBypassMean,resistanceReductionMean,resistanceBypassMean\n");
            foreach (int cap in Caps)
            {
                h.Append("<h2>2. Progression, cap ").Append(cap).Append(cap == 15 ? " (Standard Arena)" : " (Expansion Arena, projection)").Append("</h2>")
                 .Append("<p class=\"note\">Averages over every archetype and every roll. Recruit qualities spend points by the archetype's focus; enemy qualities spend them at random, as enemies do. ")
                 .Append("History rows: as they come, focus attribute last, banked until level 30.</p><table><tr><th>Quality</th><th>History</th>");
                foreach (int m in Milestones) h.Append("<th>L").Append(m).Append(" HP / Phys / Arm</th>");
                h.Append("</tr>");
                foreach (var tier in tiers)
                {
                    bool enemy = tier == FighterTier.HighQuality || tier == FighterTier.Elite;
                    var histories = enemy ? new[] { GrowthReportV2.History.EnemyRandom } : new[] { GrowthReportV2.History.None, GrowthReportV2.History.FocusLast, GrowthReportV2.History.BankTo30 };
                    foreach (var hist in histories)
                    {
                        EditorUtility.DisplayProgressBar("Progression and Defence Report", "Cap " + cap + ", " + tier + ", " + HistName(hist), 0.5f * (cap == 15 ? 0 : 1) + 0.5f * (int)tier / tiers.Length);
                        var byLevel = new Dictionary<int, Acc[]>();
                        foreach (int m in Milestones) byLevel[m] = new[] { new Acc(), new Acc(), new Acc(), new Acc(), new Acc() };
                        var defence = new Dictionary<int, Acc[]>();
                        foreach (int m in Milestones) defence[m] = new[] { new Acc(), new Acc(), new Acc(), new Acc(), new Acc(), new Acc() };
                        foreach (var a in archetypes)
                            for (int i = 0; i < starts[tier].Count; i++)
                            {
                                var dev = new GrowthReportV2.Development(a, tier, GrowthReportV2.Policy.Archetype, cap, hist, BaseSeed + i, starts[tier][i]);
                                foreach (int m in Milestones)
                                {
                                    dev.To(m, t, p, true);
                                    var v = Stats(a, dev.attr, dev.growth, t, p);
                                    for (int k = 0; k < 5; k++) byLevel[m][k].Add(v[k]);
                                    float ar = StatTuning.RawArmourReduction(v[3], m, t), rr = StatTuning.RawResistanceReduction(v[4], m, t);
                                    var dd = defence[m];
                                    dd[0].Add(ar >= t.armourStandardCap ? 1 : 0); dd[1].Add(rr >= t.resistanceStandardCap ? 1 : 0);
                                    dd[2].Add(StatTuning.StandardReduction(ar, t)); dd[3].Add(StatTuning.BypassProtection(ar, t));
                                    dd[4].Add(Mathf.Clamp(rr, 0f, t.resistanceStandardCap)); dd[5].Add(Mathf.Max(0f, rr - t.resistanceStandardCap));
                                }
                            }
                        h.Append("<tr><td>").Append(tier).Append("</td><td>").Append(HistName(hist)).Append("</td>");
                        foreach (int m in Milestones)
                        {
                            var b = byLevel[m];
                            h.Append("<td>").Append(F0(b[0].Mean)).Append(" / ").Append(F0(b[1].Mean)).Append(" / ").Append(F0(b[3].Mean)).Append("</td>");
                            var dd = defence[m];
                            csv.Append("progression,").Append(cap).Append(',').Append(tier).Append(',').Append(HistName(hist)).Append(',').Append(m);
                            for (int k = 0; k < 5; k++) csv.Append(',').Append(F1(b[k].Mean));
                            csv.Append(',').Append(F1(100 * dd[0].Mean)).Append(',').Append(F1(100 * dd[1].Mean));
                            for (int k = 2; k < 6; k++) csv.Append(',').Append(F2(dd[k].Mean));
                            csv.Append('\n');
                        }
                        h.Append("</tr>");
                        if (hist == histories[0])
                        {
                            // saturation table rows for this quality (points spent as they come / enemy random)
                            if (!_satRows.ContainsKey(cap)) _satRows[cap] = new List<string>();
                            var row = new StringBuilder("<tr><td>" + tier + "</td>");
                            foreach (int m in Milestones)
                            {
                                var dd = defence[m];
                                row.Append("<td>").Append(P0(dd[0].Mean)).Append(" / ").Append(P0(dd[1].Mean)).Append("</td><td>").Append(P0(dd[2].Mean)).Append(" + ").Append(P0(dd[3].Mean))
                                   .Append("</td><td>").Append(P0(dd[4].Mean)).Append(" + ").Append(P0(dd[5].Mean)).Append("</td>");
                            }
                            _satRows[cap].Add(row.Append("</tr>").ToString());
                        }
                    }
                }
                h.Append("</table>");

                h.Append("<h2>3. Defence saturation, cap ").Append(cap).Append("</h2><p class=\"note\">For each milestone: the share of archetype and roll combinations whose Armour / Magical Resistance has reached ")
                 .Append("the ordinary reduction cap (").Append(P0(t.armourStandardCap)).Append(" / ").Append(P0(t.resistanceStandardCap)).Append("), then the average ordinary reduction plus the average ")
                 .Append("bypass protection above the cap, for Armour and for Resistance.</p><table><tr><th>Quality</th>");
                foreach (int m in Milestones) h.Append("<th>L").Append(m).Append(" at cap: Arm / Res</th><th>Armour</th><th>Resistance</th>");
                h.Append("</tr>");
                foreach (var r in _satRows[cap]) h.Append(r);
                h.Append("</table>");
            }
            _satRows.Clear();
            EditorUtility.ClearProgressBar();
            h.Append("</body></html>");

            string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "LabReports");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "progression_report.csv"), csv.ToString());
            File.WriteAllText(Path.Combine(dir, "progression_report.html"), h.ToString());
            Debug.Log("[Progression] " + Path.Combine(dir, "progression_report.html"));
            EditorUtility.RevealInFinder(Path.Combine(dir, "progression_report.html"));
        }

        static readonly Dictionary<int, List<string>> _satRows = new Dictionary<int, List<string>>();

        /// <summary>Max HP, Physical, Magical, Armour, Resistance from base stats, immediate HP per MIGHT and accumulated growth.</summary>
        static float[] Stats(ArchetypeDefinition a, int[] attr, GrowthGain g, StatTuning t, GrowthProfile p)
        {
            var b = a.baseStats;
            return new[]
            {
                b.maxHealth + p.immediateHpPerMight * GrowthReportV2.EffP(attr[0], t) + g.hp,
                b.physicalPower + g.physical, b.magicalPower + g.magical, b.armour + g.armour, b.resistance + g.resistance,
            };
        }

        static string HistName(GrowthReportV2.History h)
        {
            switch (h)
            {
                case GrowthReportV2.History.None: return "as they come";
                case GrowthReportV2.History.FocusLast: return "focus last";
                case GrowthReportV2.History.BankTo30: return "banked to 30";
                case GrowthReportV2.History.EnemyRandom: return "enemy, random";
                default: return h.ToString();
            }
        }

        static string F0(double v) { return v.ToString("0", CultureInfo.InvariantCulture); }
        static string F1(double v) { return v.ToString("0.0", CultureInfo.InvariantCulture); }
        static string F2(double v) { return v.ToString("0.00", CultureInfo.InvariantCulture); }
        static string P0(double v) { return (v * 100.0).ToString("0", CultureInfo.InvariantCulture) + "%"; }
    }
}
#endif

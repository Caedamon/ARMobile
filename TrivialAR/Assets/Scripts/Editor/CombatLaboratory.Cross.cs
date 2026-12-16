#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Combat;
using Fighters;
using UnityEditor;
using UnityEngine;
using Weaponary;

// Put in Assets/Scripts/Editor/   (fourth part of CombatLaboratory.cs)
// Cross-archetype validation: every unique pairing of the archetypes listed, at levels 1, 30 and 100, Normal fighters with the same Normal weapon,
// formula E (set for the lab run only), each pairing fought from both positions (half the fights each way), deterministic recorded seeds.
// Mode A gives a cheap preliminary estimate; Mode B is the runtime validation. Skill mode is a reusable setting for the later skill validation.
namespace KaijuTools
{
    public sealed partial class CombatLaboratory
    {
        public enum CrossSkillMode { Off, Innate, AllRank1, AllMaxRank }

        [SerializeField] string _crossArchetypes = "Barbarian, Ninja, Skeleton_Warrior, Robot_One, Paladin_with_Helmet";
        [SerializeField] CrossSkillMode _crossSkills = CrossSkillMode.Off;
        [SerializeField] string _crossAdditions = "Knight, Robot_Two, CombatMech";   // approved 15 Dec 2026; casters: see the magic check below (Magic1)
        static readonly int[] CrossLevels = { 1, 30, 100 };
        const int CrossFightsPerPairing = 20;        // Mode B: 10 from each position
        const int CrossModeAFightsPerSide = 100;     // Mode A is cheap: 100 from each position

        string[] CrossAdditionNames { get { return (_crossAdditions ?? "").Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).Distinct().ToArray(); } }
        string[] CrossArchetypeNames { get { return (_crossArchetypes ?? "").Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).Distinct().ToArray(); } }

        void CrossGui()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Cross-archetype validation", EditorStyles.boldLabel);
            var names = CrossArchetypeNames;
            int pairs = names.Length * (names.Length - 1) / 2;
            EditorGUILayout.HelpBox("Every unique pairing of the archetypes below at levels " + string.Join(", ", CrossLevels.Select(l => l.ToString()).ToArray())
                                    + ": Normal fighters, the hero's weapon below at Normal quality on both sides, formula E (lab run only), starting attributes rolled from the same seed, "
                                    + "historical growth and archetype modifiers as set below. Mode B: " + CrossFightsPerPairing + " fights per pairing and level, half from each position ("
                                    + pairs * CrossLevels.Length + " configurations, " + pairs * CrossLevels.Length * CrossFightsPerPairing + " fights) at the time scale above (5x recommended). "
                                    + "Mode A: " + CrossModeAFightsPerSide + " per position, a few seconds. New stats and Start holding the weapon must be on.", MessageType.None);
            _crossArchetypes = EditorGUILayout.TextField(new GUIContent("Archetypes (comma-separated)", "Archetype ids, asset names or display names."), _crossArchetypes);
            _crossSkills = (CrossSkillMode)EditorGUILayout.EnumPopup(new GUIContent("Archetype skills", "Off: no skills (baseline). Innate: what a new fighter has. All rank 1 / All max rank: every archetype skill learned at that rank."), _crossSkills);
            using (new EditorGUILayout.HorizontalScope())
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button("Run cross-archetype (Mode A, estimate)", GUILayout.Height(24))) RunCross(false);
                if (GUILayout.Button("Run cross-archetype (Mode B, runtime)", GUILayout.Height(24))) RunCross(true);
            }

            var adds = CrossAdditionNames.Where(x => !names.Contains(x)).ToArray();
            int addPairs = adds.Length * names.Length + adds.Length * (adds.Length - 1) / 2;
            EditorGUILayout.HelpBox("Additions: the same test for new archetypes only, without repeating the baseline. Each addition fights every baseline archetype above and every other addition ("
                                    + addPairs + " pairings, " + addPairs * CrossLevels.Length * CrossFightsPerPairing + " Mode B fights). Same settings as the baseline. "
                                    + "Leave casters out until they have magical attacks.", MessageType.None);
            _crossAdditions = EditorGUILayout.TextField(new GUIContent("Additions (comma-separated)", "Archetypes to test against the baseline list above."), _crossAdditions);
            using (new EditorGUILayout.HorizontalScope())
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button("Run additions (Mode A, estimate)", GUILayout.Height(24))) RunCross(false, true);
                if (GUILayout.Button("Run additions (Mode B, runtime)", GUILayout.Height(24))) RunCross(true, true);
            }
            MagicGui();
            SpeedCheckGui();
        }

        // ------------------------------------------------------------------ Magic1: casters against melee fighters (Mode B only)
        [SerializeField] string _magicCasters = "Mage, Skeleton_Mage";
        [SerializeField] string _magicOpponents = "Knight, Barbarian";
        const int MagicFightsPerSide = 5;   // from each position: 10 per pairing and level

        string[] MagicCasterNames { get { return (_magicCasters ?? "").Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).Distinct().ToArray(); } }
        string[] MagicOpponentNames { get { return (_magicOpponents ?? "").Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).Distinct().ToArray(); } }

        void MagicGui()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Magic check (Standard Arena)", EditorStyles.boldLabel);
            int pairs = MagicCasterNames.Length * MagicOpponentNames.Length;
            EditorGUILayout.HelpBox("Each caster below (holding a Normal staff) against each opponent below (holding the hero's weapon at Normal) at levels "
                                    + string.Join(", ", CrossLevels.Select(l => l.ToString()).ToArray()) + ", " + MagicFightsPerSide + " fights from each position ("
                                    + pairs * CrossLevels.Length + " pairings x levels, " + pairs * CrossLevels.Length * MagicFightsPerSide * 2 + " Mode B fights). "
                                    + "Same rules as the cross-archetype suite: formula E for the lab run, same starting roll on both sides, the Archetype skills setting above. "
                                    + "Needs New stats, Start holding the weapon and Magic in the Standard Arena on. A targeted check that casters cast and Resistance is used: not a balance sweep.",
                                    MessageType.None);
            _magicCasters = EditorGUILayout.TextField(new GUIContent("Casters (comma-separated)", "Archetypes that hold a staff in this check."), _magicCasters);
            _magicOpponents = EditorGUILayout.TextField(new GUIContent("Opponents (comma-separated)", "Archetypes that hold the hero's weapon."), _magicOpponents);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                if (GUILayout.Button("Run magic check (Mode B, runtime)", GUILayout.Height(24))) RunMagic();
        }

        void RunMagic()
        {
            if (_overrideScaling || _k > 0f) { _summary = "Turn off the K and weapon-scaling overrides first: this check sets formula E itself, for the lab run only."; return; }
            if (!_bNewStats) { _summary = "Turn on \"New stats for this run\" first."; return; }
            if (!_bEquip) { _summary = "Turn on \"Start holding the weapon\" first: this check starts both fighters equipped."; return; }
            if (!_bStandardMagic) { _summary = "Turn on \"Magic in the Standard Arena\" first: without it the staff is swung like a club."; return; }
            string error;
            var list = BuildMagic(_crossSkills, MagicFightsPerSide, out error);
            if (list == null) { _summary = error; return; }
            StartModeB(list, "Magic_" + CrossSkillLabel(_crossSkills), MagicFightsPerSide);
        }

        /// <summary>A Normal-quality staff from the Armoury (2H_Staff first, then any Staff, then any Wand), or null.</summary>
        static WeaponDefinition MagicStaff()
        {
            var all = AssetDatabase.FindAssets("t:WeaponDefinition").Select(g => AssetDatabase.LoadAssetAtPath<WeaponDefinition>(AssetDatabase.GUIDToAssetPath(g)))
                                   .Where(w => w != null && !w.bossOnly && !w.RequiresLarge).OrderBy(w => w.name).ToList();
            return all.FirstOrDefault(w => w.name == "2H_Staff") ?? all.FirstOrDefault(w => w.category == WeaponCategory.Staff)
                   ?? all.FirstOrDefault(w => w.category == WeaponCategory.Wand);
        }

        /// <summary>The magic check's encounters in a fixed order (the order sets each one's seed), or null with the reason.</summary>
        List<Encounter> BuildMagic(CrossSkillMode skillMode, int perSide, out string error)
        {
            error = null;
            var staff = MagicStaff();
            if (staff == null) { error = "No staff or wand WeaponDefinition found. Nothing was run."; return null; }
            if (ExpansionSettings.Current.RangedProfileFor(staff.category) == null) { error = "ExpansionSettings > Ranged Profiles has no profile for " + staff.category + " (Tools > Kaiju > Expansion > Set Up Ranged Combat). Nothing was run."; return null; }
            var all = Archetypes();
            var missing = new List<string>();
            System.Func<string, ArchetypeDefinition> find = n => all.FirstOrDefault(x => string.Equals(x.name, n, System.StringComparison.OrdinalIgnoreCase) || string.Equals(x.Id, n, System.StringComparison.OrdinalIgnoreCase)
                                                                                         || string.Equals(x.displayName, n, System.StringComparison.OrdinalIgnoreCase));
            var casters = new List<ArchetypeDefinition>();
            var opponents = new List<ArchetypeDefinition>();
            foreach (var n in MagicCasterNames) { var a = find(n); if (a == null) missing.Add(n); else casters.Add(a); }
            foreach (var n in MagicOpponentNames) { var a = find(n); if (a == null) missing.Add(n); else opponents.Add(a); }
            if (missing.Count > 0) { error = "Archetype not found: " + string.Join(", ", missing.ToArray()) + ". Nothing was run."; return null; }
            if (casters.Count == 0 || opponents.Count == 0) { error = "List at least one caster and one opponent."; return null; }

            var list = new List<Encounter>();
            foreach (int level in CrossLevels)
                foreach (var c in casters)
                    foreach (var o in opponents)
                        foreach (bool casterFirst in new[] { true, false })   // both positions
                        {
                            var first = casterFirst ? c : o;
                            var second = casterFirst ? o : c;
                            var a = _hero.Copy(); a.archetype = first; a.level = level; a.tier = FighterTier.Normal; a.quality = WeaponQuality.Normal; a.sameSeedAsHero = false;
                            a.manualAttributes = false; a.manualStart = false; a.extraGrowthLevels = 0;
                            var b = a.Copy(); b.archetype = second; b.sameSeedAsHero = true;   // the same starting roll on both sides
                            if (casterFirst) a.weapon = staff; else b.weapon = staff;
                            ApplySkillMode(a, skillMode);
                            ApplySkillMode(b, skillMode);
                            list.Add(new Encounter { name = "Cross " + first.Id + " vs " + second.Id + " L" + level, a = a, b = b, fights = perSide,
                                                     overrideScaling = true, scaling = WeaponScaling.E_QualityOnAll });
                        }
            return list;
        }

        /// <summary>Magic1: one summary line on spells for a run with magic in the Standard Arena (empty otherwise).</summary>
        static string MagicLine(CombatLabRuntime.Results res)
        {
            if (res == null || !res.standardMagic || res.fights == null) return "";
            int ranged = 0, magical = 0, melee = 0;
            float prevented = 0f;
            foreach (var f in res.fights)
                foreach (var s in new[] { f.hero, f.enemy })
                {
                    if (s == null) continue;
                    ranged += s.rangedHits; magical += s.magicalHits; melee += s.meleeHits; prevented += s.preventedResistance;
                }
            return "\nMagic in the Standard Arena: on. Projectile hits " + ranged + " (magical " + magical + "), melee hits " + melee
                   + ", damage prevented by Magical Resistance " + prevented.ToString("0", CultureInfo.InvariantCulture) + ".";
        }

        static void ApplySkillMode(Side s, CrossSkillMode mode)
        {
            s.skills = new List<string>();
            if (mode == CrossSkillMode.Innate || s.archetype == null || s.archetype.skills == null) return;   // innate: as a new fighter has it
            foreach (var e in s.archetype.skills)
            {
                if (e.skill == null) continue;
                int v = mode == CrossSkillMode.Off ? -1 : mode == CrossSkillMode.AllRank1 ? 1 : Mathf.Max(1, TalentRules.MaxRankOf(e.skill));
                s.SetSkill(e.skill.Id, v);
            }
        }

        static string CrossSkillLabel(CrossSkillMode m)
        {
            return m == CrossSkillMode.Off ? "SkillsOff" : m == CrossSkillMode.Innate ? "SkillsInnate" : m == CrossSkillMode.AllRank1 ? "SkillsRank1" : "SkillsMax";
        }

        void RunCross(bool modeB, bool additionsOnly = false)
        {
            if (_overrideScaling || _k > 0f) { _summary = "Turn off the K and weapon-scaling overrides first: this suite sets formula E itself, for the lab run only."; return; }
            if (modeB && !_bNewStats) { _summary = "Turn on \"New stats for this run\" first."; return; }
            if (modeB && !_bEquip) { _summary = "Turn on \"Start holding the weapon\" first: this suite starts both fighters equipped."; return; }
            int perSide = modeB ? CrossFightsPerPairing / 2 : CrossModeAFightsPerSide;
            string error;
            var list = BuildCross(_crossSkills, additionsOnly, perSide, out error);
            if (list == null) { _summary = error; return; }
            string preset = (additionsOnly ? "CrossAdditions_" : "Cross_") + CrossSkillLabel(_crossSkills);
            if (modeB) { StartModeB(list, preset, perSide); return; }

            string stamp = System.DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            string summary;
            string file = Run(list, preset, _seed, stamp, _writeFights, out summary);
            if (file != null && file.EndsWith(".html") && File.Exists(file))
            {
                string html = File.ReadAllText(file);
                int at = html.IndexOf("<pre class=\"note\">", System.StringComparison.Ordinal);
                string add = CrossHtmlA(list);
                File.WriteAllText(file, at >= 0 ? html.Insert(at, add) : html.Replace("</body>", add + "</body>"));
            }
            _summary = summary;
        }

        /// <summary>The cross-archetype encounters in their fixed order (the order sets each one's seed), or null with the reason.</summary>
        List<Encounter> BuildCross(CrossSkillMode skillMode, bool additionsOnly, int perSide, out string error)
        {
            error = null;
            var all = Archetypes();
            var arch = new List<ArchetypeDefinition>();
            var missing = new List<string>();
            var addSet = new HashSet<ArchetypeDefinition>();
            var wanted = CrossArchetypeNames.ToList();
            if (additionsOnly)
            {
                var adds = CrossAdditionNames.Where(x => !wanted.Contains(x)).ToList();
                if (adds.Count == 0) { error = "List at least one addition that is not already in the baseline list."; return null; }
                wanted.AddRange(adds);
            }
            foreach (var n in wanted)
            {
                var a = all.FirstOrDefault(x => string.Equals(x.name, n, System.StringComparison.OrdinalIgnoreCase) || string.Equals(x.Id, n, System.StringComparison.OrdinalIgnoreCase)
                                                || string.Equals(x.displayName, n, System.StringComparison.OrdinalIgnoreCase));
                if (a == null) missing.Add(n); else { arch.Add(a); if (additionsOnly && !CrossArchetypeNames.Contains(n)) addSet.Add(a); }
            }
            if (missing.Count > 0) { error = "Archetype not found: " + string.Join(", ", missing.ToArray()) + ". Nothing was run."; return null; }
            if (arch.Count < 2) { error = "List at least two archetypes."; return null; }

            var list = new List<Encounter>();
            foreach (int level in CrossLevels)
                for (int i = 0; i < arch.Count; i++)
                    for (int j = i + 1; j < arch.Count; j++)
                        if (!additionsOnly || addSet.Contains(arch[i]) || addSet.Contains(arch[j]))
                        foreach (var pair in new[] { new[] { arch[i], arch[j] }, new[] { arch[j], arch[i] } })   // both positions
                        {
                            var a = _hero.Copy(); a.archetype = pair[0]; a.level = level; a.tier = FighterTier.Normal; a.quality = WeaponQuality.Normal; a.sameSeedAsHero = false;
                            a.manualAttributes = false; a.manualStart = false; a.extraGrowthLevels = 0;
                            ApplySkillMode(a, skillMode);
                            var b = a.Copy(); b.archetype = pair[1]; b.sameSeedAsHero = true;   // the same seed: the same starting roll on both sides
                            ApplySkillMode(b, skillMode);
                            list.Add(new Encounter { name = "Cross " + pair[0].Id + " vs " + pair[1].Id + " L" + level, a = a, b = b, fights = perSide,
                                                     overrideScaling = true, scaling = WeaponScaling.E_QualityOnAll });
                        }
            return list;
        }

        // ------------------------------------------------------------------ reporting

        static readonly Regex CrossName = new Regex("^Cross (.+) vs (.+) L([0-9]+)$");

        sealed class CrossAgg
        {
            public int fights, wins, landed, dodges, blocks, attempts, interrupted, crits, melee, poise, long20, skillUses;
            public double calc, prevByMe, incomingAfterShield, activeSum, regen, otherHeal, shieldAbs, prevSkillForMe, meleeFinal, offenceSum, takenCalc;
            public int takenLanded;
            public Dictionary<string, int> skillCounts = new Dictionary<string, int>();
            public int activeN;
            public List<int> winHits = new List<int>();
            public List<float> winHp = new List<float>(), active = new List<float>();
        }

        static void AddSide(CrossAgg g, AnalysisB.SideAgg me, AnalysisB.SideAgg opp, AnalysisB a)
        {
            g.fights += me.fights; g.wins += me.wins; g.landed += me.landed; g.calc += me.calc; g.dodges += me.dodges; g.blocks += me.blocks;
            g.attempts += me.attempts; g.interrupted += me.interrupted; g.crits += me.crits; g.melee += me.melee; g.poise += me.poise;
            g.prevByMe += opp.prevDefence; g.incomingAfterShield += opp.afterShield;
            g.winHits.AddRange(me.winHits); g.winHp.AddRange(me.winHp);
            g.skillUses += me.skillUses; g.regen += me.regen; g.otherHeal += me.otherHeal; g.shieldAbs += me.shieldAbs; g.prevSkillForMe += me.prevSkillForMe;
            g.meleeFinal += me.meleeFinal; g.offenceSum += me.offenceSum; g.takenCalc += opp.calc; g.takenLanded += opp.landed;
            foreach (var kv in me.skillCounts) { int c; g.skillCounts.TryGetValue(kv.Key, out c); g.skillCounts[kv.Key] = c + kv.Value; }
            g.active.AddRange(a.active); g.long20 += a.longFights.Count;
        }

        static string Pc(int num, int den) { return den > 0 ? P0(num / (double)den) : "-"; }
        static string MedPct(List<float> v) { if (v.Count == 0) return "-"; var s = v.OrderBy(x => x).ToList(); return P0(Pct(s, 0.5f)); }
        static string MedianOf(List<float> v) { if (v.Count == 0) return "-"; var s = v.OrderBy(x => x).ToList(); return F1(Pct(s, 0.5f)); }

        /// <summary>Mode B cross-archetype report: win matrices per level, pairings, per-archetype summary, stats, possible dominant and disadvantaged archetypes.</summary>
        static string CrossBaselineFile;

        /// <summary>The skill-off baseline for a skills run: the newest labB_&lt;Cross|CrossAdditions&gt;_SkillsOff_*_raw.json in the folder, reprocessed (never rerun).</summary>
        static List<AnalysisB> LoadCrossBaseline(string dir, string preset)
        {
            CrossBaselineFile = null;
            if (string.IsNullOrEmpty(preset) || preset.EndsWith("_SkillsOff")) return null;
            int us = preset.IndexOf('_');
            if (us <= 0 || !Directory.Exists(dir)) return null;
            string prefix = "labB_" + preset.Substring(0, us) + "_SkillsOff_";
            var raw = Directory.GetFiles(dir, prefix + "*_raw.json").OrderBy(f => f).LastOrDefault();
            if (raw == null) return null;
            try
            {
                var res = JsonUtility.FromJson<CombatLabRuntime.Results>(File.ReadAllText(raw));
                if (res == null || res.fights == null || res.fights.Count == 0) return null;
                CrossBaselineFile = Path.GetFileName(raw);
                return AnalyseB(res, res.matchNames ?? new List<string>(), res.heroCalculatedHp, res.enemyCalculatedHp);
            }
            catch (System.Exception ex) { Debug.LogWarning("[Lab] Could not read the skill-off baseline " + raw + ": " + ex.Message); return null; }
        }

        static Dictionary<string, CrossAgg> CrossCells(List<AnalysisB> list)
        {
            var cell = new Dictionary<string, CrossAgg>();
            if (list == null) return cell;
            System.Func<string, CrossAgg> get = k => { CrossAgg g; if (!cell.TryGetValue(k, out g)) cell[k] = g = new CrossAgg(); return g; };
            foreach (var a in list)
            {
                var m = CrossName.Match(a.name);
                if (!m.Success) continue;
                string x = m.Groups[1].Value, y = m.Groups[2].Value, L = m.Groups[3].Value;
                AddSide(get(x + "|*|" + L), a.heroAgg, a.enemyAgg, a); AddSide(get(y + "|*|" + L), a.enemyAgg, a.heroAgg, a);
                AddSide(get(x + "|" + y + "|" + L), a.heroAgg, a.enemyAgg, a); AddSide(get(y + "|" + x + "|" + L), a.enemyAgg, a.heroAgg, a);
            }
            return cell;
        }

        static string Signed(double v, string unit, int dp) { return (v >= 0 ? "+" : "") + v.ToString(dp == 0 ? "0" : dp == 1 ? "0.0" : "0.00", CultureInfo.InvariantCulture) + unit; }

        static string CrossHtml(List<AnalysisB> list, List<Encounter> encounters, List<AnalysisB> baseline, string baselineFile)
        {
            var rows = new List<KeyValuePair<string[], AnalysisB>>();   // hero, enemy, level
            foreach (var a in list)
            {
                var m = CrossName.Match(a.name);
                if (m.Success) rows.Add(new KeyValuePair<string[], AnalysisB>(new[] { m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value }, a));
            }
            if (rows.Count == 0) return "";
            var archs = rows.SelectMany(r => new[] { r.Key[0], r.Key[1] }).Distinct().ToList();
            var levels = rows.Select(r => int.Parse(r.Key[2], CultureInfo.InvariantCulture)).Distinct().OrderBy(x => x).ToList();

            // (me, opponent, level) -> aggregate over both positions
            var cell = new Dictionary<string, CrossAgg>();
            System.Func<string, CrossAgg> get = k => { CrossAgg g; if (!cell.TryGetValue(k, out g)) cell[k] = g = new CrossAgg(); return g; };
            foreach (var r in rows)
            {
                AddSide(get(r.Key[0] + "|" + r.Key[1] + "|" + r.Key[2]), r.Value.heroAgg, r.Value.enemyAgg, r.Value);
                AddSide(get(r.Key[1] + "|" + r.Key[0] + "|" + r.Key[2]), r.Value.enemyAgg, r.Value.heroAgg, r.Value);
                AddSide(get(r.Key[0] + "|*|" + r.Key[2]), r.Value.heroAgg, r.Value.enemyAgg, r.Value);
                AddSide(get(r.Key[1] + "|*|" + r.Key[2]), r.Value.enemyAgg, r.Value.heroAgg, r.Value);
                AddSide(get(r.Key[0] + "|*|*"), r.Value.heroAgg, r.Value.enemyAgg, r.Value);
                AddSide(get(r.Key[1] + "|*|*"), r.Value.enemyAgg, r.Value.heroAgg, r.Value);
            }

            var h = new StringBuilder("<h2 style=\"font-size:17px\">Cross-archetype validation</h2><p class=\"note\">Each pairing is fought from both positions and pooled. "
                + "Win rates are the row archetype's wins against the column archetype. Archetypes are meant to differ: 50% is not the target, the matrix shows strengths and weaknesses. "
                + "With 20 fights per pairing and level a win rate is only accurate to about ±11 points; an archetype's level row (80 fights) to about ±6, its overall figure to about ±3.</p>");

            foreach (int level in levels)
            {
                string L = level.ToString(CultureInfo.InvariantCulture);
                h.Append("<h3 style=\"font-size:15px\">Win-rate matrix, level ").Append(L).Append("</h3><table><tr><th>Archetype \\ opponent</th>");
                foreach (var c in archs) h.Append("<th>").Append(Esc(c)).Append("</th>");
                h.Append("<th>All opponents</th></tr>");
                foreach (var r in archs)
                {
                    h.Append("<tr><td>").Append(Esc(r)).Append("</td>");
                    foreach (var c in archs)
                    {
                        CrossAgg g;
                        h.Append("<td>").Append(r == c ? "" : cell.TryGetValue(r + "|" + c + "|" + L, out g) ? Pc(g.wins, g.fights) + " (" + g.fights + ")" : "-").Append("</td>");
                    }
                    CrossAgg t;
                    h.Append("<td>").Append(cell.TryGetValue(r + "|*|" + L, out t) ? Pc(t.wins, t.fights) : "-").Append("</td></tr>");
                }
                h.Append("</table>");
            }

            h.Append("<h3 style=\"font-size:15px\">Pairings (both positions pooled)</h3><table><tr><th>Level</th><th>Pairing</th><th>Wins</th><th>Active s median / mean</th>")
             .Append("<th>Winner HP median</th><th>Calculated hit</th><th>Hits to kill (won)</th><th>Dodges per fight</th><th>Blocks per fight</th><th>Crit share</th>")
             .Append("<th>Interrupted per attack</th><th>Poise resisted per fight</th><th>Armour/resistance took</th><th>20 s+</th></tr>");
            foreach (int level in levels)
            {
                string L = level.ToString(CultureInfo.InvariantCulture);
                for (int i = 0; i < archs.Count; i++)
                    for (int j = i + 1; j < archs.Count; j++)
                    {
                        CrossAgg x, y;
                        if (!cell.TryGetValue(archs[i] + "|" + archs[j] + "|" + L, out x) || !cell.TryGetValue(archs[j] + "|" + archs[i] + "|" + L, out y)) continue;
                        var act = rows.Where(r => r.Key[2] == L && ((r.Key[0] == archs[i] && r.Key[1] == archs[j]) || (r.Key[0] == archs[j] && r.Key[1] == archs[i]))).SelectMany(r => r.Value.active).ToList();
                        int n = x.fights;
                        System.Func<CrossAgg, string> hit = g => g.landed > 0 ? F0(g.calc / g.landed) : "-";
                        System.Func<CrossAgg, string> htk = g => g.winHits.Count > 0 ? F1(g.winHits.Average()) : "-";
                        System.Func<CrossAgg, string> share = g => g.incomingAfterShield > 0 ? P0(g.prevByMe / g.incomingAfterShield) : "-";
                        h.Append("<tr><td>L").Append(L).Append("</td><td>").Append(Esc(archs[i] + " / " + archs[j])).Append("</td><td>").Append(x.wins).Append(" / ").Append(y.wins)
                         .Append("</td><td>").Append(MedianOf(act)).Append(" / ").Append(act.Count > 0 ? F1(act.Average()) : "-")
                         .Append("</td><td>").Append(MedPct(x.winHp.Concat(y.winHp).ToList()))
                         .Append("</td><td>").Append(hit(x)).Append(" / ").Append(hit(y))
                         .Append("</td><td>").Append(htk(x)).Append(" / ").Append(htk(y))
                         .Append("</td><td>").Append(n > 0 ? F2(x.dodges / (double)n) + " / " + F2(y.dodges / (double)n) : "-")
                         .Append("</td><td>").Append(n > 0 ? F2(x.blocks / (double)n) + " / " + F2(y.blocks / (double)n) : "-")
                         .Append("</td><td>").Append(Pc(x.crits, x.melee)).Append(" / ").Append(Pc(y.crits, y.melee))
                         .Append("</td><td>").Append(x.attempts > 0 ? F2(x.interrupted / (double)x.attempts) : "-").Append(" / ").Append(y.attempts > 0 ? F2(y.interrupted / (double)y.attempts) : "-")
                         .Append("</td><td>").Append(n > 0 ? F1(x.poise / (double)n) + " / " + F1(y.poise / (double)n) : "-")
                         .Append("</td><td>").Append(share(x)).Append(" / ").Append(share(y))
                         .Append("</td><td>").Append(rows.Where(r => r.Key[2] == L && ((r.Key[0] == archs[i] && r.Key[1] == archs[j]) || (r.Key[0] == archs[j] && r.Key[1] == archs[i]))).Sum(r => r.Value.longFights.Count))
                         .Append("</td></tr>");
                    }
            }
            h.Append("</table><p class=\"note\">Each \"a / b\" cell gives the first archetype named, then the second. Calculated hit = HP removed + overkill per landed hit. "
                   + "Armour/resistance took = the share of that archetype's incoming melee damage (after shields) its armour or resistance removed. Dodges, blocks and poise resists are made by that archetype; "
                   + "crit share and interruptions are of its own attacks.</p>");

            // combined summary
            h.Append("<h3 style=\"font-size:15px\">Each archetype against all opponents</h3><table><tr><th>Archetype</th><th>Overall win</th>");
            foreach (int level in levels) h.Append("<th>L").Append(level).Append(" win</th>");
            h.Append("<th>Active s median</th><th>Winner HP median</th><th>Calculated hit</th><th>Hits to kill (won)</th><th>Dodges per fight</th><th>Blocks per fight</th>")
             .Append("<th>Crit share</th><th>Interrupted per attack</th><th>Poise resisted per fight</th><th>Armour/resistance took</th><th>20 s+ fights involved</th><th>Note</th></tr>");
            var flags = new List<string>();
            foreach (var r in archs)
            {
                CrossAgg g;
                if (!cell.TryGetValue(r + "|*|*", out g)) continue;
                double overall = g.fights > 0 ? g.wins / (double)g.fights : 0.5;
                var notes = new List<string>();
                if (g.fights >= 60 && overall >= 0.60) notes.Add("possible dominant overall");
                if (g.fights >= 60 && overall <= 0.40) notes.Add("possibly disadvantaged overall");
                h.Append("<tr><td>").Append(Esc(r)).Append("</td><td>").Append(Pc(g.wins, g.fights)).Append(" (").Append(g.fights).Append(")</td>");
                foreach (int level in levels)
                {
                    CrossAgg l;
                    bool has = cell.TryGetValue(r + "|*|" + level.ToString(CultureInfo.InvariantCulture), out l);
                    h.Append("<td>").Append(has ? Pc(l.wins, l.fights) : "-").Append("</td>");
                    if (has && l.fights >= 40)
                    {
                        double w = l.wins / (double)l.fights;
                        if (w >= 0.65) notes.Add("strong at L" + level);
                        if (w <= 0.35) notes.Add("weak at L" + level);
                    }
                }
                int n = g.fights;
                h.Append("<td>").Append(MedianOf(g.active)).Append("</td><td>").Append(MedPct(g.winHp)).Append("</td><td>")
                 .Append(g.landed > 0 ? F0(g.calc / g.landed) : "-").Append("</td><td>").Append(g.winHits.Count > 0 ? F1(g.winHits.Average()) : "-")
                 .Append("</td><td>").Append(n > 0 ? F2(g.dodges / (double)n) : "-").Append("</td><td>").Append(n > 0 ? F2(g.blocks / (double)n) : "-")
                 .Append("</td><td>").Append(Pc(g.crits, g.melee)).Append("</td><td>").Append(g.attempts > 0 ? F2(g.interrupted / (double)g.attempts) : "-")
                 .Append("</td><td>").Append(n > 0 ? F1(g.poise / (double)n) : "-").Append("</td><td>").Append(g.incomingAfterShield > 0 ? P0(g.prevByMe / g.incomingAfterShield) : "-")
                 .Append("</td><td>").Append(g.long20).Append("</td><td>").Append(Esc(string.Join(", ", notes.ToArray()))).Append("</td></tr>");
                if (notes.Count > 0) flags.Add(r + ": " + string.Join(", ", notes.ToArray()));
            }
            h.Append("</table>");
            h.Append("<p class=\"note\">Possible dominant or disadvantaged archetypes (flags only, nothing is changed; 60%/40% overall, 65%/35% at a level): ")
             .Append(flags.Count > 0 ? Esc(string.Join("; ", flags.ToArray())) : "none").Append(".</p>");

            h.Append(SkillsAndDefenceHtml(archs, levels, cell, CrossCells(baseline), baselineFile, encounters));

            // fighter statistics per archetype and level (the Laboratory's calculation of exactly the fighters that fought)
            if (!encounters.Any(x => x.fa != null && CrossName.IsMatch(x.name))) return h.ToString();
            h.Append("<h3 style=\"font-size:15px\">Fighter statistics</h3><table><tr><th>Archetype</th><th>Level</th><th>Start attributes</th><th>Final attributes</th><th>Max HP</th><th>Physical</th><th>Armour</th><th>Resistance</th></tr>");
            var seen = new HashSet<string>();
            foreach (var e in encounters.Where(x => x.fa != null && x.fb != null && CrossName.IsMatch(x.name)).OrderBy(x => x.fa.level))
                foreach (var f in new[] { e.fa, e.fb })
                {
                    if (!seen.Add(f.archetype + "|" + f.level)) continue;
                    h.Append("<tr><td>").Append(Esc(f.archetype)).Append("</td><td>").Append(f.level).Append("</td><td>").Append(string.Join("/", f.start.Select(v => v.ToString()).ToArray()))
                     .Append("</td><td>").Append(string.Join("/", f.attr.Select(v => v.ToString()).ToArray())).Append("</td><td>").Append(F0(f.maxHp)).Append("</td><td>").Append(F0(f.physical))
                     .Append("</td><td>").Append(F0(f.armour)).Append("</td><td>").Append(F0(f.resistance)).Append("</td></tr>");
                }
            h.Append("</table><p class=\"note\">Attributes are MIGHT/EGO/EDUCATION/INSIGHT. Starting attributes come from the same seed on both sides, so every archetype starts from the same roll.</p>");
            return h.ToString();
        }

        /// <summary>Skills against the skill-off baseline, skill activations, defensive investment and mechanics that cannot be judged yet.</summary>
        static string SkillsAndDefenceHtml(List<string> archs, List<int> levels, Dictionary<string, CrossAgg> cell, Dictionary<string, CrossAgg> bcell, string baselineFile, List<Encounter> encounters)
        {
            var h = new StringBuilder();
            bool anySkills = cell.Values.Any(g => g.skillUses > 0 || g.regen > 0 || g.shieldAbs > 0 || System.Math.Abs(g.prevSkillForMe) > 0);
            h.Append("<h3 style=\"font-size:15px\">Skills and sustain").Append(bcell.Count > 0 ? " against the skill-off baseline" : "").Append("</h3>");
            if (bcell.Count > 0) h.Append("<p class=\"note\">Baseline: ").Append(Esc(baselineFile)).Append(" (reprocessed, not rerun). Changes are this run minus the baseline, same archetypes, levels and seeds. ")
                                 .Append("Win-rate changes under about 10 points per level (80 fights) are within chance.</p>");
            else h.Append("<p class=\"note\">No skill-off baseline found in this folder (or this is the baseline): no changes shown.</p>");
            h.Append("<table><tr><th>Archetype</th><th>Level</th><th>Win</th><th>Win change</th><th>Active s median</th><th>Active change</th><th>Hits to kill (won)</th><th>Offence x on own hits</th>")
             .Append("<th>Skill activations per fight</th><th>Regeneration per fight</th><th>Other healing per fight</th><th>Shield absorbed per fight</th><th>Damage its skills kept off it per fight</th>")
             .Append("<th>Non-melee damage dealt per fight (approx.)</th><th>Own attacks interrupted</th></tr>");
            foreach (var r in archs)
                foreach (int level in levels)
                {
                    string k = r + "|*|" + level.ToString(CultureInfo.InvariantCulture);
                    CrossAgg g, b;
                    if (!cell.TryGetValue(k, out g) || g.fights == 0) continue;
                    bool hasB = bcell.TryGetValue(k, out b) && b.fights > 0;
                    double n = g.fights, w = g.wins / n;
                    float med = g.active.Count > 0 ? Pct(g.active.OrderBy(x => x).ToList(), 0.5f) : float.NaN;
                    float bmed = hasB && b.active.Count > 0 ? Pct(b.active.OrderBy(x => x).ToList(), 0.5f) : float.NaN;
                    double off = g.melee > 0 ? g.offenceSum / g.melee : double.NaN, boff = hasB && b.melee > 0 ? b.offenceSum / b.melee : double.NaN;
                    h.Append("<tr><td>").Append(Esc(r)).Append("</td><td>L").Append(level).Append("</td><td>").Append(P0(w)).Append("</td><td>").Append(hasB ? Signed((w - b.wins / (double)b.fights) * 100, " pts", 0) : "-")
                     .Append("</td><td>").Append(float.IsNaN(med) ? "-" : F1(med)).Append("</td><td>").Append(!float.IsNaN(med) && !float.IsNaN(bmed) ? Signed(med - bmed, " s", 1) : "-")
                     .Append("</td><td>").Append(g.winHits.Count > 0 ? F1(g.winHits.Average()) : "-").Append(hasB && b.winHits.Count > 0 ? " (was " + F1(b.winHits.Average()) + ")" : "")
                     .Append("</td><td>").Append(double.IsNaN(off) ? "-" : F2(off)).Append(!double.IsNaN(boff) ? " (was " + F2(boff) + ")" : "")
                     .Append("</td><td>").Append(F1(g.skillUses / n)).Append("</td><td>").Append(F0(g.regen / n)).Append("</td><td>").Append(F0(g.otherHeal / n))
                     .Append("</td><td>").Append(F0(g.shieldAbs / n)).Append("</td><td>").Append(F0(g.prevSkillForMe / n))
                     .Append("</td><td>").Append(F0(System.Math.Max(0, g.calc - g.meleeFinal) / n))
                     .Append("</td><td>").Append(g.attempts > 0 ? F2(g.interrupted / (double)g.attempts) : "-").Append(hasB && b.attempts > 0 ? " (was " + F2(b.interrupted / (double)b.attempts) + ")" : "")
                     .Append("</td></tr>");
                }
            h.Append("</table><p class=\"note\">Offence x includes the damage bonuses of active and passive skills on the archetype's own melee hits, so its change from the baseline is the skills' offensive effect. ")
             .Append("Damage kept off = what the archetype's own damage-taken skills removed from incoming hits (negative = it took more). Non-melee damage = all HP it removed (with overkill) minus its melee hits: skill damage, projectiles and damage over time, approximate.</p>");

            // which skills fired, and which never did
            var skillsOf = new Dictionary<string, List<SkillDefinition>>();
            foreach (var e in encounters ?? new List<Encounter>())
                foreach (var s in new[] { e.a, e.b })
                    if (s != null && s.archetype != null && !skillsOf.ContainsKey(s.archetype.Id) && s.archetype.skills != null)
                        skillsOf[s.archetype.Id] = s.archetype.skills.Where(x => x.skill != null).Select(x => x.skill).ToList();
            h.Append("<h3 style=\"font-size:15px\">Skill activations per fight</h3><table><tr><th>Archetype</th>");
            foreach (int level in levels) h.Append("<th>L").Append(level).Append("</th>");
            h.Append("<th>Never seen</th></tr>");
            foreach (var r in archs)
            {
                h.Append("<tr><td>").Append(Esc(r)).Append("</td>");
                var seen = new HashSet<string>();
                foreach (int level in levels)
                {
                    CrossAgg g;
                    if (!cell.TryGetValue(r + "|*|" + level.ToString(CultureInfo.InvariantCulture), out g) || g.fights == 0) { h.Append("<td>-</td>"); continue; }
                    foreach (var kv in g.skillCounts) seen.Add(kv.Key);
                    h.Append("<td>").Append(Esc(g.skillCounts.Count == 0 ? "none" : string.Join(", ", g.skillCounts.OrderByDescending(kv => kv.Value).Select(kv => kv.Key + " " + F1(kv.Value / (double)g.fights)).ToArray()))).Append("</td>");
                }
                List<SkillDefinition> defs;
                string never = !skillsOf.TryGetValue(r, out defs) ? "(skill list not available in a reprocessed report)"
                             : string.Join(", ", defs.Where(d => !seen.Contains(d.displayName)).Select(d => d.displayName + (d.trigger == SkillTrigger.Passive ? " (passive: no events expected)" : "")).ToArray());
                h.Append("<td>").Append(Esc(never.Length == 0 ? "-" : never)).Append("</td></tr>");
            }
            h.Append("</table><p class=\"note\">Activations are counted when a skill announces itself. Passive skills that only change numbers (offence, damage taken, poise) never announce: ")
             .Append("their effect shows in the Offence x, Damage kept off and interruption columns above. A triggered skill that never fired was either not learned at this skill setting or its trigger did not occur.</p>");

            // defensive investment
            h.Append("<h3 style=\"font-size:15px\">Defensive investment</h3><table><tr><th>Archetype</th><th>Level</th><th>Armour / resistance</th><th>Armour/resistance took</th>")
             .Append("<th>Damage taken per landed hit</th><th>Dodges per fight</th><th>Blocks per fight</th><th>Poise resisted per fight</th><th>Winner HP median</th></tr>");
            var stats = new Dictionary<string, LabFighter>();
            foreach (var e in encounters ?? new List<Encounter>())
                foreach (var f in new[] { e.fa, e.fb })
                    if (f != null && !stats.ContainsKey(f.archetype + "|" + f.level)) stats[f.archetype + "|" + f.level] = f;
            foreach (var r in archs)
                foreach (int level in levels)
                {
                    CrossAgg g;
                    if (!cell.TryGetValue(r + "|*|" + level.ToString(CultureInfo.InvariantCulture), out g) || g.fights == 0) continue;
                    LabFighter lf;
                    stats.TryGetValue(r + "|" + level, out lf);
                    double n = g.fights;
                    h.Append("<tr><td>").Append(Esc(r)).Append("</td><td>L").Append(level).Append("</td><td>").Append(lf != null ? F0(lf.armour) + " / " + F0(lf.resistance) : "-")
                     .Append("</td><td>").Append(g.incomingAfterShield > 0 ? P0(g.prevByMe / g.incomingAfterShield) : "-")
                     .Append("</td><td>").Append(g.takenLanded > 0 ? F0(g.takenCalc / g.takenLanded) : "-")
                     .Append("</td><td>").Append(F2(g.dodges / n)).Append("</td><td>").Append(F2(g.blocks / n)).Append("</td><td>").Append(F1(g.poise / n))
                     .Append("</td><td>").Append(MedPct(g.winHp)).Append("</td></tr>");
                }
            h.Append("</table>");

            // what this test cannot judge yet
            var gaps = new List<string>();
            gaps.Add("Resistance: every Standard Arena attack is physical, so resistance and magical power are never tested; archetypes that invest in them (Paladin's resistance 116 at L30, casters) cannot show that value yet.");
            if (cell.Values.All(g => g.blocks == 0)) gaps.Add("Blocking: no fighter blocked in this run (the test weapon has no shield), so block investment is untested.");
            if (cell.Values.All(g => g.otherHeal <= 0)) gaps.Add("Healing: no healing other than regeneration happened, so the Healing stat and healer roles cannot be judged in duels.");
            gaps.Add("Ranged combat and magic: these fights are melee with the same one-handed weapon; ranged and magical archetype identities need their own tests once those mechanics are complete.");
            gaps.Add("Group support (healing or shielding allies) does not exist in a duel.");
            h.Append("<h3 style=\"font-size:15px\">What this test cannot judge yet</h3><ul>");
            foreach (var g in gaps) h.Append("<li>").Append(Esc(g)).Append("</li>");
            return h.Append("</ul>").ToString();
        }

        /// <summary>Mode A (estimate) version: win-rate matrices and each archetype's overall win rate and model seconds.</summary>
        static string CrossHtmlA(List<Encounter> list)
        {
            var rows = list.Where(e => e.fights > 0).Select(e => new { m = CrossName.Match(e.name), e }).Where(x => x.m.Success).ToList();
            if (rows.Count == 0) return "";
            var archs = rows.SelectMany(r => new[] { r.m.Groups[1].Value, r.m.Groups[2].Value }).Distinct().ToList();
            var levels = rows.Select(r => r.m.Groups[3].Value).Distinct().OrderBy(x => int.Parse(x, CultureInfo.InvariantCulture)).ToList();
            var w = new Dictionary<string, int[]>();   // key -> wins, fights
            System.Action<string, int, int> add = (k, win, n) => { int[] v; if (!w.TryGetValue(k, out v)) w[k] = v = new int[2]; v[0] += win; v[1] += n; };
            foreach (var r in rows)
            {
                string a = r.m.Groups[1].Value, b = r.m.Groups[2].Value, L = r.m.Groups[3].Value;
                foreach (var k in new[] { a + "|" + b + "|" + L, a + "|*|" + L, a + "|*|*" }) add(k, r.e.winsA, r.e.fights);
                foreach (var k in new[] { b + "|" + a + "|" + L, b + "|*|" + L, b + "|*|*" }) add(k, r.e.winsB, r.e.fights);
            }
            var h = new StringBuilder("<h2 style=\"font-size:17px\">Cross-archetype estimate (Mode A)</h2><p class=\"note\">Mathematical estimate only (no walking, AI, skills or projectiles). "
                                    + "Both positions pooled. Mode B is the reference.</p>");
            foreach (var L in levels)
            {
                h.Append("<h3 style=\"font-size:15px\">Win-rate matrix, level ").Append(L).Append("</h3><table><tr><th>Archetype \\ opponent</th>");
                foreach (var c in archs) h.Append("<th>").Append(Esc(c)).Append("</th>");
                h.Append("<th>All opponents</th></tr>");
                foreach (var r in archs)
                {
                    h.Append("<tr><td>").Append(Esc(r)).Append("</td>");
                    foreach (var c in archs) { int[] v; h.Append("<td>").Append(r == c ? "" : w.TryGetValue(r + "|" + c + "|" + L, out v) ? Pc(v[0], v[1]) : "-").Append("</td>"); }
                    int[] t; h.Append("<td>").Append(w.TryGetValue(r + "|*|" + L, out t) ? Pc(t[0], t[1]) : "-").Append("</td></tr>");
                }
                h.Append("</table>");
            }
            h.Append("<h3 style=\"font-size:15px\">Each archetype against all opponents (estimate)</h3><table><tr><th>Archetype</th><th>Overall win</th></tr>");
            foreach (var r in archs) { int[] t; h.Append("<tr><td>").Append(Esc(r)).Append("</td><td>").Append(w.TryGetValue(r + "|*|*", out t) ? Pc(t[0], t[1]) + " (" + t[1] + ")" : "-").Append("</td></tr>"); }
            return h.Append("</table>").ToString();
        }
    }
}
#endif

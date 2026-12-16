#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Combat;
using Fighters;
using UnityEditor;
using UnityEngine;

// Put in Assets/Scripts/Editor/   (fifth part of CombatLaboratory.cs)
// Targeted speed check for the skill validation (Carl, 16 Dec 2026): instead of repeating the whole max-rank batch at 2x, replay 100 of its
// fights at 2x with the same configurations and seeds, chosen to cover the timing-sensitive skill mechanics, and compare them with the 5x results.
// Nothing here changes a skill, a stat or a formula: it only picks fights, runs them through the usual Mode B runner and compares the numbers.
namespace KaijuTools
{
    public sealed partial class CombatLaboratory
    {
        const string SpeedCheckPrefix = "SpeedCheck2x";
        const string SpeedCheckSourceKey = "KaijuTools.CombatLab.SpeedCheckSource";
        const string SpeedCheckSourcePrefix = "labB_Cross_SkillsMax_";
        const int SpeedCheckConfigs = 20;         // 20 configurations x 5 fights = 100 fights
        const int SpeedCheckFightsEach = 5;       // the first 5 fights of each: fight n uses seed + 7919 n, so they are the same fights the 5x run started with
        const float SpeedCheckScale = 2f;
        const float SpeedCheckSourceScale = 5f;

        static readonly string[] ScMechanics =
        {
            "Regeneration and healing over time", "Timed buffs and debuffs", "Skill cooldowns", "Health threshold triggers",
            "Attack speed modifiers", "Stagger and interruption", "Temporary shields and damage reduction",
        };

        /// <summary>Which of the timing-sensitive mechanics a skill uses (indexes into ScMechanics), from its asset values.</summary>
        static List<int> ScMechanicsOf(SkillDefinition d)
        {
            var m = new List<int>();
            if (d == null) return m;
            if (d.regenPerSecond > 0f || d.healPercentMax > 0f || d.healingPowerShare > 0f || d.lifeSteal > 0f || d.healingTaken != 0f || d.damageOverTime > 0f
                || d.selfDamagePerSecond > 0f) m.Add(0);
            if (d.duration > 0f || d.fatalGraceSeconds > 0f || d.immunitySeconds > 0f) m.Add(1);
            if (d.cooldown > 0f || d.trigger == SkillTrigger.Periodic || d.maxUsesPerBattle > 0) m.Add(2);
            if (d.trigger == SkillTrigger.HealthBelow || d.trigger == SkillTrigger.AllyHealthBelow || d.trigger == SkillTrigger.FatalDamage
                || d.condition == SkillCondition.SelfHealthBelow || d.condition == SkillCondition.TargetHealthBelow || d.perMissingHealthStep > 0f) m.Add(3);
            if (d.attackSpeed != 0f || d.summonAttackSpeed != 0f) m.Add(4);
            if (d.staggerSeconds > 0f || d.poise != 0f || d.staggerReduction != 0f || d.unflinching || d.topRankUnflinching) m.Add(5);
            if (d.shieldPercentMax > 0f || d.damageTaken < 0f || d.firstHitTakenReduction > 0f || d.critDamageTaken < 0f || d.damageTakenSharp < 0f
                || d.damageTakenBlunt < 0f || d.reflect > 0f) m.Add(6);
            return m;
        }

        /// <summary>Every archetype skill by the name the runtime records (display name).</summary>
        static Dictionary<string, SkillDefinition> ScSkillDefs()
        {
            var map = new Dictionary<string, SkillDefinition>();
            foreach (var a in Archetypes())
                if (a.skills != null)
                    foreach (var e in a.skills)
                        if (e.skill != null && !map.ContainsKey(e.skill.displayName)) map[e.skill.displayName] = e.skill;
            return map;
        }

        /// <summary>What a configuration is (both sides), so a replay can check that it rebuilt the same thing. Seeds are recorded separately.</summary>
        static string ReplayKey(Encounter e)
        {
            System.Func<Side, string> one = s => s == null ? "-" : string.Join(",", new[]
            {
                s.archetype != null ? s.archetype.Id : "-", "L" + s.level, s.tier.ToString(), s.policy.ToString(), s.history.ToString(), "cap" + s.cap,
                s.manualAttributes ? "manual" + s.might + "/" + s.ego + "/" + s.education + "/" + s.insight : "rolled", "luck" + s.luck,
                s.weapon != null ? s.weapon.name : "unarmed", s.quality.ToString(), "prof" + s.proficiency, s.attack.ToString(), s.expansionArena ? "arena" : "",
                "extra" + s.extraGrowthLevels, s.manualStart ? "start" : "", s.sameSeedAsHero ? "sameSeed" : "",
                "skills[" + string.Join(";", (s.skills ?? new List<string>()).OrderBy(x => x).ToArray()) + "]",
            });
            return one(e.a) + " | " + one(e.b) + " | " + (e.overrideScaling ? e.scaling.ToString() : "asset");
        }

        [SerializeField] string _scPreview = "";

        void SpeedCheckGui()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Skill speed check (2x against 5x)", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Replays " + SpeedCheckConfigs * SpeedCheckFightsEach + " fights of the newest all-max-rank cross run (" + SpeedCheckSourcePrefix + "*) at "
                                    + SpeedCheckScale.ToString("0", CultureInfo.InvariantCulture) + "x: " + SpeedCheckConfigs + " configurations, the first " + SpeedCheckFightsEach
                                    + " fights of each, with the same sides and seeds. Configurations are chosen to cover regeneration and healing, timed buffs and debuffs, "
                                    + "cooldowns, health thresholds, attack speed, stagger and interruption, and shields and damage reduction. The report compares them with the same fights at 5x. "
                                    + "Keep the archetype list, the hero's weapon and the seed as they were for the 5x run.", MessageType.None);
            using (new EditorGUILayout.HorizontalScope())
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button("Preview speed check selection", GUILayout.Height(24))) RunSpeedCheck(false);
                if (GUILayout.Button("Run speed check (Mode B, 2x)", GUILayout.Height(24))) RunSpeedCheck(true);
            }
            if (!string.IsNullOrEmpty(_scPreview)) EditorGUILayout.HelpBox(_scPreview, MessageType.None);
        }

        sealed class ScCandidate
        {
            public int match;            // index in the 5x run
            public Encounter enc;
            public int level;
            public string pairing;       // the two archetypes, either order
            public double[] acts = new double[7];   // activations per fight by mechanic in the 5x run (both fighters)
            public bool[] has = new bool[7];        // the configuration has a learned skill with that mechanic
            public double total;
            public float gameSeconds;    // mean fight length from spawn in the 5x run (for the runtime estimate)
        }

        void RunSpeedCheck(bool start)
        {
            if (_overrideScaling || _k > 0f) { _summary = "Turn off the K and weapon-scaling overrides first: the replay sets formula E itself, as the cross run did."; return; }
            if (start && !_bNewStats) { _summary = "Turn on \"New stats for this run\" first."; return; }
            if (start && !_bEquip) { _summary = "Turn on \"Start holding the weapon\" first."; return; }
            string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "LabReports");
            string raw = Directory.Exists(dir) ? Directory.GetFiles(dir, SpeedCheckSourcePrefix + "*_raw.json").OrderBy(f => f).LastOrDefault() : null;
            if (raw == null) { _summary = _scPreview = "No " + SpeedCheckSourcePrefix + "*_raw.json in LabReports yet: run the all-max-rank cross batch at 5x first."; return; }
            CombatLabRuntime.Results src;
            try { src = JsonUtility.FromJson<CombatLabRuntime.Results>(File.ReadAllText(raw)); }
            catch (System.Exception ex) { _summary = _scPreview = "Could not read " + Path.GetFileName(raw) + ": " + ex.Message; return; }
            if (src == null || src.fights == null || src.fights.Count == 0 || src.matchNames == null) { _summary = _scPreview = Path.GetFileName(raw) + " has no fights."; return; }

            string error;
            var rebuilt = BuildCross(CrossSkillMode.AllMaxRank, false, SpeedCheckFightsEach, out error);
            if (rebuilt == null) { _summary = _scPreview = error; return; }
            var byName = new Dictionary<string, int>();
            for (int i = 0; i < rebuilt.Count; i++) byName[rebuilt[i].name] = i;

            bool seedsRecorded = src.matchSeeds != null && src.matchSeeds.Count == src.matchNames.Count;
            bool keysRecorded = src.matchKeys != null && src.matchKeys.Count == src.matchNames.Count && src.matchKeys.All(k => !string.IsNullOrEmpty(k));
            var defs = ScSkillDefs();
            var cands = new List<ScCandidate>();
            var mismatch = new List<string>();
            for (int m = 0; m < src.matchNames.Count; m++)
            {
                int i;
                if (!byName.TryGetValue(src.matchNames[m], out i)) { mismatch.Add(src.matchNames[m] + " (not in the current archetype list)"); continue; }
                var e = rebuilt[i];
                if (keysRecorded && ReplayKey(e) != src.matchKeys[m]) { mismatch.Add(e.name + " (settings differ from the 5x run)"); continue; }
                e.seed = seedsRecorded ? src.matchSeeds[m] : _seed + 7919 * i;   // older raw files: the seed StartModeB gave it, rebuilt from the window's seed
                e.useSeed = true;
                e.runtimeTimeScale = SpeedCheckScale;
                e.fights = SpeedCheckFightsEach;
                var c = new ScCandidate { match = m, enc = e, level = e.a.level };
                var ids = new[] { e.a.archetype.Id, e.b.archetype.Id }.OrderBy(x => x).ToArray();
                c.pairing = ids[0] + "|" + ids[1];
                foreach (var s in new[] { e.a, e.b })
                    if (s.archetype != null && s.archetype.skills != null)
                        foreach (var sk in s.archetype.skills)
                            if (sk.skill != null && s.SkillSetting(sk.skill.Id) >= 1)
                                foreach (int k in ScMechanicsOf(sk.skill)) c.has[k] = true;
                var fights = src.fights.Where(f => f.match == m).ToList();
                foreach (var f in fights)
                    foreach (var sr in new[] { f.hero, f.enemy })
                        foreach (var kv in ScCounts(sr.skills))
                        {
                            SkillDefinition d;
                            if (!defs.TryGetValue(kv.Key, out d)) continue;
                            foreach (int k in ScMechanicsOf(d)) c.acts[k] += kv.Value;
                            c.total += kv.Value;
                        }
                if (fights.Count > 0) { for (int k = 0; k < 7; k++) c.acts[k] /= fights.Count; c.total /= fights.Count; }
                var first = fights.Where(f => f.fight < SpeedCheckFightsEach).ToList();
                c.gameSeconds = first.Count > 0 ? first.Average(f => f.duration) : 15f;
                cands.Add(c);
            }
            if (mismatch.Count > 0 && keysRecorded)
            {
                _summary = _scPreview = "The lab settings no longer match " + Path.GetFileName(raw) + " for " + mismatch.Count + " configurations, e.g. " + string.Join("; ", mismatch.Take(3).ToArray())
                                      + ". Put the archetype list, the hero's weapon and the other settings back as they were for the 5x run. Nothing was run.";
                return;
            }
            if (cands.Count == 0) { _summary = _scPreview = "No configuration of " + Path.GetFileName(raw) + " could be rebuilt. Nothing was run."; return; }

            var pick = ScPick(cands, SpeedCheckConfigs);
            var sb = new StringBuilder();
            sb.Append("Source: ").Append(Path.GetFileName(raw)).Append(". ").Append(pick.Count).Append(" configurations x ").Append(SpeedCheckFightsEach).Append(" fights = ")
              .Append(pick.Count * SpeedCheckFightsEach).Append(" fights at ").Append(SpeedCheckScale.ToString("0", CultureInfo.InvariantCulture)).Append("x.");
            if (!seedsRecorded) sb.Append(" This 5x run predates recorded seeds: seeds are rebuilt from the window's seed (").Append(_seed).Append("), so keep it as it was.");
            if (!keysRecorded) sb.Append(" Settings could not be checked against the 5x run (not recorded): keep the lab settings as they were.");
            sb.Append("\nCoverage (configurations with that mechanic used in the 5x run / with it learned):");
            for (int k = 0; k < 7; k++)
                sb.Append("\n  ").Append(ScMechanics[k]).Append(": ").Append(pick.Count(c => c.acts[k] > 0)).Append(" / ").Append(pick.Count(c => c.has[k]));
            sb.Append("\nLevels: ").Append(string.Join(", ", CrossLevels.Select(l => "L" + l + " " + pick.Count(c => c.level == l)).ToArray())).Append(".");
            float est = pick.Sum(c => (c.gameSeconds / SpeedCheckScale + 0.6f) * SpeedCheckFightsEach);
            sb.Append("\nEstimated runtime: about ").Append(Mathf.CeilToInt(est / 60f * 1.15f)).Append(" min (from the 5x fight lengths at ").Append(SpeedCheckScale.ToString("0", CultureInfo.InvariantCulture)).Append("x, plus set-up between fights).");
            sb.Append("\nConfigurations: ").Append(string.Join("; ", pick.Select(c => c.enc.name.Substring(6)).ToArray())).Append(".");
            _scPreview = sb.ToString();
            if (!start) { _summary = _scPreview; return; }
            if (!EditorUtility.DisplayDialog("Combat Laboratory", "Speed check: " + pick.Count * SpeedCheckFightsEach + " fights at " + SpeedCheckScale.ToString("0", CultureInfo.InvariantCulture)
                                             + "x, about " + Mathf.CeilToInt(est / 60f * 1.15f) + " min. Start?", "Start", "Cancel")) return;
            EditorPrefs.SetString(SpeedCheckSourceKey, raw);
            StartModeB(pick.Select(c => c.enc).ToList(), SpeedCheckPrefix + "_SkillsMax", SpeedCheckFightsEach);
            if (!EditorApplication.isPlayingOrWillChangePlaymode) EditorPrefs.DeleteKey(SpeedCheckSourceKey);   // StartModeB refused (its reason is in the summary)
        }

        /// <summary>Greedy choice: each pick covers the mechanics the chosen set has seen least, keeps levels and pairings spread, then favours more activations.</summary>
        static List<ScCandidate> ScPick(List<ScCandidate> cands, int count)
        {
            var chosen = new List<ScCandidate>();
            var cover = new int[7];
            var left = new List<ScCandidate>(cands);
            while (chosen.Count < count && left.Count > 0)
            {
                ScCandidate best = null;
                double bestScore = double.MinValue;
                foreach (var c in left)
                {
                    double s = 0;
                    for (int k = 0; k < 7; k++)
                        if (c.acts[k] > 0) s += (1.0 + System.Math.Min(1.0, c.acts[k] / 3.0)) / (1 + cover[k]);   // used in the 5x run
                        else if (c.has[k]) s += 0.25 / (1 + cover[k]);                                           // learned (a passive may never "go off")
                    s -= 0.35 * chosen.Count(x => x.level == c.level);                                           // keep levels even
                    s -= 0.8 * chosen.Count(x => x.pairing == c.pairing && x.level == c.level);                // the other position of the same pairing adds little
                    s -= 0.3 * chosen.Count(x => x.pairing == c.pairing);
                    s += 0.01 * System.Math.Min(c.total, 20);
                    if (s > bestScore) { bestScore = s; best = c; }
                }
                chosen.Add(best);
                left.Remove(best);
                for (int k = 0; k < 7; k++) if (best.acts[k] > 0) cover[k]++;
            }
            return chosen.OrderBy(c => c.match).ToList();   // the 5x run's order
        }

        static Dictionary<string, float> ScCounts(List<string> entries)
        {
            var d = new Dictionary<string, float>();
            if (entries == null) return d;
            foreach (var kv in entries)
            {
                int eq = kv.LastIndexOf('=');
                float v, had;
                if (eq <= 0 || !float.TryParse(kv.Substring(eq + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) continue;
                string k = kv.Substring(0, eq);
                d.TryGetValue(k, out had);
                d[k] = had + v;
            }
            return d;
        }

        /// <summary>Active combat as the Mode B analysis counts it: first engagement to death (death: Health, else the fatal hit, else the end).</summary>
        static float ScActive(CombatLabRuntime.FightResult f)
        {
            var loser = f.winner == 1 ? f.enemy : f.winner == 2 ? f.hero : null;
            var killer = f.winner == 1 ? f.hero : f.winner == 2 ? f.enemy : null;
            float death = loser != null ? loser.deathAt : Mathf.Max(f.hero.deathAt, f.enemy.deathAt);
            if (death < 0f && killer != null && killer.fatalAt >= 0f) death = killer.fatalAt;
            if (death < 0f && !f.timeout && f.winner != 0) death = f.duration;
            float eng = Earliest(f.hero.engageAt, f.enemy.engageAt);
            return death >= 0f && eng >= 0f ? Mathf.Max(0f, death - eng) : -1f;
        }

        // ------------------------------------------------------------------ the report

        sealed class ScPair
        {
            public string what, unit = "";
            public List<double> slow = new List<double>(), fast = new List<double>();   // one value per fight (paired: the same fight at 2x and at 5x)
            public bool rate;     // a 0/1 share: the difference is shown in points
        }

        static ScPair ScGet(Dictionary<string, ScPair> d, List<string> order, string what, string unit = "", bool rate = false)
        {
            ScPair p;
            if (!d.TryGetValue(what, out p)) { d[what] = p = new ScPair { what = what, unit = unit, rate = rate }; order.Add(what); }
            return p;
        }

        /// <summary>A difference counts as significant when the paired mean change is more than twice its standard error AND big in itself
        /// (15% of the 5x value, or 10 points for a share). Small samples are marked instead of flagged.</summary>
        static string ScVerdict(ScPair p, out bool significant, out double diff, out double rel)
        {
            significant = false; diff = 0; rel = 0;
            int n = System.Math.Min(p.slow.Count, p.fast.Count);
            if (n < 5) return "too few";
            var d = new List<double>();
            for (int i = 0; i < n; i++) d.Add(p.slow[i] - p.fast[i]);
            diff = d.Average();
            double mf = p.fast.Take(n).Average();
            rel = System.Math.Abs(mf) > 1e-9 ? diff / System.Math.Abs(mf) : (System.Math.Abs(diff) > 1e-9 ? 9.99 : 0);
            double mean = diff;
            double sd = n > 1 ? System.Math.Sqrt(d.Sum(x => (x - mean) * (x - mean)) / (n - 1)) : 0;
            double se = sd / System.Math.Sqrt(n);
            bool big = p.rate ? System.Math.Abs(diff) >= 0.10 : System.Math.Abs(rel) >= 0.15;
            bool beyondNoise = System.Math.Abs(diff) > 2 * se;
            significant = big && beyondNoise;
            if (significant) return "DIFFERENT";
            if (big) return "within noise";
            return "matches";
        }

        static string ScRow(ScPair p, out bool significant)
        {
            double diff, rel;
            string v = ScVerdict(p, out significant, out diff, out rel);
            int n = System.Math.Min(p.slow.Count, p.fast.Count);
            System.Func<double, string> fmt = x => p.rate ? P0(x) : x.ToString(System.Math.Abs(x) >= 100 ? "0" : "0.00", CultureInfo.InvariantCulture) + p.unit;
            double mf = n > 0 ? p.fast.Take(n).Average() : 0, ms = n > 0 ? p.slow.Take(n).Average() : 0;
            string change = n == 0 ? "-" : p.rate ? Signed(diff * 100, " pts", 0) : (System.Math.Abs(mf) > 1e-9 ? Signed(rel * 100, "%", 0) : Signed(diff, p.unit, 2));
            return "<tr><td>" + p.what + "</td><td>" + (n > 0 ? fmt(mf) : "-") + "</td><td>" + (n > 0 ? fmt(ms) : "-") + "</td><td>" + change + "</td><td>" + n + "</td><td"
                   + (significant ? " style=\"color:#b00;font-weight:bold\"" : "") + ">" + v + "</td></tr>";
        }

        /// <summary>Compares the 2x replay with the same fights of the 5x run. Also writes &lt;stem&gt;_speedcheck.csv. Returns the HTML section.</summary>
        static string SpeedCheckReport(CombatLabRuntime.Results slow, string srcRaw, string stem, out string line)
        {
            line = "Speed check: the 5x run to compare with was not found (" + (string.IsNullOrEmpty(srcRaw) ? "not recorded" : Path.GetFileName(srcRaw)) + ").";
            if (string.IsNullOrEmpty(srcRaw) || !File.Exists(srcRaw)) return "<h2>Speed check, 2x against 5x</h2><p>" + line + "</p>";
            CombatLabRuntime.Results fast;
            try { fast = JsonUtility.FromJson<CombatLabRuntime.Results>(File.ReadAllText(srcRaw)); }
            catch (System.Exception ex) { line = "Speed check: could not read " + Path.GetFileName(srcRaw) + ": " + ex.Message; return "<h2>Speed check, 2x against 5x</h2><p>" + line + "</p>"; }
            return SpeedCheckCompare(slow, fast, Path.GetFileName(srcRaw), stem, ScSkillDefs(), out line);
        }

        static string SpeedCheckCompare(CombatLabRuntime.Results slow, CombatLabRuntime.Results fast, string srcName, string stem, Dictionary<string, SkillDefinition> defs, out string line)
        {
            var fastIx = new Dictionary<string, int>();
            for (int i = 0; i < fast.matchNames.Count; i++) fastIx[fast.matchNames[i]] = i;
            bool effectsRecorded = fast.fights.Any(f => (f.hero.effects != null && f.hero.effects.Count > 0) || (f.enemy.effects != null && f.enemy.effects.Count > 0)
                                                        || f.hero.buffSeconds > 0f || f.enemy.buffSeconds > 0f);
            var overall = new Dictionary<string, ScPair>(); var oOrder = new List<string>();
            var mech = new Dictionary<string, ScPair>(); var mOrder = new List<string>();
            var skill = new Dictionary<string, ScPair>(); var sOrder = new List<string>();
            var perConfig = new List<string>();
            int paired = 0, sameWinner = 0, unmatched = 0;
            double slowFrames = 0, fastFrames = 0;

            for (int mi = 0; mi < slow.matchNames.Count; mi++)
            {
                int fm;
                string name = slow.matchNames[mi];
                if (!fastIx.TryGetValue(name, out fm)) { unmatched++; continue; }
                int cfgPairs = 0, cfgSlowWins = 0, cfgFastWins = 0;
                var cfgSlowAct = new List<float>(); var cfgFastAct = new List<float>();
                double cfgSlowSk = 0, cfgFastSk = 0;
                foreach (var fs in slow.fights.Where(f => f.match == mi))
                {
                    var ff = fast.fights.FirstOrDefault(f => f.match == fm && f.fight == fs.fight);
                    if (ff == null) { unmatched++; continue; }
                    paired++; cfgPairs++;
                    if (fs.winner == ff.winner) sameWinner++;
                    slowFrames += fs.meanFrameSeconds; fastFrames += ff.meanFrameSeconds;
                    if (fs.winner == 1) cfgSlowWins++;
                    if (ff.winner == 1) cfgFastWins++;
                    float aS = ScActive(fs), aF = ScActive(ff);
                    if (aS >= 0f) cfgSlowAct.Add(aS);
                    if (aF >= 0f) cfgFastAct.Add(aF);
                    cfgSlowSk += fs.hero.skillActivations + fs.enemy.skillActivations; cfgFastSk += ff.hero.skillActivations + ff.enemy.skillActivations;

                    var pair = new[] { fs, ff };
                    for (int w = 0; w < 2; w++)
                    {
                        var f = pair[w];
                        System.Action<string, string, bool, double> add = (what, unit, rate, v) => { var p = ScGet(overall, oOrder, what, unit, rate); (w == 0 ? p.slow : p.fast).Add(v); };
                        add("Hero win rate", "", true, f.winner == 1 ? 1 : 0);
                        float act = ScActive(f);
                        if (aS >= 0f && aF >= 0f) add("Active combat (s)", " s", false, act);
                        add("Skill activations per fight", "", false, f.hero.skillActivations + f.enemy.skillActivations);
                        add("Calculated damage per fight", "", false, f.hero.damage + f.hero.overkill + f.enemy.damage + f.enemy.overkill);
                        add("Damage outside melee hits per fight (approximate: skills, damage over time, areas)", "", false,
                            Mathf.Max(0f, f.hero.damage + f.hero.overkill - f.hero.finalSum) + Mathf.Max(0f, f.enemy.damage + f.enemy.overkill - f.enemy.finalSum));
                        add("Damage prevented by skills per fight", "", false, f.hero.preventedSkill + f.enemy.preventedSkill);
                        add("Healing per fight (all)", "", false, f.hero.healing + f.enemy.healing);
                        add("Regeneration per fight", "", false, f.hero.regen + f.enemy.regen);
                        add("Shield absorbed per fight", "", false, f.hero.shieldAbsorbed + f.enemy.shieldAbsorbed);
                        add("Interrupted attacks per fight", "", false, f.hero.interrupted + f.enemy.interrupted);
                        add("Staggers per fight", "", false, f.hero.staggers + f.enemy.staggers);
                        add("Attacks attempted per fight", "", false, f.hero.attempts + f.enemy.attempts);
                        if (effectsRecorded)
                        {
                            add("Buff seconds per fight", " s", false, f.hero.buffSeconds + f.enemy.buffSeconds);
                            add("Debuff seconds per fight", " s", false, f.hero.debuffSeconds + f.enemy.debuffSeconds);
                        }

                        var actsByMech = new double[7]; var secsByMech = new double[7];
                        var counts = ScCounts(f.hero.skills); foreach (var kv in ScCounts(f.enemy.skills)) { float hv; counts.TryGetValue(kv.Key, out hv); counts[kv.Key] = hv + kv.Value; }
                        var secs = ScCounts(f.hero.effects); foreach (var kv in ScCounts(f.enemy.effects)) { float hv; secs.TryGetValue(kv.Key, out hv); secs[kv.Key] = hv + kv.Value; }
                        var names = new HashSet<string>(counts.Keys.Concat(secs.Keys.Select(k => k.Substring(1))));
                        foreach (var sn in names)
                        {
                            SkillDefinition d;
                            defs.TryGetValue(sn, out d);
                            float c, s1, s2;
                            counts.TryGetValue(sn, out c);
                            secs.TryGetValue("+" + sn, out s1); secs.TryGetValue("-" + sn, out s2);
                            foreach (int k in ScMechanicsOf(d)) { actsByMech[k] += c; secsByMech[k] += s1 + s2; }
                        }
                        for (int k = 0; k < 7; k++)
                        {
                            var p = ScGet(mech, mOrder, ScMechanics[k] + ": activations per fight"); (w == 0 ? p.slow : p.fast).Add(actsByMech[k]);
                            if (effectsRecorded) { var q = ScGet(mech, mOrder, ScMechanics[k] + ": effect seconds per fight", " s"); (w == 0 ? q.slow : q.fast).Add(secsByMech[k]); }
                        }
                    }
                    // per skill: every skill seen in either fight of the pair (0 when it did not go off)
                    var cs = ScCounts(fs.hero.skills).Concat(ScCounts(fs.enemy.skills)).GroupBy(k => k.Key).ToDictionary(g => g.Key, g => g.Sum(x => x.Value));
                    var cf = ScCounts(ff.hero.skills).Concat(ScCounts(ff.enemy.skills)).GroupBy(k => k.Key).ToDictionary(g => g.Key, g => g.Sum(x => x.Value));
                    var es = ScCounts(fs.hero.effects).Concat(ScCounts(fs.enemy.effects)).GroupBy(k => k.Key.Substring(1)).ToDictionary(g => g.Key, g => g.Sum(x => x.Value));
                    var ef = ScCounts(ff.hero.effects).Concat(ScCounts(ff.enemy.effects)).GroupBy(k => k.Key.Substring(1)).ToDictionary(g => g.Key, g => g.Sum(x => x.Value));
                    foreach (var sn in cs.Keys.Concat(cf.Keys).Concat(es.Keys).Concat(ef.Keys).Distinct())
                    {
                        float v;
                        var p = ScGet(skill, sOrder, sn + ": activations");
                        p.slow.Add(cs.TryGetValue(sn, out v) ? v : 0); p.fast.Add(cf.TryGetValue(sn, out v) ? v : 0);
                        if (effectsRecorded)
                        {
                            var q = ScGet(skill, sOrder, sn + ": effect seconds", " s");
                            q.slow.Add(es.TryGetValue(sn, out v) ? v : 0); q.fast.Add(ef.TryGetValue(sn, out v) ? v : 0);
                        }
                    }
                }
                if (cfgPairs > 0)
                    perConfig.Add("<tr><td>" + name + "</td><td>" + Pc(cfgFastWins, cfgPairs) + " / " + Pc(cfgSlowWins, cfgPairs) + "</td><td>" + MedianOf(cfgFastAct) + " / " + MedianOf(cfgSlowAct)
                                  + "</td><td>" + F1(cfgFastSk / cfgPairs) + " / " + F1(cfgSlowSk / cfgPairs) + "</td><td>" + cfgPairs + "</td></tr>");
            }

            var csv = new StringBuilder("table,measure,mean5x,mean2x,change,pairs,verdict\n");
            var flagged = new List<string>();
            System.Func<string, Dictionary<string, ScPair>, List<string>, string> table = (title, dict, order) =>
            {
                var t = new StringBuilder("<h3 style=\"font-size:15px\">" + title + "</h3><table><tr><th>Measure</th><th>5x</th><th>2x</th><th>Change at 2x</th><th>Fights</th><th>Verdict</th></tr>");
                foreach (var k in order)
                {
                    var p = dict[k];
                    if (p.slow.Sum() == 0 && p.fast.Sum() == 0 && dict != overall) continue;   // a mechanic or skill that never showed at either speed
                    bool sig;
                    t.Append(ScRow(p, out sig));
                    double diff, rel; bool s2;
                    string verdict = ScVerdict(p, out s2, out diff, out rel);
                    int n = System.Math.Min(p.slow.Count, p.fast.Count);
                    csv.Append(title.Replace(",", ";")).Append(',').Append(p.what.Replace(",", ";")).Append(',')
                       .Append(n > 0 ? p.fast.Take(n).Average().ToString("0.###", CultureInfo.InvariantCulture) : "").Append(',')
                       .Append(n > 0 ? p.slow.Take(n).Average().ToString("0.###", CultureInfo.InvariantCulture) : "").Append(',')
                       .Append(p.rate ? (diff * 100).ToString("0.#", CultureInfo.InvariantCulture) + " pts" : (rel * 100).ToString("0.#", CultureInfo.InvariantCulture) + "%").Append(',')
                       .Append(n).Append(',').Append(verdict).Append('\n');
                    if (sig) flagged.Add(p.what);
                }
                return t.Append("</table>").ToString();
            };

            var h = new StringBuilder("<h2>Speed check, 2x against 5x</h2>");
            h.Append("<p>The same configurations and seeds as <b>").Append(srcName).Append("</b>, replayed at 2x. Each fight is compared with the same fight (same sides, same seed) at 5x. ")
             .Append("Fights paired: ").Append(paired).Append(unmatched > 0 ? " (" + unmatched + " could not be paired)" : "").Append(". Same winner in ").Append(Pc(sameWinner, paired)).Append(" of the pairs. ")
             .Append("Mean game seconds per frame: 5x ").Append(paired > 0 ? (fastFrames / paired).ToString("0.000", CultureInfo.InvariantCulture) : "-")
             .Append(", 2x ").Append(paired > 0 ? (slowFrames / paired).ToString("0.000", CultureInfo.InvariantCulture) : "-").Append(".</p>");
            h.Append("<p>Verdict: <b>DIFFERENT</b> = the paired change is more than twice its standard error and at least 15% (10 points for a rate). <i>within noise</i> = as large, but not beyond ")
             .Append("what fight-to-fight variation explains. Outcomes depend on frame timing even at the same speed, so some difference between any two runs is expected.</p>");
            if (!effectsRecorded) h.Append("<p><b>Effect duration:</b> the 5x run was recorded before buff and debuff time was measured, so effect seconds are not compared. The 2x figures are in the per-fight raw file.</p>");
            h.Append(table("Overall", overall, oOrder));
            h.Append(table("By mechanic (both fighters)", mech, mOrder));
            h.Append(table("By skill (both fighters, per fight)", skill, sOrder));
            h.Append("<h3 style=\"font-size:15px\">By configuration</h3><table><tr><th>Configuration</th><th>Hero win 5x / 2x</th><th>Active median 5x / 2x</th><th>Activations per fight 5x / 2x</th><th>Fights</th></tr>")
             .Append(string.Join("", perConfig.ToArray())).Append("</table>");
            h.Append("<p>").Append(flagged.Count == 0 ? "No measure differs significantly between 2x and 5x: 5x can be kept for skill-enabled runs."
                                                      : "Differs significantly: " + string.Join("; ", flagged.ToArray()) + ". Investigate these mechanics before deciding whether slower testing is needed.").Append("</p>");
            try { if (!string.IsNullOrEmpty(stem)) File.WriteAllText(stem + "_speedcheck.csv", csv.ToString()); } catch (System.Exception ex) { Debug.LogWarning("[Lab] " + ex.Message); }
            line = "Speed check 2x against 5x (" + srcName + "): " + paired + " paired fights, same winner in " + Pc(sameWinner, paired) + "; "
                 + (flagged.Count == 0 ? "no significant differences." : flagged.Count + " significant differences: " + string.Join("; ", flagged.ToArray()) + ".");
            return h.ToString();
        }
    }
}
#endif

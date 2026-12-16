#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Combat;
using UnityEditor;
using UnityEngine;

// Put in Assets/Scripts/Editor/   (third part of CombatLaboratory.cs)
// Combat Laboratory, Mode B analysis (report schema 2). Works only from the raw results, so it can also reprocess older runs:
// Tools > Kaiju > Testing > Combat Laboratory - Reprocess Mode B Report (writes <stem>_v2.html, _v2.csv and _v2.json next to the old files and
// changes nothing else; safe to run twice).
//  - hits to kill: only fights the fighter won, counting the landed hits of that fight (never hits from lost fights)
//  - calculated hit = HP removed + overkill (a killing blow is counted at its full calculated size, not the HP that was left)
//  - active combat = first damaging hit to death; spawn, arrival, approach and weapon pickup come before it
//  - duration distribution, Carl's brackets (<5, 5-10, 10-15, 15-20, 20+ s active) and every 20 s+ fight listed for investigation
//  - runtime max HP as the fighter really spawned, against the Laboratory's calculation, with a warning when they differ
// Nothing that was not recorded is invented: it is listed as "not measured".
namespace KaijuTools
{
    public sealed partial class CombatLaboratory
    {
        public const int ReportSchema = 3;
        static readonly float[] ActiveBrackets = { 5f, 10f, 15f, 20f };
        static readonly string[] ActiveBracketNames = { "under 5 s", "5 to 10 s", "10 to 15 s", "15 to 20 s", "20 s or longer" };
        static readonly string[] NotMeasuredB3 =
        {
            "the damage breakdown of ranged shots and of damage dealt directly by skills (their HP loss is still counted)", "hit detection and AI decisions in detail",
            "healing for allies (only each fighter's own HP rise is seen)",
        };
        static readonly string[] NotMeasuredB =
        {
            "attempted, completed, interrupted and missed attacks", "critical hits", "poise resistance", "staggers", "damage prevented by armour, resistance and block",
            "skill and shield activations", "healing and regeneration told apart (both appear as healing)", "arrival, first engagement and weapon pickup times",
        };

        /// <summary>One encounter's numbers, from its raw fights only.</summary>
        public sealed class AnalysisB
        {
            public string name;
            public int fights, heroWins, enemyWins, draws, timeouts;
            public List<int> heroWinHits = new List<int>(), enemyWinHits = new List<int>();
            public List<float> total = new List<float>(), active = new List<float>(), firstHit = new List<float>(), real = new List<float>();
            public int[] brackets = new int[5];
            public double landedAll, calcDamage, hpRemoved, overkill, healing;
            public int landedCount, participants, dodges, blocks, lowHpWins;
            public float minHit = float.MaxValue, maxHit;
            public float heroHpMin = float.MaxValue, heroHpMax, enemyHpMin = float.MaxValue, enemyHpMax;
            public float heroHpCalc = float.NaN, enemyHpCalc = float.NaN;
            public List<string> longFights = new List<string>();
            public double heroCalcDmg, enemyCalcDmg;   // calculated damage (HP removed + overkill) by side
            public int heroLandedN, enemyLandedN;
            public List<float> winnerHpPct = new List<float>();   // winner's HP left as a share of max HP, decided fights
            /// <summary>One side's totals (hero or enemy position). Dodges, blocks and poise resists are made by this side; crits, interruptions,
            /// prevDefence and afterShield are of this side's own attacks (so the opponent's prevDefence is what this side's armour removed).</summary>
            public sealed class SideAgg
            {
                public int fights, wins, landed, dodges, blocks, attempts, interrupted, crits, melee, poise;
                public double calc, prevDefence, afterShield;
                // skills and sustain (schema 3): activations by this side, its regeneration and other healing, shield soak, damage its skills kept off it
                // (= the opponent's preventedSkill), its melee final damage and offence multiplier on its own hits
                public int skillUses;
                public double regen, otherHeal, shieldAbs, prevSkillForMe, meleeFinal, offenceSum;
                public Dictionary<string, int> skillCounts = new Dictionary<string, int>();
                public List<int> winHits = new List<int>();
                public List<float> winHp = new List<float>();
            }
            public SideAgg heroAgg = new SideAgg(), enemyAgg = new SideAgg();
            public List<string> warnings = new List<string>();
            public List<int> WinHits { get { return heroWinHits.Concat(enemyWinHits).ToList(); } }

            // schema 3 telemetry (both fighters together unless the name says otherwise)
            public bool telemetry;
            public string activeIs = "first damaging hit to death";
            public int attempts, completed, interrupted, misses, dodgedByTarget, blockedHits, crits, poise, staggers, skillUses, meleeHits;
            public double critExtra, shieldAbsorbed, regen, otherHealing, prevShield, prevDefence, prevSkill;
            public double weaponSum, baseWeaponSum, powerSum, qualitySum, profSum, ownerMulSum, offenceSum, preDefenceSum, finalSum;
            public List<float> arrival = new List<float>(), weaponAt = new List<float>(), engage = new List<float>(), firstAttack = new List<float>(),
                               hitToDeath = new List<float>(), deathToEnd = new List<float>();
            public Dictionary<string, int> skillCounts = new Dictionary<string, int>();
            public float speed;
            public double frameSum, frameMax;
            public int dodgeFights;   // fights (for per-fight rates)
        }

        public static List<AnalysisB> AnalyseB(CombatLabRuntime.Results res, IList<string> names, IList<float> heroHpCalc, IList<float> enemyHpCalc)
        {
            var list = new List<AnalysisB>();
            foreach (var g in res.fights.GroupBy(f => f.match).OrderBy(g => g.Key))
            {
                var a = new AnalysisB { name = g.Key < names.Count ? names[g.Key] : "encounter " + (g.Key + 1), telemetry = res.schema >= 3 };
                if (a.telemetry) a.activeIs = "first engagement to death";
                if (heroHpCalc != null && g.Key < heroHpCalc.Count) a.heroHpCalc = heroHpCalc[g.Key];
                if (enemyHpCalc != null && g.Key < enemyHpCalc.Count) a.enemyHpCalc = enemyHpCalc[g.Key];
                foreach (var f in g)
                {
                    a.fights++;
                    a.speed = f.timeScale > 0f ? f.timeScale : res.timeScale;
                    a.frameSum += f.meanFrameSeconds;
                    a.frameMax = System.Math.Max(a.frameMax, f.maxFrameSeconds);
                    if (f.timeout) a.timeouts++;
                    if (f.winner == 1) { a.heroWins++; a.heroWinHits.Add(f.hero.hits); }
                    else if (f.winner == 2) { a.enemyWins++; a.enemyWinHits.Add(f.enemy.hits); }
                    else a.draws++;
                    var w = f.winner == 1 ? f.hero : f.winner == 2 ? f.enemy : null;
                    if (w != null && w.hpLeft < 0.1f * Mathf.Max(1f, w.maxHp)) a.lowHpWins++;
                    if (w != null) a.winnerHpPct.Add(Mathf.Clamp01(w.hpLeft / Mathf.Max(1f, w.maxHp)));
                    a.heroCalcDmg += f.hero.damage + f.hero.overkill; a.heroLandedN += f.hero.hits;
                    a.enemyCalcDmg += f.enemy.damage + f.enemy.overkill; a.enemyLandedN += f.enemy.hits;
                    for (int sideIx = 0; sideIx < 2; sideIx++)
                    {
                        var sr = sideIx == 0 ? f.hero : f.enemy;
                        var ag = sideIx == 0 ? a.heroAgg : a.enemyAgg;
                        bool won = f.winner == sideIx + 1;
                        ag.fights++; if (won) { ag.wins++; ag.winHits.Add(sr.hits); ag.winHp.Add(Mathf.Clamp01(sr.hpLeft / Mathf.Max(1f, sr.maxHp))); }
                        ag.landed += sr.hits; ag.calc += sr.damage + sr.overkill; ag.dodges += sr.dodges; ag.blocks += sr.blocks;
                        ag.attempts += sr.attempts; ag.interrupted += sr.interrupted; ag.crits += sr.crits; ag.melee += sr.meleeHits; ag.poise += sr.poiseResists;
                        ag.prevDefence += sr.preventedDefence; ag.afterShield += sr.preDefenceSum - sr.preventedShield;
                        var opSide = sideIx == 0 ? f.enemy : f.hero;
                        ag.skillUses += sr.skillActivations; ag.regen += sr.regen; ag.otherHeal += Mathf.Max(0f, sr.healing - sr.regen); ag.shieldAbs += sr.shieldAbsorbed;
                        ag.prevSkillForMe += opSide.preventedSkill; ag.meleeFinal += sr.finalSum; ag.offenceSum += sr.offenceSum;
                        if (sr.skills != null)
                            foreach (var kv in sr.skills)
                            {
                                int eqAt = kv.LastIndexOf('='), cnt, had;
                                if (eqAt <= 0 || !int.TryParse(kv.Substring(eqAt + 1), out cnt)) continue;
                                ag.skillCounts.TryGetValue(kv.Substring(0, eqAt), out had);
                                ag.skillCounts[kv.Substring(0, eqAt)] = had + cnt;
                            }
                    }

                    a.total.Add(f.duration);
                    float act = -1f;
                    if (a.telemetry)
                    {
                        var loser = f.winner == 1 ? f.enemy : f.winner == 2 ? f.hero : null;
                        var killer = f.winner == 1 ? f.hero : f.winner == 2 ? f.enemy : null;
                        // death: the Dead state if it was seen, else the fatal melee hit, else the end of the fight (one frame after the death)
                        float death = loser != null ? loser.deathAt : Mathf.Max(f.hero.deathAt, f.enemy.deathAt);
                        if (death < 0f && killer != null && killer.fatalAt >= 0f) death = killer.fatalAt;
                        if (death < 0f && !f.timeout && f.winner != 0) death = f.duration;
                        float eng = Earliest(f.hero.engageAt, f.enemy.engageAt);
                        if (death >= 0f && eng >= 0f) act = Mathf.Max(0f, death - eng);
                        if (death >= 0f && f.firstHitAt >= 0f) a.hitToDeath.Add(Mathf.Max(0f, death - f.firstHitAt));
                        if (death >= 0f) a.deathToEnd.Add(Mathf.Max(0f, f.duration - death));
                        if (eng >= 0f) a.engage.Add(eng);
                        float arr = Earliest(f.hero.arrivalAt, f.enemy.arrivalAt);
                        if (arr >= 0f) a.arrival.Add(arr);
                        float fa = Earliest(f.hero.firstAttackAt, f.enemy.firstAttackAt);
                        if (fa >= 0f) a.firstAttack.Add(fa);
                        foreach (var s in new[] { f.hero, f.enemy })
                        {
                            if (s.weaponAt > 0f) a.weaponAt.Add(s.weaponAt);
                            a.attempts += s.attempts; a.completed += s.completed; a.interrupted += s.interrupted; a.misses += s.misses; a.dodgedByTarget += s.dodgedByTarget;
                            a.blockedHits += s.blockedHits; a.crits += s.crits; a.poise += s.poiseResists; a.staggers += s.staggers; a.skillUses += s.skillActivations;
                            a.meleeHits += s.meleeHits; a.critExtra += s.critExtra; a.shieldAbsorbed += s.shieldAbsorbed; a.regen += s.regen;
                            a.otherHealing += Mathf.Max(0f, s.healing - s.regen);
                            a.prevShield += s.preventedShield; a.prevDefence += s.preventedDefence; a.prevSkill += s.preventedSkill;
                            a.weaponSum += s.weaponSum; a.baseWeaponSum += s.baseWeaponSum; a.powerSum += s.powerSum; a.qualitySum += s.qualitySum; a.profSum += s.profSum;
                            a.ownerMulSum += s.ownerMulSum; a.offenceSum += s.offenceSum; a.preDefenceSum += s.preDefenceSum; a.finalSum += s.finalSum;
                            if (s.skills != null)
                                foreach (var kv in s.skills)
                                {
                                    int eq = kv.LastIndexOf('='), n, c;
                                    if (eq <= 0 || !int.TryParse(kv.Substring(eq + 1), out n)) continue;
                                    a.skillCounts.TryGetValue(kv.Substring(0, eq), out c);
                                    a.skillCounts[kv.Substring(0, eq)] = c + n;
                                }
                        }
                    }
                    else if (f.firstHitAt >= 0f) act = Mathf.Max(0f, f.duration - f.firstHitAt);
                    if (act >= 0f)
                    {
                        a.active.Add(act);
                        if (f.firstHitAt >= 0f) a.firstHit.Add(f.firstHitAt);
                        int b = 0;
                        while (b < ActiveBrackets.Length && act >= ActiveBrackets[b]) b++;
                        a.brackets[b]++;
                        if (act >= 20f)
                            a.longFights.Add(a.name + ", fight " + f.fight + ": " + F1(act) + " s active (" + F1(f.duration) + " s from spawn), "
                                             + (f.winner == 1 ? "hero" : f.winner == 2 ? "enemy" : "nobody") + " won; landed hits " + f.hero.hits + " / " + f.enemy.hits
                                             + ", dodges " + f.hero.dodges + " / " + f.enemy.dodges + ", blocks " + f.hero.blocks + " / " + f.enemy.blocks
                                             + (w != null ? ", winner HP left " + P0(w.hpLeft / Mathf.Max(1f, w.maxHp)) : ""));
                    }
                    if (f.realSeconds > 0f) a.real.Add(f.realSeconds);

                    foreach (var s in new[] { f.hero, f.enemy })
                    {
                        a.participants++;
                        a.landedAll += s.hits;
                        a.landedCount += s.hits;
                        a.hpRemoved += s.damage;
                        a.overkill += s.overkill;
                        a.calcDamage += s.damage + s.overkill;
                        a.healing += s.healing;
                        a.dodges += s.dodges;
                        a.blocks += s.blocks;
                        if (s.hits > 0 && s.minHit >= 0f) a.minHit = Mathf.Min(a.minHit, s.minHit);
                        a.maxHit = Mathf.Max(a.maxHit, s.maxHit);
                    }
                    a.heroHpMin = Mathf.Min(a.heroHpMin, f.hero.maxHp); a.heroHpMax = Mathf.Max(a.heroHpMax, f.hero.maxHp);
                    a.enemyHpMin = Mathf.Min(a.enemyHpMin, f.enemy.maxHp); a.enemyHpMax = Mathf.Max(a.enemyHpMax, f.enemy.maxHp);
                }
                a.total.Sort(); a.active.Sort(); a.firstHit.Sort(); a.real.Sort();
                foreach (var l in new[] { a.arrival, a.weaponAt, a.engage, a.firstAttack, a.hitToDeath, a.deathToEnd }) l.Sort();
                int decidedFights = a.heroWins + a.enemyWins;
            if (a.active.Count < decidedFights)
                a.warnings.Add(a.name + ": active combat time is missing for " + (decidedFights - a.active.Count) + " of " + decidedFights + " decided fights; duration statistics cover the rest only.");
            CheckHp(a, "hero", a.heroHpMin, a.heroHpMax, a.heroHpCalc, res.newStats);
                CheckHp(a, "enemy", a.enemyHpMin, a.enemyHpMax, a.enemyHpCalc, res.newStats);
                list.Add(a);
            }
            return list;
        }

        static float Earliest(float a, float b) { return a < 0f ? b : b < 0f ? a : Mathf.Min(a, b); }

        static void CheckHp(AnalysisB a, string side, float min, float max, float calc, bool newStats)
        {
            if (max - min > 0.5f) a.warnings.Add(a.name + ": the " + side + "'s max HP changed between fights (" + F1(min) + " to " + F1(max) + ").");
            if (float.IsNaN(calc) || !newStats) return;
            if (Mathf.Abs(max - calc) > 0.5f)
                a.warnings.Add(a.name + ": the " + side + " spawned with " + F1(max) + " max HP, but the Laboratory calculated " + F1(calc) + ". The report uses the runtime value.");
        }

        static string Stat(List<float> sorted, string unit)
        {
            if (sorted.Count == 0) return "not measured";
            return "min " + F1(sorted[0]) + unit + ", mean " + F1(sorted.Average()) + unit + ", median " + F1(Pct(sorted, 0.5f)) + unit + ", p10 " + F1(Pct(sorted, 0.1f))
                 + ", p90 " + F1(Pct(sorted, 0.9f)) + ", p95 " + F1(Pct(sorted, 0.95f)) + ", p99 " + F1(Pct(sorted, 0.99f)) + ", max " + F1(sorted[sorted.Count - 1]) + unit;
        }

        static string JStat(List<float> sorted)
        {
            if (sorted.Count == 0) return "null";
            return "{\"min\":" + F2(sorted[0]) + ",\"mean\":" + F2(sorted.Average()) + ",\"median\":" + F2(Pct(sorted, 0.5f)) + ",\"p10\":" + F2(Pct(sorted, 0.1f))
                 + ",\"p90\":" + F2(Pct(sorted, 0.9f)) + ",\"p95\":" + F2(Pct(sorted, 0.95f)) + ",\"p99\":" + F2(Pct(sorted, 0.99f)) + ",\"max\":" + F2(sorted[sorted.Count - 1]) + "}";
        }

        static string JHits(List<int> v)
        {
            if (v.Count == 0) return "null";
            var s = v.Select(x => (float)x).OrderBy(x => x).ToList();
            return "{\"n\":" + v.Count + ",\"mean\":" + F2(s.Average()) + ",\"median\":" + F1(Pct(s, 0.5f)) + ",\"min\":" + v.Min() + ",\"max\":" + v.Max()
                 + ",\"p10\":" + F1(Pct(s, 0.1f)) + ",\"p90\":" + F1(Pct(s, 0.9f)) + "}";
        }

        static string HitsLine(List<int> v)
        {
            if (v.Count == 0) return "-";
            var s = v.Select(x => (float)x).OrderBy(x => x).ToList();
            return F2(s.Average()) + " (median " + F1(Pct(s, 0.5f)) + ", " + v.Min() + " to " + v.Max() + ")";
        }

        static string F2(double v) { return v.ToString("0.00", CultureInfo.InvariantCulture); }
        static string Hp(float v) { return v == float.MaxValue ? "-" : F1(v); }

        static string Wall(CombatLabRuntime.Results res)
        {
            System.DateTime a, b;
            if (System.DateTime.TryParse(res.started, CultureInfo.InvariantCulture, DateTimeStyles.None, out a)
                && System.DateTime.TryParse(res.finished, CultureInfo.InvariantCulture, DateTimeStyles.None, out b))
                return F1((b - a).TotalMinutes) + " min of real time for " + res.fights.Count + " fights (" + F1((b - a).TotalSeconds / System.Math.Max(1, res.fights.Count)) + " s each)";
            return "not recorded";
        }

        public static string AnalysisCsvB(List<AnalysisB> list)
        {
            var sb = new StringBuilder("# Combat Laboratory Mode B analysis, report schema " + ReportSchema + ". Hits to kill: fights won only. Calculated hit = HP removed + overkill. "
                                       + "Active = first engagement to death (schema 3) or first damaging hit to the end (older results), game seconds. Telemetry columns are empty when not measured.\n");
            sb.Append("encounter,fights,heroWins,enemyWins,draws,timeouts,heroWinHitsMean,enemyWinHitsMean,winHitsMean,winHitsMedian,winHitsMin,winHitsMax,winHitsP10,winHitsP90,")
              .Append("landedPerParticipant,calcHitMean,calcHitMin,calcHitMax,hpRemovedPerHit,overkill,healing,dodges,blocks,winnersUnder10%HP,")
              .Append("activeMin,activeMean,activeMedian,activeP10,activeP90,activeP95,activeP99,activeMax,")
              .Append("totalMin,totalMean,totalMedian,totalP10,totalP90,totalP95,totalP99,totalMax,firstHitMedian,")
              .Append("active<5,active5-10,active10-15,active15-20,active20+,fightsOver20s,heroMaxHpRuntime,heroMaxHpCalculated,enemyMaxHpRuntime,enemyMaxHpCalculated,"
                      + "activeIs,attempts,completed,interrupted,misses,dodgedByTarget,blockedHits,crits,critExtraDamage,poiseResists,staggers,skillActivations,shieldAbsorbed,regeneration,otherHealing,"
                      + "meleeHits,avgWeaponDamage,avgBaseWeapon,avgPower,avgQualityMul,avgProficiency,avgOwnerMul,avgOffenceMul,avgBeforeDefence,avgFinal,preventedShieldBlock,preventedArmourResistance,preventedSkills,"
                      + "arrivalMedian,weaponPickupMedian,engageMedian,firstAttackMedian,firstHitToDeathMedian,deathToEndMedian,"
                      + "heroCalcHit,enemyCalcHit,heroToEnemyHitRatio,winnerHpLeftMedian,winnerHpLeftMean\n");
            foreach (var a in list)
            {
                var w = a.WinHits.Select(x => (float)x).OrderBy(x => x).ToList();
                sb.Append(Csv(a.name)).Append(',').Append(a.fights).Append(',').Append(a.heroWins).Append(',').Append(a.enemyWins).Append(',').Append(a.draws).Append(',').Append(a.timeouts)
                  .Append(',').Append(a.heroWinHits.Count > 0 ? F2(a.heroWinHits.Average()) : "").Append(',').Append(a.enemyWinHits.Count > 0 ? F2(a.enemyWinHits.Average()) : "")
                  .Append(',').Append(w.Count > 0 ? F2(w.Average()) : "").Append(',').Append(w.Count > 0 ? F1(Pct(w, 0.5f)) : "").Append(',').Append(w.Count > 0 ? F0(w[0]) : "")
                  .Append(',').Append(w.Count > 0 ? F0(w[w.Count - 1]) : "").Append(',').Append(w.Count > 0 ? F1(Pct(w, 0.1f)) : "").Append(',').Append(w.Count > 0 ? F1(Pct(w, 0.9f)) : "")
                  .Append(',').Append(F2(a.landedAll / System.Math.Max(1, a.participants)))
                  .Append(',').Append(a.landedCount > 0 ? F1(a.calcDamage / a.landedCount) : "").Append(',').Append(a.minHit < float.MaxValue ? F1(a.minHit) : "").Append(',').Append(F1(a.maxHit))
                  .Append(',').Append(a.landedCount > 0 ? F1(a.hpRemoved / a.landedCount) : "").Append(',').Append(F0(a.overkill)).Append(',').Append(F0(a.healing))
                  .Append(',').Append(a.dodges).Append(',').Append(a.blocks).Append(',').Append(a.lowHpWins);
                foreach (var d in new[] { a.active, a.total })
                    foreach (var q in new[] { -1f, -2f, 0.5f, 0.1f, 0.9f, 0.95f, 0.99f, 2f })
                        sb.Append(',').Append(d.Count == 0 ? "" : q == -1f ? F2(d[0]) : q == -2f ? F2(d.Average()) : q == 2f ? F2(d[d.Count - 1]) : F2(Pct(d, q)));
                sb.Append(',').Append(a.firstHit.Count > 0 ? F2(Pct(a.firstHit, 0.5f)) : "");
                foreach (var c in a.brackets) sb.Append(',').Append(c);
                sb.Append(',').Append(a.longFights.Count).Append(',').Append(Hp(a.heroHpMax)).Append(',').Append(float.IsNaN(a.heroHpCalc) ? "" : F1(a.heroHpCalc))
                  .Append(',').Append(Hp(a.enemyHpMax)).Append(',').Append(float.IsNaN(a.enemyHpCalc) ? "" : F1(a.enemyHpCalc))
                  .Append(',').Append(Csv(a.activeIs));
                if (a.telemetry)
                {
                    double mh = System.Math.Max(1, a.meleeHits);
                    sb.Append(',').Append(a.attempts).Append(',').Append(a.completed).Append(',').Append(a.interrupted).Append(',').Append(a.misses).Append(',').Append(a.dodgedByTarget)
                      .Append(',').Append(a.blockedHits).Append(',').Append(a.crits).Append(',').Append(F0(a.critExtra)).Append(',').Append(a.poise).Append(',').Append(a.staggers)
                      .Append(',').Append(a.skillUses).Append(',').Append(F0(a.shieldAbsorbed)).Append(',').Append(F0(a.regen)).Append(',').Append(F0(a.otherHealing))
                      .Append(',').Append(a.meleeHits).Append(',').Append(F1(a.weaponSum / mh)).Append(',').Append(F1(a.baseWeaponSum / mh)).Append(',').Append(F1(a.powerSum / mh))
                      .Append(',').Append(F2(a.qualitySum / mh)).Append(',').Append(F1(a.profSum / mh)).Append(',').Append(F2(a.ownerMulSum / mh)).Append(',').Append(F2(a.offenceSum / mh))
                      .Append(',').Append(F1(a.preDefenceSum / mh)).Append(',').Append(F1(a.finalSum / mh)).Append(',').Append(F0(a.prevShield)).Append(',').Append(F0(a.prevDefence)).Append(',').Append(F0(a.prevSkill));
                    foreach (var l in new[] { a.arrival, a.weaponAt, a.engage, a.firstAttack, a.hitToDeath, a.deathToEnd }) sb.Append(',').Append(l.Count > 0 ? F2(Pct(l, 0.5f)) : "");
                }
                else sb.Append(',', 33);
                double hh = a.heroLandedN > 0 ? a.heroCalcDmg / a.heroLandedN : 0, eh = a.enemyLandedN > 0 ? a.enemyCalcDmg / a.enemyLandedN : 0;
                sb.Append(',').Append(a.heroLandedN > 0 ? F1(hh) : "").Append(',').Append(a.enemyLandedN > 0 ? F1(eh) : "").Append(',').Append(hh > 0 && eh > 0 ? F2(hh / eh) : "")
                  .Append(',').Append(a.winnerHpPct.Count > 0 ? F2(Pct(a.winnerHpPct.OrderBy(x => x).ToList(), 0.5f)) : "").Append(',').Append(a.winnerHpPct.Count > 0 ? F2(a.winnerHpPct.Average()) : "");
                sb.Append('\n');
            }
            return sb.ToString();
        }

        public static string AnalysisJsonB(List<AnalysisB> list, CombatLabRuntime.Results res, string source)
        {
            var sb = new StringBuilder("{\"reportSchema\":" + ReportSchema + ",\"source\":" + J(source) + ",\"rawSchema\":" + res.schema + ",\"newStats\":" + (res.newStats ? "true" : "false")
                                       + ",\"timeScale\":" + res.timeScale.ToString(CultureInfo.InvariantCulture) + ",\"equipAtStart\":" + (res.equipAtStart ? "true" : "false")
                                       + ",\"wallClock\":" + J(Wall(res)) + ",\"durationsAre\":\"game seconds\",\"activeIs\":" + J(res.schema >= 3 ? "first engagement to death" : "first damaging hit to the end")
                                       + ",\"notMeasured\":[" + string.Join(",", (res.schema >= 3 ? NotMeasuredB3 : NotMeasuredB).Select(J).ToArray()) + "],\"encounters\":[");
            for (int i = 0; i < list.Count; i++)
            {
                var a = list[i];
                if (i > 0) sb.Append(',');
                sb.Append("{\"name\":").Append(J(a.name)).Append(",\"fights\":").Append(a.fights).Append(",\"heroWins\":").Append(a.heroWins).Append(",\"enemyWins\":").Append(a.enemyWins)
                  .Append(",\"draws\":").Append(a.draws).Append(",\"timeouts\":").Append(a.timeouts)
                  .Append(",\"hitsToKill\":{\"hero\":").Append(JHits(a.heroWinHits)).Append(",\"enemy\":").Append(JHits(a.enemyWinHits)).Append(",\"combined\":").Append(JHits(a.WinHits)).Append('}')
                  .Append(",\"landedPerParticipant\":").Append(F2(a.landedAll / System.Math.Max(1, a.participants)))
                  .Append(",\"calculatedHit\":{\"mean\":").Append(a.landedCount > 0 ? F1(a.calcDamage / a.landedCount) : "null").Append(",\"min\":").Append(a.minHit < float.MaxValue ? F1(a.minHit) : "null")
                  .Append(",\"max\":").Append(F1(a.maxHit)).Append("},\"hpRemovedPerHit\":").Append(a.landedCount > 0 ? F1(a.hpRemoved / a.landedCount) : "null")
                  .Append(",\"overkill\":").Append(F0(a.overkill)).Append(",\"healing\":").Append(F0(a.healing)).Append(",\"dodges\":").Append(a.dodges).Append(",\"blocks\":").Append(a.blocks)
                  .Append(",\"winnersUnder10PercentHp\":").Append(a.lowHpWins)
                  .Append(",\"active\":").Append(JStat(a.active)).Append(",\"total\":").Append(JStat(a.total)).Append(",\"firstHitAt\":").Append(JStat(a.firstHit))
                  .Append(",\"realSecondsPerFight\":").Append(JStat(a.real))
                  .Append(",\"activeBrackets\":[").Append(string.Join(",", a.brackets.Select(c => c.ToString()).ToArray())).Append(']')
                  .Append(",\"fightsOver20s\":[").Append(string.Join(",", a.longFights.Select(J).ToArray())).Append(']')
                  .Append(",\"maxHp\":{\"heroRuntime\":").Append(Hp(a.heroHpMax)).Append(",\"heroCalculated\":").Append(float.IsNaN(a.heroHpCalc) ? "null" : F1(a.heroHpCalc))
                  .Append(",\"enemyRuntime\":").Append(Hp(a.enemyHpMax)).Append(",\"enemyCalculated\":").Append(float.IsNaN(a.enemyHpCalc) ? "null" : F1(a.enemyHpCalc)).Append('}')
                  .Append(",\"warnings\":[").Append(string.Join(",", a.warnings.Select(J).ToArray())).Append(']')
                  .Append(",\"telemetry\":").Append(a.telemetry ? JTelemetry(a) : "\"not measured\"").Append('}');
            }
            sb.Append("]}");
            return sb.ToString();
        }

        /// <summary>The analysis as an HTML section (no html/body tags), to put into the Mode B report or a reprocessed report.</summary>
        public static string AnalysisHtmlB(List<AnalysisB> list, CombatLabRuntime.Results res)
        {
            var h = new StringBuilder();
            h.Append("<h2 style=\"font-size:17px\">Runtime analysis (report schema ").Append(ReportSchema).Append(")</h2>")
             .Append("<p class=\"note\">New stats ").Append(res.newStats ? "on" : "off (old rules)").Append(", time scale ").Append(res.timeScale.ToString("0.##", CultureInfo.InvariantCulture))
             .Append("x, ").Append(Esc(Wall(res))).Append(". All durations are game seconds. <b>Active combat</b> runs from ")
             .Append(res.schema >= 3 ? "the first engagement (a fighter first in reach) to death" : "the first damaging hit to the end (these results predate the timing telemetry)")
             .Append(": spawn, arrival, approach and weapon pickup come before it, and the moments after death are not counted. <b>Hits to kill</b> counts the landed hits of fights that fighter won, and nothing from fights it lost. <b>Calculated hit</b> is HP removed plus overkill, ")
             .Append("so a killing blow counts at its full size.</p>");

            h.Append("<table><tr><th>Encounter</th><th>Hero / enemy wins</th><th>Hero hits to kill</th><th>Enemy hits to kill</th><th>Combined hits to kill</th><th>Landed per fighter</th>")
             .Append("<th>Calculated hit (min to max)</th><th>HP removed per hit</th><th>Winners under 10% HP</th><th>Active mean</th><th>Active median</th><th>p90</th><th>p95</th><th>p99</th><th>Active max</th>")
             .Append("<th>From spawn, median</th><th>First hit, median</th>");
            foreach (var n in ActiveBracketNames) h.Append("<th>").Append(n).Append("</th>");
            h.Append("</tr>");
            foreach (var a in list)
            {
                var act = a.active;
                h.Append("<tr><td>").Append(Esc(a.name)).Append("</td><td>").Append(a.heroWins).Append(" / ").Append(a.enemyWins).Append(a.draws > 0 ? " (" + a.draws + " draws)" : "")
                 .Append("</td><td>").Append(HitsLine(a.heroWinHits)).Append("</td><td>").Append(HitsLine(a.enemyWinHits)).Append("</td><td>").Append(HitsLine(a.WinHits))
                 .Append("</td><td>").Append(F2(a.landedAll / System.Math.Max(1, a.participants)))
                 .Append("</td><td>").Append(a.landedCount > 0 ? F0(a.calcDamage / a.landedCount) + " (" + (a.minHit < float.MaxValue ? F0(a.minHit) : "-") + " to " + F0(a.maxHit) + ")" : "-")
                 .Append("</td><td>").Append(a.landedCount > 0 ? F0(a.hpRemoved / a.landedCount) : "-").Append("</td><td>").Append(a.lowHpWins)
                 .Append("</td><td>").Append(act.Count > 0 ? F1(act.Average()) : "-").Append("</td><td>").Append(act.Count > 0 ? F1(Pct(act, 0.5f)) : "-")
                 .Append("</td><td>").Append(act.Count > 0 ? F1(Pct(act, 0.9f)) : "-").Append("</td><td>").Append(act.Count > 0 ? F1(Pct(act, 0.95f)) : "-")
                 .Append("</td><td>").Append(act.Count > 0 ? F1(Pct(act, 0.99f)) : "-").Append("</td><td>").Append(act.Count > 0 ? F1(act[act.Count - 1]) : "-")
                 .Append("</td><td>").Append(a.total.Count > 0 ? F1(Pct(a.total, 0.5f)) : "-").Append("</td><td>").Append(a.firstHit.Count > 0 ? F1(Pct(a.firstHit, 0.5f)) : "-");
                for (int i = 0; i < 5; i++)
                    h.Append("</td><td").Append(i == 4 && a.brackets[4] > 0 ? " style=\"font-weight:700\"" : "").Append(">").Append(a.brackets[i])
                     .Append(act.Count > 0 ? " (" + P0(a.brackets[i] / (double)act.Count) + ")" : "");
                h.Append("</td></tr>");
            }
            int all = list.Sum(a => a.active.Count);
            h.Append("<tr><td><b>All</b></td><td>").Append(list.Sum(a => a.heroWins)).Append(" / ").Append(list.Sum(a => a.enemyWins)).Append("</td><td>")
             .Append(HitsLine(list.SelectMany(a => a.heroWinHits).ToList())).Append("</td><td>").Append(HitsLine(list.SelectMany(a => a.enemyWinHits).ToList())).Append("</td><td>")
             .Append(HitsLine(list.SelectMany(a => a.WinHits).ToList())).Append("</td><td></td><td></td><td></td><td>").Append(list.Sum(a => a.lowHpWins)).Append("</td><td>")
             .Append(all > 0 ? F1(list.SelectMany(a => a.active).Average()) : "-").Append("</td><td colspan=\"7\"></td>");
            for (int i = 0; i < 5; i++) h.Append("<td>").Append(list.Sum(a => a.brackets[i])).Append(all > 0 ? " (" + P0(list.Sum(a => a.brackets[i]) / (double)all) + ")" : "").Append("</td>");
            h.Append("</tr></table>");

            h.Append("<h3 style=\"font-size:15px\">Max HP: runtime against calculated</h3><table><tr><th>Encounter</th><th>Hero runtime</th><th>Hero calculated</th><th>Enemy runtime</th><th>Enemy calculated</th></tr>");
            foreach (var a in list)
                h.Append("<tr><td>").Append(Esc(a.name)).Append("</td><td>").Append(Hp(a.heroHpMax)).Append("</td><td>").Append(float.IsNaN(a.heroHpCalc) ? "not recorded" : F1(a.heroHpCalc))
                 .Append("</td><td>").Append(Hp(a.enemyHpMax)).Append("</td><td>").Append(float.IsNaN(a.enemyHpCalc) ? "not recorded" : F1(a.enemyHpCalc)).Append("</td></tr>");
            h.Append("</table><p class=\"note\">Runtime = what the fighter really spawned with (used for every number above). Calculated = the Laboratory's new-stats figure")
             .Append(res.newStats ? "; the two should match." : ". New stats were off in this run, so the calculated figure was not used and is shown for comparison only.").Append("</p>");

            var warnings = list.SelectMany(a => a.warnings).ToList();
            if (warnings.Count > 0)
            {
                h.Append("<h3 style=\"font-size:15px\">Warnings</h3><ul>");
                foreach (var w in warnings) h.Append("<li>").Append(Esc(w)).Append("</li>");
                h.Append("</ul>");
            }

            var longFights = list.SelectMany(a => a.longFights).ToList();
            h.Append("<h3 style=\"font-size:15px\">Fights with 20 s or more of active combat: ").Append(longFights.Count).Append("</h3>")
             .Append("<p class=\"note\">Flagged for investigation only; nothing is changed. The 20 s guide is for ordinary Standard Arena fights, not bosses, groups, the Expansion Arena or the endless modes.</p>");
            if (longFights.Count > 0)
            {
                h.Append("<ul>");
                foreach (var l in longFights) h.Append("<li>").Append(Esc(l)).Append("</li>");
                h.Append("</ul>");
            }
            if (list.Any(a => a.telemetry)) h.Append(TelemetryHtml(list));
            string speedSection = SpeedHtml(list);
            if (speedSection.Length > 0) h.Append(speedSection);
            h.Append(ScalingHtml(list));
            h.Append("<p class=\"note\">Not measured in this report (shown as not measured, never as 0): ").Append(Esc(string.Join("; ", res.schema >= 3 ? NotMeasuredB3 : NotMeasuredB))).Append(".</p>");
            return h.ToString();
        }

        static string JTelemetry(AnalysisB a)
        {
            double mh = System.Math.Max(1, a.meleeHits);
            var sb = new StringBuilder("{");
            sb.Append("\"attempts\":").Append(a.attempts).Append(",\"completed\":").Append(a.completed).Append(",\"interrupted\":").Append(a.interrupted).Append(",\"missed\":").Append(a.misses)
              .Append(",\"dodgedByTarget\":").Append(a.dodgedByTarget).Append(",\"blockedHits\":").Append(a.blockedHits).Append(",\"crits\":").Append(a.crits).Append(",\"critExtraDamage\":").Append(F0(a.critExtra))
              .Append(",\"poiseResists\":").Append(a.poise).Append(",\"staggers\":").Append(a.staggers).Append(",\"skillActivations\":").Append(a.skillUses)
              .Append(",\"shieldAbsorbed\":").Append(F0(a.shieldAbsorbed)).Append(",\"regeneration\":").Append(F0(a.regen)).Append(",\"otherHealing\":").Append(F0(a.otherHealing))
              .Append(",\"meleeHits\":").Append(a.meleeHits)
              .Append(",\"perMeleeHit\":{\"baseWeapon\":").Append(F1(a.baseWeaponSum / mh)).Append(",\"power\":").Append(F1(a.powerSum / mh)).Append(",\"qualityMul\":").Append(F2(a.qualitySum / mh))
              .Append(",\"proficiency\":").Append(F1(a.profSum / mh)).Append(",\"ownerMul\":").Append(F2(a.ownerMulSum / mh)).Append(",\"weaponDamage\":").Append(F1(a.weaponSum / mh))
              .Append(",\"offenceMul\":").Append(F2(a.offenceSum / mh)).Append(",\"beforeDefence\":").Append(F1(a.preDefenceSum / mh)).Append(",\"final\":").Append(F1(a.finalSum / mh)).Append('}')
              .Append(",\"prevented\":{\"shieldOrBlock\":").Append(F0(a.prevShield)).Append(",\"armourOrResistance\":").Append(F0(a.prevDefence)).Append(",\"skills\":").Append(F0(a.prevSkill)).Append('}')
              .Append(",\"timing\":{\"arrival\":").Append(JStat(a.arrival)).Append(",\"weaponPickup\":").Append(JStat(a.weaponAt)).Append(",\"firstEngagement\":").Append(JStat(a.engage))
              .Append(",\"firstAttack\":").Append(JStat(a.firstAttack)).Append(",\"firstHitToDeath\":").Append(JStat(a.hitToDeath)).Append(",\"deathToEnd\":").Append(JStat(a.deathToEnd)).Append('}')
              .Append(",\"skills\":{").Append(string.Join(",", a.skillCounts.OrderByDescending(kv => kv.Value).Select(kv => J(kv.Key) + ":" + kv.Value).ToArray())).Append("}}");
            return sb.ToString();
        }

        static string Med(List<float> l) { return l.Count > 0 ? F1(Pct(l, 0.5f)) : "-"; }

        // ------------------------------------------------------------------ weapon scaling comparison: "<alt> L<level> <quality> vs Normal"

        static readonly Regex ScalingName = new Regex("^(?:(.+) )?([A-E]) L([0-9]+) (Low|Normal|Magical|Legendary) vs Normal$");

        static string HitRatio(AnalysisB a)
        {
            if (a.heroLandedN == 0 || a.enemyLandedN == 0) return "-";
            double hh = a.heroCalcDmg / a.heroLandedN, eh = a.enemyCalcDmg / a.enemyLandedN;
            return F0(hh) + " / " + F0(eh) + " (x" + F2(eh > 0 ? hh / eh : 0) + ")";
        }

        static string ScalingHtml(List<AnalysisB> list)
        {
            var cells = new Dictionary<string, AnalysisB>();
            var alts = new List<string>();   // "<archetype> <alt>" or "<alt>", in run order
            var levels = new SortedSet<int>();
            foreach (var a in list)
            {
                var m = ScalingName.Match(a.name);
                if (!m.Success) continue;
                string alt = (m.Groups[1].Success ? m.Groups[1].Value + " " : "") + m.Groups[2].Value;
                if (!alts.Contains(alt)) alts.Add(alt);
                levels.Add(int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture));
                cells[alt + "|" + m.Groups[3].Value + "|" + m.Groups[4].Value] = a;
            }
            if (cells.Count == 0) return "";
            var h = new StringBuilder("<h3 style=\"font-size:15px\">Weapon scaling comparison</h3><p class=\"note\">Hero = the fighter with the listed quality; enemy = the same fighter with a Normal weapon. ")
                .Append("Win: the hero's win rate (50% = no advantage). Active s: median and mean active combat seconds. Calculated hit: mean of all landed hits from both fighters (HP removed + overkill). ")
                .Append("Hero hit / Normal hit: each side's mean calculated hit, and their ratio (the relative quality advantage per landed hit). Winner HP: the winner's remaining health, median and mean. ")
                .Append("Hits to kill: the hero's landed hits in the fights it won. 20 s+: fights with 20 s or more of active combat (listed below). ")
                .Append("The Normal row is the mirror: it shows no relative advantage, but differences between alternatives there show the formula's effect on absolute damage and duration. ")
                .Append("The alternative was set for these lab fights only.</p>");
            foreach (var alt in alts)
            {
                h.Append("<h4 style=\"font-size:14px\">").Append(Esc(alt.Length == 1 ? "Alternative " + alt : alt.Substring(0, alt.Length - 2) + ", alternative " + alt.Substring(alt.Length - 1)))
                 .Append("</h4><table><tr><th>Level</th><th>Quality</th><th>Hero win</th><th>Active s median / mean</th>")
                 .Append("<th>Calculated hit</th><th>Hero hit / Normal hit (ratio)</th><th>Winner HP median / mean</th><th>Hits to kill</th><th>Fights</th><th>20 s+</th></tr>");
                foreach (int level in levels)
                    foreach (var q in new[] { "Normal", "Low", "Magical", "Legendary" })
                    {
                        AnalysisB a;
                        if (!cells.TryGetValue(alt + "|" + level + "|" + q, out a)) continue;
                        h.Append("<tr><td>L").Append(level).Append("</td><td>").Append(q).Append("</td><td>").Append(P0(a.heroWins / (double)System.Math.Max(1, a.fights)))
                         .Append("</td><td>").Append(a.active.Count > 0 ? F1(Pct(a.active, 0.5f)) + " / " + F1(a.active.Average()) : "-")
                         .Append("</td><td>").Append(a.landedCount > 0 ? F0(a.calcDamage / a.landedCount) : "-")
                         .Append("</td><td>").Append(HitRatio(a))
                         .Append("</td><td>").Append(a.winnerHpPct.Count > 0 ? P0(Pct(a.winnerHpPct.OrderBy(x => x).ToList(), 0.5f)) + " / " + P0(a.winnerHpPct.Average()) : "-")
                         .Append("</td><td>").Append(a.heroWinHits.Count > 0 ? F1(a.heroWinHits.Average()) : "-")
                         .Append("</td><td>").Append(a.fights).Append("</td><td>").Append(a.longFights.Count).Append("</td></tr>");
                    }
                h.Append("</table>");
            }
            return h.ToString();
        }

        // ------------------------------------------------------------------ Mode A estimate against Mode B runtime, same fighters and seeds

        static string CompareAB(List<Encounter> aList, List<AnalysisB> bList, string aFile)
        {
            if (aList.Count == 0) return "";
            var h = new StringBuilder();
            h.Append("<h3 style=\"font-size:15px\">Mode A estimate against Mode B runtime (same fighters, same seeds)</h3><table><tr><th>Encounter</th><th>Hero win A / B</th>")
             .Append("<th>Median s: A model / B active</th><th>Hits to kill A / B</th><th>Calculated hit A / B</th><th>Crits per hit A / B</th><th>Dodges per fight A / B</th></tr>");
            foreach (var e in aList)
            {
                var b = bList.FirstOrDefault(x => x.name == e.name);
                if (b == null) continue;
                var d = e.durations.OrderBy(x => x).ToList();
                var wa = e.ta.winHits.Concat(e.tb.winHits).ToList();
                double nA = System.Math.Max(1, e.fights), nB = System.Math.Max(1, b.fights);
                int landedA = e.ta.landed + e.tb.landed;
                h.Append("<tr><td>").Append(Esc(e.name)).Append("</td><td>").Append(P0(e.winsA / nA)).Append(" / ").Append(P0(b.heroWins / nB))
                 .Append("</td><td>").Append(d.Count > 0 ? F1(Pct(d, 0.5f)) : "-").Append(" / ").Append(b.active.Count > 0 ? F1(Pct(b.active, 0.5f)) : "-")
                 .Append("</td><td>").Append(wa.Count > 0 ? F2(wa.Average()) : "-").Append(" / ").Append(b.WinHits.Count > 0 ? F2(b.WinHits.Average()) : "-")
                 .Append("</td><td>").Append(landedA > 0 ? F0((e.ta.damage + e.tb.damage) / landedA) : "-").Append(" / ").Append(b.landedCount > 0 ? F0(b.calcDamage / b.landedCount) : "-")
                 .Append("</td><td>").Append(landedA > 0 ? P0((e.ta.crits + e.tb.crits) / (double)landedA) : "-").Append(" / ").Append(b.telemetry && b.meleeHits > 0 ? P0(b.crits / (double)b.meleeHits) : "not measured")
                 .Append("</td><td>").Append(F2((e.ta.dodged + e.tb.dodged) / nA)).Append(" / ").Append(F2(b.dodges / nB)).Append("</td></tr>");
            }
            h.Append("</table><p class=\"note\">Mode A is a mathematical estimate: fighters start in reach, with no walking, spacing, weapon pickup, AI tactics, skills or talents, regeneration, ")
             .Append("shield quality or projectiles, and its seconds are model seconds. Mode B is the reference for gameplay balance. Where the two disagree, the cause is one of those mechanics. ")
             .Append(aFile != null ? "Full Mode A report: " + Esc(Path.GetFileName(aFile)) + "." : "").Append("</p>");
            return h.ToString();
        }

        // ------------------------------------------------------------------ speed validation: each speed against 1x, same encounter

        static readonly Regex SpeedSuffix = new Regex(" @([0-9.]+)x$");

        static double Sd(List<float> v)
        {
            if (v.Count < 2) return 0;
            double m = v.Average();
            return System.Math.Sqrt(v.Sum(x => (x - m) * (x - m)) / (v.Count - 1));
        }

        /// <summary>Differences from 1x that are both statistically clear and large enough to matter; empty = matches 1x.</summary>
        public static List<string> SpeedFlags(AnalysisB r, AnalysisB a)
        {
            var flags = new List<string>();
            // required measurements: a speed can never pass because something was not measured
            foreach (var x in new[] { r, a })
            {
                string which = x == r ? "1x" : a.speed.ToString("0.#", CultureInfo.InvariantCulture) + "x";
                int decided = x.heroWins + x.enemyWins;
                if (x.fights == 0) flags.Add("MISSING: no fights at " + which);
                if (x.active.Count < decided) flags.Add("MISSING: active combat time for " + (decided - x.active.Count) + " of " + decided + " decided fights at " + which);
                if (x.WinHits.Count < decided) flags.Add("MISSING: hits to kill for " + (decided - x.WinHits.Count) + " fights at " + which);
                if (x.landedCount == 0 && decided > 0) flags.Add("MISSING: landed hits at " + which);
                if (x.telemetry && x.attempts == 0 && decided > 0) flags.Add("MISSING: attack telemetry at " + which);
            }
            double p1 = r.heroWins / (double)System.Math.Max(1, r.fights), p2 = a.heroWins / (double)System.Math.Max(1, a.fights);
            double pp = (r.heroWins + a.heroWins) / (double)System.Math.Max(1, r.fights + a.fights);
            if (System.Math.Abs(p2 - p1) >= 0.10 && System.Math.Abs(p2 - p1) > 2 * System.Math.Sqrt(pp * (1 - pp) * (1.0 / System.Math.Max(1, r.fights) + 1.0 / System.Math.Max(1, a.fights))))
                flags.Add("hero win rate " + P0(p2) + " against " + P0(p1));
            MeanFlag(flags, "active combat", r.active, a.active, 0.05, 0.0, " s");
            MeanFlag(flags, "hits to kill", r.WinHits.Select(x => (float)x).ToList(), a.WinHits.Select(x => (float)x).ToList(), 0.0, 0.3, "");
            if (r.landedCount > 0 && a.landedCount > 0)
            {
                double c1 = r.calcDamage / r.landedCount, c2 = a.calcDamage / a.landedCount;
                if (System.Math.Abs(c2 - c1) / System.Math.Max(1e-6, c1) > 0.03) flags.Add("average calculated hit " + F0(c2) + " against " + F0(c1));
            }
            RateFlag(flags, "dodges", r.dodges, r.fights, a.dodges, a.fights);
            RateFlag(flags, "blocks", r.blocks, r.fights, a.blocks, a.fights);
            if (r.telemetry && a.telemetry)
            {
                RateFlag(flags, "attack attempts", r.attempts, r.fights, a.attempts, a.fights);
                RateFlag(flags, "interrupted attacks", r.interrupted, r.fights, a.interrupted, a.fights);
                RateFlag(flags, "missed attacks", r.misses, r.fights, a.misses, a.fights);
                RateFlag(flags, "staggers", r.staggers, r.fights, a.staggers, a.fights);
                RateFlag(flags, "poise resists", r.poise, r.fights, a.poise, a.fights);
                RateFlag(flags, "crits", r.crits, r.fights, a.crits, a.fights);
                RateFlag(flags, "skill activations", r.skillUses, r.fights, a.skillUses, a.fights);
                MeanFlag(flags, "first engagement", r.engage, a.engage, 0.10, 0.0, " s");
                if (r.weaponAt.Count > 0 || a.weaponAt.Count > 0) MeanFlag(flags, "weapon pickup", r.weaponAt, a.weaponAt, 0.10, 0.0, " s");
            }
            return flags;
        }

        static void MeanFlag(List<string> flags, string what, List<float> r, List<float> a, double rel, double abs, string unit)
        {
            if (r.Count < 2 || a.Count < 2) return;
            double m1 = r.Average(), m2 = a.Average(), d = m2 - m1;
            double se = System.Math.Sqrt(Sd(r) * Sd(r) / r.Count + Sd(a) * Sd(a) / a.Count);
            if (System.Math.Abs(d) > 2 * se && System.Math.Abs(d) > System.Math.Max(abs, rel * System.Math.Abs(m1)))
                flags.Add(what + " " + F2(m2) + unit + " against " + F2(m1) + unit);
        }

        static void RateFlag(List<string> flags, string what, int c1, int n1, int c2, int n2)
        {
            if (n1 == 0 || n2 == 0 || (c1 < 5 && c2 < 5)) return;
            double r1 = c1 / (double)n1, r2 = c2 / (double)n2;
            double se = System.Math.Sqrt(c1 / ((double)n1 * n1) + c2 / ((double)n2 * n2));
            if (System.Math.Abs(r2 - r1) > 2.5 * se && System.Math.Abs(r2 - r1) > 0.15 * System.Math.Max(r1, 1e-6))
                flags.Add(what + " " + F2(r2) + " per fight against " + F2(r1));
        }

        /// <summary>Encounters named "... @Nx" grouped by everything before the speed. Empty when the run has no such pairs.</summary>
        static Dictionary<string, List<AnalysisB>> SpeedGroups(List<AnalysisB> list)
        {
            var groups = new Dictionary<string, List<AnalysisB>>();
            foreach (var a in list)
            {
                var m = SpeedSuffix.Match(a.name);
                if (!m.Success) continue;
                string key = a.name.Substring(0, m.Index);
                List<AnalysisB> l;
                if (!groups.TryGetValue(key, out l)) groups[key] = l = new List<AnalysisB>();
                l.Add(a);
            }
            foreach (var k in groups.Keys.ToList()) if (groups[k].Count < 2 || !groups[k].Any(x => Mathf.Approximately(x.speed, 1f))) groups.Remove(k);
            return groups;
        }

        /// <summary>The fastest speed that matched 1x everywhere (every slower speed too), or 0 when the run had no speed comparison.</summary>
        public static float FastestValidated(List<AnalysisB> list, out Dictionary<float, bool> passBySpeed)
        {
            passBySpeed = new Dictionary<float, bool>();
            var groups = SpeedGroups(list);
            if (groups.Count == 0) return 0f;
            foreach (var g in groups.Values)
            {
                var r = g.First(x => Mathf.Approximately(x.speed, 1f));
                foreach (var a in g)
                {
                    bool ok = Mathf.Approximately(a.speed, 1f) || SpeedFlags(r, a).Count == 0;
                    bool prev;
                    passBySpeed[a.speed] = passBySpeed.TryGetValue(a.speed, out prev) ? prev && ok : ok;
                }
            }
            float best = 1f;
            foreach (var s in passBySpeed.Keys.OrderBy(x => x)) { if (!passBySpeed[s]) break; best = s; }
            return best;
        }

        static string SpeedHtml(List<AnalysisB> list)
        {
            var groups = SpeedGroups(list);
            if (groups.Count == 0) return "";
            Dictionary<float, bool> pass;
            float best = FastestValidated(list, out pass);
            var h = new StringBuilder();
            h.Append("<h3 style=\"font-size:15px\">Speed validation against 1x</h3><p><b>Fastest validated speed: ").Append(best.ToString("0.#", CultureInfo.InvariantCulture)).Append("x</b> ")
             .Append("(it and every slower speed match 1x at every level). ");
            foreach (var kv in pass.OrderBy(x => x.Key))
                h.Append(kv.Key.ToString("0.#", CultureInfo.InvariantCulture)).Append("x: ").Append(Mathf.Approximately(kv.Key, 1f) ? "reference" : kv.Value ? "matches" : "<b>differs</b>").Append(". ");
            h.Append("</p><table><tr><th>Encounter</th><th>Speed</th><th>Hero win</th><th>Active mean</th><th>Hits to kill</th><th>Calculated hit</th><th>Dodges / fight</th><th>Staggers / fight</th>")
             .Append("<th>Interrupted / fight</th><th>Missed / fight</th><th>Crits / fight</th><th>Skills / fight</th><th>Game s per frame (mean, max)</th><th>Differences from 1x</th></tr>");
            foreach (var g in groups.OrderBy(x => x.Key))
            {
                var r = g.Value.First(x => Mathf.Approximately(x.speed, 1f));
                foreach (var a in g.Value.OrderBy(x => x.speed))
                {
                    var flags = Mathf.Approximately(a.speed, 1f) ? new List<string>() : SpeedFlags(r, a);
                    double n = System.Math.Max(1, a.fights);
                    h.Append("<tr><td>").Append(Esc(g.Key)).Append("</td><td>").Append(a.speed.ToString("0.#", CultureInfo.InvariantCulture)).Append("x</td><td>").Append(P0(a.heroWins / n))
                     .Append("</td><td>").Append(a.active.Count > 0 ? F2(a.active.Average()) : "-").Append("</td><td>").Append(a.WinHits.Count > 0 ? F2(a.WinHits.Average()) : "-")
                     .Append("</td><td>").Append(a.landedCount > 0 ? F0(a.calcDamage / a.landedCount) : "-").Append("</td><td>").Append(F2(a.dodges / n))
                     .Append("</td><td>").Append(a.telemetry ? F2(a.staggers / n) : "n/a").Append("</td><td>").Append(a.telemetry ? F2(a.interrupted / n) : "n/a")
                     .Append("</td><td>").Append(a.telemetry ? F2(a.misses / n) : "n/a").Append("</td><td>").Append(a.telemetry ? F2(a.crits / n) : "n/a")
                     .Append("</td><td>").Append(a.telemetry ? F2(a.skillUses / n) : "n/a").Append("</td><td>").Append(F2(a.frameSum / n)).Append(", ").Append(F2(a.frameMax))
                     .Append("</td><td style=\"text-align:left\">").Append(Mathf.Approximately(a.speed, 1f) ? "reference" : flags.Count == 0 ? "none" : "<b>" + Esc(string.Join("; ", flags.ToArray())) + "</b>").Append("</td></tr>");
                }
            }
            h.Append("</table><p class=\"note\">A difference is listed only when it is both clear beyond chance (about 2 standard errors, 2.5 for counts) and big enough to matter (5% of fight time, 0.3 hits, ")
             .Append("10 points of win rate, 3% of hit size, 15% of a per-fight count). The same seeds start every speed, but frame timing still changes single fights, so distributions are compared, not fights. ")
             .Append("Large game seconds per frame mean the AI, animations and hit checks run in coarser steps at that speed.</p>");
            return h.ToString();
        }

        static string TelemetryHtml(List<AnalysisB> list)
        {
            var h = new StringBuilder();
            h.Append("<h3 style=\"font-size:15px\">Attacks and defences (both fighters)</h3><table><tr><th>Encounter</th><th>Attempted</th><th>Completed</th><th>Interrupted</th><th>Missed</th>")
             .Append("<th>Dodged by target</th><th>Landed on a raised shield</th><th>Melee hits</th><th>Crits</th><th>Poise resisted</th><th>Staggers</th><th>Skill activations</th><th>Shield absorbed</th>")
             .Append("<th>Regeneration</th><th>Other healing</th></tr>");
            foreach (var a in list.Where(x => x.telemetry))
                h.Append("<tr><td>").Append(Esc(a.name)).Append("</td><td>").Append(a.attempts).Append("</td><td>").Append(a.completed).Append("</td><td>").Append(a.interrupted)
                 .Append("</td><td>").Append(a.misses).Append("</td><td>").Append(a.dodgedByTarget).Append("</td><td>").Append(a.blockedHits).Append("</td><td>").Append(a.meleeHits)
                 .Append("</td><td>").Append(a.crits).Append(a.meleeHits > 0 ? " (" + P0(a.crits / (double)a.meleeHits) + ")" : "").Append("</td><td>").Append(a.poise).Append("</td><td>").Append(a.staggers)
                 .Append("</td><td>").Append(a.skillUses).Append("</td><td>").Append(F0(a.shieldAbsorbed)).Append("</td><td>").Append(F0(a.regen)).Append("</td><td>").Append(F0(a.otherHealing)).Append("</td></tr>");
            h.Append("</table>");

            h.Append("<h3 style=\"font-size:15px\">Damage stages, average per melee hit, in the order the combat code applies them</h3><table><tr><th>Encounter</th><th>Base weapon</th><th>Power</th>")
             .Append("<th>Quality x</th><th>Proficiency</th><th>Owner x</th><th>Weapon damage</th><th>Offence x</th><th>Before defence</th><th>Prevented: shield or block</th>")
             .Append("<th>Prevented: armour or resistance</th><th>Prevented: skills</th><th>Crit added</th><th>Final</th></tr>");
            foreach (var a in list.Where(x => x.telemetry))
            {
                double mh = System.Math.Max(1, a.meleeHits);
                h.Append("<tr><td>").Append(Esc(a.name)).Append("</td><td>").Append(F1(a.baseWeaponSum / mh)).Append("</td><td>").Append(F1(a.powerSum / mh)).Append("</td><td>").Append(F2(a.qualitySum / mh))
                 .Append("</td><td>").Append(F1(a.profSum / mh)).Append("</td><td>").Append(F2(a.ownerMulSum / mh)).Append("</td><td>").Append(F1(a.weaponSum / mh)).Append("</td><td>").Append(F2(a.offenceSum / mh))
                 .Append("</td><td>").Append(F1(a.preDefenceSum / mh)).Append("</td><td>").Append(F1(a.prevShield / mh)).Append("</td><td>").Append(F1(a.prevDefence / mh)).Append("</td><td>").Append(F1(a.prevSkill / mh))
                 .Append("</td><td>").Append(F1(a.critExtra / mh)).Append("</td><td>").Append(F1(a.finalSum / mh)).Append("</td></tr>");
            }
            h.Append("</table><p class=\"note\">Weapon damage = DamageCalculator (base weapon, power, quality and proficiency through the weapon scaling formula, owner bonus, the 10% variance; old rules: the MIGHT scale and their own crit). ")
             .Append("Offence = move, style, boss phase, archetype, skills and proficiency multipliers. Then the target's shield or block, armour or resistance, and damage-taken skills, then the crit. ")
             .Append("Power and quality are 0 and 1 under the old rules. A negative skills figure means the target took more (vulnerability). Ranged shots and direct skill damage are not split here.</p>");

            h.Append("<h3 style=\"font-size:15px\">What sets the fight length</h3><table><tr><th>Encounter</th><th>Max HP</th><th>Hit before defence</th><th>Defence takes</th>")
             .Append("<th>Offence x</th><th>Final hit</th><th>HP / final hit</th><th>Hits to kill (won)</th><th>Attacks per fighter per s</th><th>Landed per attack</th><th>Interrupted per attack</th>")
             .Append("<th>Missed or dodged per attack</th><th>s per landed hit</th><th>Active mean</th></tr>");
            foreach (var a in list.Where(x => x.telemetry))
            {
                double mh = System.Math.Max(1, a.meleeHits), activeSum = a.active.Sum(), att = System.Math.Max(1, a.attempts);
                double fin = a.finalSum / mh, hp = a.heroHpMax == float.MaxValue ? 0 : a.heroHpMax;
                h.Append("<tr><td>").Append(Esc(a.name)).Append("</td><td>").Append(F0(hp)).Append("</td><td>").Append(F0(a.preDefenceSum / mh))
                 .Append("</td><td>").Append(P0(a.prevDefence / System.Math.Max(1e-6, a.preDefenceSum))).Append("</td><td>").Append(F2(a.offenceSum / mh))
                 .Append("</td><td>").Append(F0(fin)).Append("</td><td>").Append(fin > 0 ? F2(hp / fin) : "-").Append("</td><td>").Append(a.WinHits.Count > 0 ? F2(a.WinHits.Average()) : "-")
                 .Append("</td><td>").Append(activeSum > 0 ? F2(a.attempts / (2 * activeSum)) : "-").Append("</td><td>").Append(F2(a.landedCount / att))
                 .Append("</td><td>").Append(F2(a.interrupted / att)).Append("</td><td>").Append(F2((a.misses + a.dodgedByTarget) / att))
                 .Append("</td><td>").Append(a.landedCount > 0 && activeSum > 0 ? F2(2 * activeSum / a.landedCount) : "-").Append("</td><td>").Append(a.active.Count > 0 ? F2(a.active.Average()) : "-").Append("</td></tr>");
            }
            h.Append("</table><p class=\"note\">Fight length = hits needed (max HP / final hit) x time per landed hit. Hits needed is set by HP against damage after defence; time per hit by the attack rate, ")
             .Append("interruptions (staggers), misses and dodges. Offence x = move, style, archetype, skills and proficiency multipliers together.</p>");

            h.Append("<h3 style=\"font-size:15px\">Timing stages, median game seconds from spawn</h3><table><tr><th>Encounter</th><th>Arrival done (AI active)</th><th>Weapon picked up</th>")
             .Append("<th>First engagement</th><th>First attack</th><th>First damaging hit</th><th>First hit to death</th><th>Active (engagement to death)</th><th>Death to end</th><th>Total</th></tr>");
            foreach (var a in list.Where(x => x.telemetry))
                h.Append("<tr><td>").Append(Esc(a.name)).Append("</td><td>").Append(Med(a.arrival)).Append("</td><td>").Append(a.weaponAt.Count > 0 ? Med(a.weaponAt) : "held from the start")
                 .Append("</td><td>").Append(Med(a.engage)).Append("</td><td>").Append(Med(a.firstAttack)).Append("</td><td>").Append(Med(a.firstHit)).Append("</td><td>").Append(Med(a.hitToDeath))
                 .Append("</td><td>").Append(Med(a.active)).Append("</td><td>").Append(Med(a.deathToEnd)).Append("</td><td>").Append(Med(a.total)).Append("</td></tr>");
            h.Append("</table><p class=\"note\">These periods overlap and are never added together. Arrival done is when the fighter leaves its spawn state and the AI starts acting.</p>");

            var skills = new Dictionary<string, int>();
            foreach (var a in list) foreach (var kv in a.skillCounts) { int c; skills.TryGetValue(kv.Key, out c); skills[kv.Key] = c + kv.Value; }
            if (skills.Count > 0)
                h.Append("<p class=\"note\">Skill activations: ").Append(Esc(string.Join(", ", skills.OrderByDescending(kv => kv.Value).Select(kv => kv.Key + " " + kv.Value).ToArray()))).Append(".</p>");
            return h.ToString();
        }

        // ------------------------------------------------------------------ reprocessing older raw results

        [MenuItem("Tools/Kaiju/Testing/Combat Laboratory - Reprocess Mode B Report")]
        static void ReprocessModeB()
        {
            string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "LabReports");
            string raw = EditorUtility.OpenFilePanel("Mode B raw results (_raw.json)", Directory.Exists(dir) ? dir : "", "json");
            if (string.IsNullOrEmpty(raw)) return;
            string written = ReprocessModeB(raw);
            if (written != null) EditorUtility.RevealInFinder(written);
        }

        /// <summary>Writes <stem>_v2.html, _v2.csv and _v2.json from a raw results file and its old summary JSON (for the names). Returns the HTML path.</summary>
        public static string ReprocessModeB(string raw)
        {
            if (!raw.EndsWith("_raw.json")) { Debug.LogWarning("[Lab] Choose a file ending in _raw.json."); return null; }
            var res = JsonUtility.FromJson<CombatLabRuntime.Results>(File.ReadAllText(raw));
            if (res == null || res.fights == null || res.fights.Count == 0) { Debug.LogWarning("[Lab] No fights in " + raw); return null; }
            string stem = raw.Substring(0, raw.Length - "_raw.json".Length);

            var names = new List<string>();
            var heroHp = new List<float>();
            var enemyHp = new List<float>();
            if (res.matchNames != null && res.matchNames.Count > 0) names.AddRange(res.matchNames);
            if (File.Exists(stem + ".json"))
            {
                string old = File.ReadAllText(stem + ".json");
                if (names.Count == 0)
                    foreach (Match m in Regex.Matches(old, "\\{\"name\":\"((?:[^\"\\\\]|\\\\.)*)\"")) names.Add(Regex.Unescape(m.Groups[1].Value));
                int i = 0;
                foreach (Match m in Regex.Matches(old, "\"final\":\\{\"maxHp\":([0-9.]+)"))
                {
                    float v;
                    if (float.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) (i % 2 == 0 ? heroHp : enemyHp).Add(v);
                    i++;
                }
            }
            if (res.heroCalculatedHp != null && res.heroCalculatedHp.Count > 0) { heroHp = res.heroCalculatedHp; enemyHp = res.enemyCalculatedHp; }

            var list = AnalyseB(res, names, heroHp, enemyHp);
            string note = res.schema >= ReportSchema ? "" : "Reprocessed from raw results recorded before report schema " + ReportSchema
                        + ": only what was recorded then is used; nothing has been estimated or filled in.";
            var h = new StringBuilder();
            h.Append("<!DOCTYPE html><html lang=\"en-GB\"><head><meta charset=\"utf-8\"><title>Combat Laboratory: ").Append(Esc(Path.GetFileName(stem))).Append(" (reprocessed)</title><style>")
             .Append(":root{--s:#fff;--p:#f9f9f9;--t1:#191919;--t2:#666;--g:#e6e6e6}@media(prefers-color-scheme:dark){:root{--s:#191919;--p:#0b0b0b;--t1:#efefef;--t2:#9c9c9c;--g:#333}}")
             .Append("body{font:14px/1.45 system-ui,sans-serif;background:var(--p);color:var(--t1);margin:24px}h1{font-size:22px}.note{color:var(--t2)}")
             .Append("table{border-collapse:collapse;font-size:12px;background:var(--s)}td,th{padding:3px 8px;border-bottom:1px solid var(--g);text-align:right;white-space:nowrap}")
             .Append("th:first-child,td:first-child{text-align:left}</style></head><body><h1>Combat Laboratory, Mode B (reprocessed): ").Append(Esc(Path.GetFileName(stem))).Append("</h1>")
             .Append("<p class=\"note\">").Append(Esc(note)).Append(" The original report is unchanged, next to this one.</p>")
             .Append(AnalysisHtmlB(list, res)).Append(CrossHtml(list, new List<Encounter>(), null, null)).Append("</body></html>");
            File.WriteAllText(stem + "_v2.html", h.ToString());
            File.WriteAllText(stem + "_v2.csv", AnalysisCsvB(list));
            File.WriteAllText(stem + "_v2.json", AnalysisJsonB(list, res, Path.GetFileName(raw)));
            Debug.Log("[Lab] Reprocessed " + res.fights.Count + " fights: " + stem + "_v2.html");
            return stem + "_v2.html";
        }
    }
}
#endif

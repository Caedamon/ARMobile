using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Core;
using Fighters;
using UnityEngine;
using Weaponary;

namespace Combat
{
    /// <summary>
    /// Combat Laboratory, Mode B (runtime). Lives only in the lab scene made by Tools > Kaiju > Testing > Combat Laboratory (Mode B button).
    /// In Play mode it spawns the real arena prefab once per fight, with fighters made by the Laboratory (never a roster hero), lets
    /// FighterBrain fight it out (walking, weapon pickup, AI, skills, projectiles, animations), records what happened, destroys the arena and
    /// starts the next fight. When every fight is done it writes the raw results to LabReports and leaves Play mode; the editor turns them into
    /// the usual CSV, JSON and HTML reports.
    /// Isolation: no GameController in the scene, so no rewards, XP, gold, gems, items, Codex progress, unlocks, graves or saves. The fighters'
    /// data are throwaway copies. New Stats In Combat is forced on (or off) for this run only through StatTuning.LabOverride, which is never saved.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatLabRuntime : MonoBehaviour
    {
        [Serializable]
        public sealed class Match
        {
            public string name;
            public string heroJson, enemyJson;          // FighterData, as the save stores it
            public string heroSide, enemySide;          // the Laboratory's settings (editor only), to rebuild the report
            public WeaponDefinition heroWeapon, enemyWeapon;
            public WeaponQuality heroQuality = WeaponQuality.Normal, enemyQuality = WeaponQuality.Normal;
            public int fights = 10;
            public int seed;
            public float timeScale;                     // 0 = the runner's time scale (speed validation gives each match its own)
            public List<string> heroDisabledSkills = new List<string>(), enemyDisabledSkills = new List<string>();   // skill ids left out for the test
            public string key = "";                     // the Laboratory's description of both sides (archetype, level, weapon, skills ...), to replay a configuration later
            public int scaling = -1;                    // weapon scaling comparison: the alternative for this match (StatTuning.LabScaling); -1 = the asset's
        }

        [Serializable]
        public sealed class SideResult
        {
            public int hits, dodges, blocks, pickups;
            public float damage, minHit = -1f, maxHit, overkill, healing, hpLeft, maxHp;

            // schema 3: telemetry from CombatTelemetry (read-only hooks in the combat code)
            public int attempts, completed, interrupted, misses, dodgedByTarget, blockedHits, crits, poiseResists, staggers, skillActivations, meleeHits;
            public float critExtra, shieldAbsorbed, regen, preventedShield, preventedDefence, preventedSkill;
            // Magic1: projectile hits (meleeHits counts swings only), magical hits, and the part of preventedDefence that was Magical Resistance
            public int rangedHits, magicalHits;
            public float preventedResistance;
            public float weaponSum, baseWeaponSum, powerSum, qualitySum, profSum, ownerMulSum, offenceSum, preDefenceSum, finalSum;
            public float arrivalAt = -1f, seekAt = -1f, weaponAt = -1f, engageAt = -1f, firstAttackAt = -1f, firstDamageAt = -1f, fatalAt = -1f, deathAt = -1f;
            public List<string> skills = new List<string>();   // "name=count"
            // game seconds each status effect was showing on this fighter (SkillRunner.GetStatuses, sampled every frame): "+name=seconds" buff, "-name=seconds" debuff
            public float buffSeconds, debuffSeconds;
            public List<string> effects = new List<string>();
            [NonSerialized] public bool inAttack;
            [NonSerialized] public Dictionary<string, int> skillCounts = new Dictionary<string, int>();
            [NonSerialized] public Dictionary<string, float> effectSeconds = new Dictionary<string, float>();
        }

        [Serializable]
        public sealed class FightResult
        {
            public int match, fight, winner;   // winner: 1 hero, 2 enemy, 0 draw or timeout
            public float duration;
            public float firstHitAt = -1f;     // seconds from spawn to the first damage (arrival, approach and pickup come before it)
            public float realSeconds;          // wall-clock seconds of this fight (report schema 2; 0 in older results)
            public float timeScale, meanFrameSeconds, maxFrameSeconds;   // schema 3: speed this fight ran at, and game seconds per frame (big frames = coarse AI and hit timing)
            public bool timeout;
            public SideResult hero = new SideResult(), enemy = new SideResult();
            public List<string> trace = new List<string>();   // optional: every event in order ("seconds side event")
        }

        [Serializable]
        public sealed class Results
        {
            public int schema = 1;            // 2 = names, calculated HP and real seconds; 3 = telemetry and timing stages (older raw files read as 1)
            public string started, finished, error = "";
            public List<string> matchNames = new List<string>();
            public List<int> matchSeeds = new List<int>();          // each match's seed (fight n uses seed + 7919 n), to replay the same fights later
            public List<string> matchKeys = new List<string>();     // Match.key, one per match
            public List<float> heroCalculatedHp = new List<float>(), enemyCalculatedHp = new List<float>();   // the Laboratory's figures, for the runtime check
            public float timeScale;
            public bool newStats, equipAtStart;
            public bool standardMagic;        // Magic1: wands and staves cast in the Standard Arena during this run
            public List<FightResult> fights = new List<FightResult>();
        }

        public GameObject arenaPrefab;
        public List<Match> matches = new List<Match>();
        [Tooltip("ON = every fighter starts holding the match's weapon. OFF = they pick weapons up from the floor, as in the game.")]
        public bool equipAtStart = true;
        [Tooltip("New Stats In Combat for this run only (the asset is not changed).")]
        public bool newStats = true;
        [Tooltip("Magic1: wands and staves cast Magical bolts in the Standard Arena for this run only (StatTuning.LabStandardMagic; the asset is not changed).")]
        public bool standardMagic;
        [Tooltip("1 = real time. Faster only once it has been checked against real time.")]
        [Range(1f, 10f)] public float timeScale = 1f;
        public float timeoutSeconds = 60f;
        public bool mute = true;
        [Tooltip("Writes every combat event of every fight, in order, into the raw results. Big files: use for a few fights.")]
        public bool traceEvents;
        public float pauseBetweenFights = 0.3f;
        public string resultPath = "";
        [HideInInspector] public List<float> heroCalculatedHp = new List<float>(), enemyCalculatedHp = new List<float>();   // set by the Laboratory, one per match
        public bool exitPlayModeWhenDone = true;
        [Tooltip("Points the main camera at each fight (from the side, at a distance that fits both fighters).")]
        public bool frameCamera = true;

        public bool Running { get; private set; }
        Results _results;
        bool _written, _stopRequested;

        static string Clock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.RoundToInt(seconds));
            return s >= 3600 ? (s / 3600) + " h " + (s / 60 % 60) + " min" : s >= 60 ? (s / 60) + " min " + (s % 60) + " s" : s + " s";
        }
        public string Status { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { StatTuning.LabOverride = null; StatTuning.LabScaling = null; StatTuning.LabStandardMagic = null; SkillRunner.LabSkillFilter = null; ArenaFighterSpawner.LabAnySidePrefab = false; }

        IEnumerator Start()
        {
            var results = new Results { schema = 3, started = DateTime.Now.ToString("s"), timeScale = timeScale, newStats = newStats, equipAtStart = equipAtStart, standardMagic = standardMagic };
            foreach (var mt in matches) { results.matchNames.Add(mt.name); results.matchSeeds.Add(mt.seed); results.matchKeys.Add(mt.key ?? ""); }
            results.heroCalculatedHp.AddRange(heroCalculatedHp);
            results.enemyCalculatedHp.AddRange(enemyCalculatedHp);
            var prevPlayer = FighterSession.PlayerFighter;
            var prevEnemy = FighterSession.EnemyFighter;
            var prevMode = FighterSession.Mode;
            float prevVolume = AudioListener.volume;
            Running = true;
            StatTuning.LabOverride = newStats;
            StatTuning.LabStandardMagic = standardMagic;
            CombatTelemetry.Enabled = true;
            ArenaFighterSpawner.LabAnySidePrefab = true;   // lab only: player-only and enemy-only characters can fill either side
            Time.timeScale = Mathf.Max(1f, timeScale);
            if (mute) AudioListener.volume = 0f;

            if (arenaPrefab == null || arenaPrefab.GetComponent<ArenaFighterSpawner>() == null)
                results.error = "No arena prefab with an ArenaFighterSpawner.";
            else
            {
                _results = results;
                int total = 0, done = 0;
                foreach (var mt in matches) total += mt.fights;
                float realStart = Time.realtimeSinceStartup;
                for (int m = 0; m < matches.Count && !_stopRequested; m++)
                    for (int n = 0; n < matches[m].fights && !_stopRequested; n++)
                    {
                        Time.timeScale = matches[m].timeScale > 0f ? matches[m].timeScale : Mathf.Max(1f, timeScale);
                        StatTuning.LabScaling = matches[m].scaling >= 0 ? (WeaponScaling?)matches[m].scaling : null;
                        float elapsed = Time.realtimeSinceStartup - realStart;
                        Status = matches[m].name + ", fight " + (n + 1) + " of " + matches[m].fights + "  |  " + done + " of " + total + " done, " + (total - done) + " left, "
                               + Clock(elapsed) + " elapsed" + (done > 0 ? ", about " + Clock(elapsed / done * (total - done)) + " to go" : "") + "  |  x" + Time.timeScale.ToString("0.#");
                        var box = new FightResult[1];
                        yield return RunFight(matches[m], m, n, box, results);
                        if (box[0] == null) break;   // this match cannot spawn: skip its other fights (the error is in the results)
                        box[0].timeScale = Time.timeScale;
                        results.fights.Add(box[0]);
                        done++;
                        if (pauseBetweenFights > 0f) yield return new WaitForSecondsRealtime(pauseBetweenFights);
                    }
            }

            FighterSession.PlayerFighter = prevPlayer;
            FighterSession.EnemyFighter = prevEnemy;
            FighterSession.Mode = prevMode;
            FighterSession.ClearGroup();
            StatTuning.LabOverride = null;
            StatTuning.LabStandardMagic = null;
            CombatTelemetry.Enabled = false;
            SkillRunner.LabSkillFilter = null;
            StatTuning.LabScaling = null;
            ArenaFighterSpawner.LabAnySidePrefab = false;
            Time.timeScale = 1f;
            AudioListener.volume = prevVolume;
            results.finished = DateTime.Now.ToString("s");
            if (_stopRequested) results.error += (results.error.Length > 0 ? " " : "") + "Stopped early on request: " + results.fights.Count + " fights kept.";
            Write(results);
            _written = true;
            Running = false;
            Status = "Done: " + results.fights.Count + " fights.";
            Debug.Log("[Lab] Mode B finished: " + results.fights.Count + " fights" + (results.error.Length > 0 ? " (" + results.error + ")" : "") + ". " + resultPath);
#if UNITY_EDITOR
            if (exitPlayModeWhenDone) UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        void OnDestroy()
        {
            StatTuning.LabOverride = null;   // also when Play mode is stopped by hand
            StatTuning.LabStandardMagic = null;
            ArenaFighterSpawner.LabAnySidePrefab = false;
            CombatTelemetry.Enabled = false;
            SkillRunner.LabSkillFilter = null;
            StatTuning.LabScaling = null;
            if (_results != null && !_written)   // Play mode stopped by hand: keep the fights that finished
            {
                _results.finished = DateTime.Now.ToString("s");
                _results.error += (_results.error.Length > 0 ? " " : "") + "Play mode was stopped by hand: " + _results.fights.Count + " finished fights kept.";
                Write(_results);
                _written = true;
            }
            Time.timeScale = 1f;
        }

        void Write(Results r)
        {
            if (string.IsNullOrEmpty(resultPath)) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(resultPath));
                File.WriteAllText(resultPath, JsonUtility.ToJson(r, true));
            }
            catch (Exception e) { Debug.LogError("[Lab] Could not write " + resultPath + ": " + e.Message); }
        }

        IEnumerator RunFight(Match m, int mi, int n, FightResult[] box, Results results)
        {
            UnityEngine.Random.InitState(m.seed + 7919 * n);   // same start each time; the outcome still depends on frame timing
            FighterSession.ClearGroup();
            FighterSession.Mode = FightMode.DeathMatch;
            FighterSession.PlayerFighter = JsonUtility.FromJson<FighterData>(m.heroJson);
            FighterSession.EnemyFighter = JsonUtility.FromJson<FighterData>(m.enemyJson);

            var heroOff = m.heroDisabledSkills ?? new List<string>();
            var enemyOff = m.enemyDisabledSkills ?? new List<string>();
            SkillRunner.LabSkillFilter = (data, id) =>
            {
                if (data == null || data.displayName == null) return true;
                var off = data.displayName.StartsWith("Lab Hero") ? heroOff : data.displayName.StartsWith("Lab Enemy") ? enemyOff : null;
                return off == null || !off.Contains(id);
            };
            var stage = Instantiate(arenaPrefab, Vector3.zero, Quaternion.identity);   // the spawner builds both fighters in Awake
            FighterSession.EnemyFighter = null;
            var sp = stage.GetComponent<ArenaFighterSpawner>();
            if (sp == null || sp.Player == null || sp.Enemy == null)
            {
                results.error = "The arena did not spawn both fighters (" + m.name + "). See the Console for [Fighters] errors.";
                Destroy(stage);
                yield break;
            }

            if (frameCamera) Frame(sp.Player.transform.position, sp.Enemy.transform.position);
            if (equipAtStart)
            {
                Equip(sp.Player, m.heroWeapon, m.heroQuality);
                Equip(sp.Enemy, m.enemyWeapon, m.enemyQuality);
            }

            var r = new FightResult { match = mi, fight = n };
            var hHp = sp.Player.GetComponent<Health>();
            var eHp = sp.Enemy.GetComponent<Health>();
            var hAi = sp.Player.GetComponent<MeleeAI>();
            var eAi = sp.Enemy.GetComponent<MeleeAI>();
            if (hHp == null || eHp == null)
            {
                results.error = "A fighter has no Health (" + m.name + ").";
                Destroy(stage);
                yield break;
            }
            r.hero.maxHp = hHp.MaxHP;
            r.enemy.maxHp = eHp.MaxHP;

            var hLast = new float[] { hHp.CurrentHP, 0f };   // [0] HP now, [1] size of the last hit taken
            var eLast = new float[] { eHp.CurrentHP, 0f };
            float t0 = Time.time;
            // deathAt from Health itself: covers melee, ranged and skill damage alike (FighterBrain's Dead state is not announced through EnterState)
            Action<float, float> onHero = (cur, max) => { if (cur < hLast[0] && r.firstHitAt < 0f) r.firstHitAt = Time.time - t0; if (cur <= 0f && r.hero.deathAt < 0f) r.hero.deathAt = Time.time - t0; Track(cur, hLast, r.hero, r.enemy); };
            Action<float, float> onEnemy = (cur, max) => { if (cur < eLast[0] && r.firstHitAt < 0f) r.firstHitAt = Time.time - t0; if (cur <= 0f && r.enemy.deathAt < 0f) r.enemy.deathAt = Time.time - t0; Track(cur, eLast, r.enemy, r.hero); };
            Action<MeleeAI, string> onText = (who, text) =>
            {
                if (string.IsNullOrEmpty(text) || who == null) return;
                var side = who == hAi ? r.hero : who == eAi ? r.enemy : null;
                if (side == null) return;
                if (text == "Dodge!") side.dodges++;
                else if (text == "Block!") side.blocks++;
                else if (text.StartsWith("Picked up")) side.pickups++;
                else if (text.StartsWith("Got hit for "))
                {
                    // the lethal hit (announced right after the HP change): what it would have dealt beyond the HP that was left
                    float amount;
                    var other = side == r.hero ? r.enemy : r.hero;
                    float landed = side == r.hero ? hLast[1] : eLast[1];
                    if (float.TryParse(text.Substring(12), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out amount)
                        && (side == r.hero ? hHp : eHp).IsDead)
                    {
                        other.overkill += Mathf.Max(0f, amount - landed);
                        other.maxHit = Mathf.Max(other.maxHit, amount);   // the killing blow's full size (Track only saw the HP that was left)
                        other.minHit = other.minHit < 0f ? amount : Mathf.Min(other.minHit, amount);
                    }
                }
            };
            hHp.OnHealthChanged += onHero;
            eHp.OnHealthChanged += onEnemy;
            BattleEvents.OnActionText += onText;

            // telemetry: which side a GameObject belongs to, and the clock since spawn
            var heroRoot = sp.Player.transform;
            var enemyRoot = sp.Enemy.transform;
            Func<GameObject, SideResult> sideOf = go =>
                go == null ? null : go.transform == heroRoot || go.transform.IsChildOf(heroRoot) ? r.hero : go.transform == enemyRoot || go.transform.IsChildOf(enemyRoot) ? r.enemy : null;
            Func<SideResult, string> nameOf = s => s == r.hero ? "hero" : "enemy";
            if (equipAtStart) { r.hero.weaponAt = 0f; r.enemy.weaponAt = 0f; }
            Action<SideResult, string> trace = (s, what) => { if (traceEvents) r.trace.Add((Time.time - t0).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " " + nameOf(s) + " " + what); };
            Action<GameObject, string> onState = (go, st) =>
            {
                var s = sideOf(go);
                if (s == null) return;
                float now = Time.time - t0;
                trace(s, "state " + st);
                if (s.inAttack && st != "Attack") { s.interrupted++; s.inAttack = false; }
                switch (st)
                {
                    case "Approach": if (s.arrivalAt < 0f) s.arrivalAt = now; break;
                    case "SeekWeapon": if (s.arrivalAt < 0f) s.arrivalAt = now; if (s.seekAt < 0f) s.seekAt = now; break;
                    case "Pickup": if (s.weaponAt < 0f) s.weaponAt = now; break;
                    case "Engage": if (s.engageAt < 0f) s.engageAt = now; break;
                    case "Attack": s.attempts++; s.inAttack = true; if (s.firstAttackAt < 0f) s.firstAttackAt = now; if (s.engageAt < 0f) s.engageAt = now; break;
                    case "Hit": s.staggers++; break;
                    case "Dead": if (s.deathAt < 0f) s.deathAt = now; break;
                }
            };
            Action<GameObject, string, float> onEvent = (go, what, v) =>
            {
                var s = sideOf(go);
                if (s == null) return;
                trace(s, v != 0f ? what + " " + v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : what);
                if (what == "AttackEnd") { if (s.inAttack) s.completed++; s.inAttack = false; }
                else if (what == "Miss") s.misses++;
                else if (what == "DodgedByTarget") s.dodgedByTarget++;
                else if (what == "PoiseResist") s.poiseResists++;
                else if (what == "ShieldAbsorb") s.shieldAbsorbed += v;
                else if (what == "Regen") s.regen += v;
                else if (what.StartsWith("Skill:"))
                {
                    s.skillActivations++;
                    string k = what.Substring(6);
                    int c;
                    s.skillCounts.TryGetValue(k, out c);
                    s.skillCounts[k] = c + 1;
                }
            };
            Action<CombatTelemetry.Hit> onHit = h =>
            {
                var s = sideOf(h.attacker);
                if (s == null) return;
                float now = Time.time - t0;
                var w = CombatTelemetry.LastWeapon;
                bool sameAttacker = w.attacker == h.attacker;
                float oldCrit = sameAttacker ? Mathf.Max(1f, w.oldRulesCrit) : 1f;
                float pre = h.weapon * h.offence;                       // before the target's incoming factor
                float afterShield = pre * h.shieldFactor;
                float afterDefence = afterShield * h.defenceFactor;
                float afterSkill = afterDefence * h.skillTaken;
                if (h.ranged) s.rangedHits++; else s.meleeHits++;
                if (h.kind == DamageKind.Magical) { s.magicalHits++; s.preventedResistance += afterShield - afterDefence; }
                if (h.blocked) s.blockedHits++;
                if (h.crit || oldCrit > 1f)
                {
                    s.crits++;
                    s.critExtra += h.final - afterSkill / oldCrit;      // what the crit added (old rules: rolled inside the weapon damage)
                }
                s.preventedShield += pre - afterShield;
                s.preventedDefence += afterShield - afterDefence;
                s.preventedSkill += afterDefence - afterSkill;          // negative = the target takes more (vulnerability)
                s.weaponSum += h.weapon;
                s.offenceSum += h.offence;
                s.preDefenceSum += pre;
                s.finalSum += h.final;
                if (sameAttacker)
                {
                    s.baseWeaponSum += w.baseDamage; s.powerSum += w.power; s.qualitySum += w.quality; s.profSum += w.proficiency; s.ownerMulSum += w.ownerMul;
                }
                if (s.firstDamageAt < 0f && h.hpAfter < h.hpBefore) s.firstDamageAt = now;
                if (h.hpBefore > 0f && h.hpAfter <= 0f && s.fatalAt < 0f) s.fatalAt = now;
                trace(s, "hit " + h.final.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + (h.crit || oldCrit > 1f ? " crit" : "") + (h.blocked ? " blocked" : "")
                         + " (weapon " + h.weapon.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + ", HP " + h.hpBefore.ToString("0", System.Globalization.CultureInfo.InvariantCulture)
                         + " -> " + h.hpAfter.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + ")");
            };
            CombatTelemetry.OnState += onState;
            CombatTelemetry.OnEvent += onEvent;
            CombatTelemetry.OnHit += onHit;

            t0 = Time.time;
            float real0 = Time.realtimeSinceStartup;
            int frames = 0;
            float frameSum = 0f, frameMax = 0f;
            var hSkills = sp.Player.GetComponent<SkillRunner>();
            var eSkills = sp.Enemy.GetComponent<SkillRunner>();
            var buffs = new List<SkillRunner.StatusInfo>();
            var debuffs = new List<SkillRunner.StatusInfo>();
            var seen = new HashSet<string>();
            while (!hHp.IsDead && !eHp.IsDead && Time.time - t0 < timeoutSeconds)
            {
                // what each fighter shows next to its portrait now: counted for the frame that follows (read-only)
                if (hSkills == null) hSkills = sp.Player.GetComponent<SkillRunner>();
                if (eSkills == null) eSkills = sp.Enemy.GetComponent<SkillRunner>();
                var hNow = Statuses(hSkills, buffs, debuffs, seen);
                var eNow = Statuses(eSkills, buffs, debuffs, seen);
                yield return null;
                frames++; frameSum += Time.deltaTime; frameMax = Mathf.Max(frameMax, Time.deltaTime);
                AddEffects(r.hero, hNow, Time.deltaTime);
                AddEffects(r.enemy, eNow, Time.deltaTime);
            }
            r.meanFrameSeconds = frames > 0 ? frameSum / frames : 0f;
            r.maxFrameSeconds = frameMax;
            yield return null;   // let a same-frame double knockout land

            r.duration = Time.time - t0;
            r.realSeconds = Time.realtimeSinceStartup - real0;
            r.timeout = !hHp.IsDead && !eHp.IsDead;
            r.winner = hHp.IsDead && eHp.IsDead ? 0 : eHp.IsDead ? 1 : hHp.IsDead ? 2 : 0;
            r.hero.hpLeft = hHp.CurrentHP;
            r.enemy.hpLeft = eHp.CurrentHP;

            hHp.OnHealthChanged -= onHero;
            eHp.OnHealthChanged -= onEnemy;
            BattleEvents.OnActionText -= onText;
            CombatTelemetry.OnState -= onState;
            CombatTelemetry.OnEvent -= onEvent;
            CombatTelemetry.OnHit -= onHit;
            foreach (var s in new[] { r.hero, r.enemy })
            {
                foreach (var kv in s.skillCounts) s.skills.Add(kv.Key + "=" + kv.Value);
                foreach (var kv in s.effectSeconds) s.effects.Add(kv.Key + "=" + kv.Value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
            }
            Destroy(stage);
            yield return null;
            box[0] = r;
        }

        // The names of the buffs ("+name") and debuffs ("-name") a fighter shows now, each once.
        static List<string> Statuses(SkillRunner sr, List<SkillRunner.StatusInfo> buffs, List<SkillRunner.StatusInfo> debuffs, HashSet<string> seen)
        {
            var now = new List<string>();
            if (sr == null) return now;
            buffs.Clear(); debuffs.Clear(); seen.Clear();
            sr.GetStatuses(buffs, debuffs);
            foreach (var b in buffs) if (seen.Add("+" + b.name)) now.Add("+" + b.name);
            foreach (var d in debuffs) if (seen.Add("-" + d.name)) now.Add("-" + d.name);
            return now;
        }

        static void AddEffects(SideResult s, List<string> now, float dt)
        {
            foreach (var k in now)
            {
                float had;
                s.effectSeconds.TryGetValue(k, out had);
                s.effectSeconds[k] = had + dt;
                if (k[0] == '+') s.buffSeconds += dt; else s.debuffSeconds += dt;
            }
        }

        // HP went down: the other side landed a hit of that size. HP went up: this side healed.
        static void Track(float cur, float[] last, SideResult self, SideResult other)
        {
            float delta = cur - last[0];
            last[0] = cur;
            if (delta > 0f) { self.healing += delta; return; }
            if (delta >= 0f) return;
            float hit = -delta;
            last[1] = hit;
            other.hits++;
            other.damage += hit;
            if (cur <= 0f) return;   // a killing blow is clamped to the HP left: its real size comes with the "Got hit for" text
            other.maxHit = Mathf.Max(other.maxHit, hit);
            other.minHit = other.minHit < 0f ? hit : Mathf.Min(other.minHit, hit);
        }

        static void Frame(Vector3 a, Vector3 b)
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 mid = (a + b) * 0.5f;
            float d = Mathf.Max(0.3f, Vector3.Distance(a, b));
            Vector3 across = Vector3.Cross(Vector3.up, (b - a).normalized);
            if (across.sqrMagnitude < 1e-4f) across = Vector3.back;
            cam.transform.position = mid + across * (d * 1.6f) + Vector3.up * (d * 0.6f);
            cam.transform.LookAt(mid + Vector3.up * (d * 0.15f));
            cam.nearClipPlane = Mathf.Min(cam.nearClipPlane, 0.01f);
        }

        static void Equip(FighterIdentity who, WeaponDefinition def, WeaponQuality q)
        {
            if (who == null || def == null) return;
            var holder = who.GetComponent<WeaponHolder>();
            if (holder != null) holder.Equip(def, new WeaponRoll(q), null);
        }

        void OnGUI()
        {
            if (!Running) return;
            GUI.Label(new Rect(10, 10, 1200, 24), "Combat Laboratory, Mode B: " + Status);
            if (!_stopRequested && GUI.Button(new Rect(10, 36, 260, 24), "Stop after this fight (keeps the results)")) _stopRequested = true;
            if (_stopRequested) GUI.Label(new Rect(10, 36, 600, 24), "Stopping after this fight; the finished fights will be reported.");
        }
    }
}

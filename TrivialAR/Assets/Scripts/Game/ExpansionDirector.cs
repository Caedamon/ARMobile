// File: Assets/Scripts/Game/ExpansionDirector.cs
using System.Collections.Generic;
using Core;
using Fighters;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Expansion Arena: keeps the enemies coming. Put on the arena root by the GameController (so it goes when the arena goes).
    ///
    /// WAVES and PULSES. A wave is the whole enemy budget of one stage of the fight (ExpansionSettings.waveSizes ordinary enemies, plus a
    /// champion as its last enemy when waveChampion is on). A pulse is one spawn set within a wave: the first pulse of a wave is
    /// openingPulseMin..Max enemies, every later one pulseMin..pulseMax. A later pulse is due only when pulseTriggerAlive living enemies or fewer
    /// are left: then a countdown of pulseCountdown seconds runs (shown on the HUD) and the pulse comes when it ends. A due pulse is cut down so
    /// there are never more than maxOnField enemies at once; the rest stays in the wave. Every enemy of one pulse is the same unit (model);
    /// tier and level may differ. When a wave is spent and its last enemy is down, there is a break of waveBreak seconds, then the next wave.
    ///
    /// Battle types: Waves = waveSizes.Length waves, then (finalBoss) one more wave with the boss and finalBossEscorts; won when the last one
    /// is cleared (AllWavesCleared). Endless and Endurance = the same waves for ever, the last size repeating, no boss. Extermination = one
    /// budget of exterminationTarget (the champion is the last of it), spawned in pulses; a vanished enemy is put back in the budget.
    ///
    /// The enemy population is counted in four kinds, so overlapping requests can never go over the maximum:
    ///   pending   - requested, not spawned yet (a pulse comes out a little at a time),
    ///   arriving  - spawned and still dropping out of the portal,
    ///   fighting  - landed and alive,
    ///   defeated  - dead; each enemy is counted ONCE (then taken off the arena's Foes list).
    /// Enemies that disappear without dying (cleaned up) are counted as removed, never as defeated, and go back into the wave's budget.
    /// Ordinary enemies are at least minLevelsBelow levels under the strongest hero; the champion is at the hero's level or up to
    /// bossLevelsAbove over it; the final boss is finalBossLevelsAbove over it. The GameController decides when the battle ends and calls Stop.
    /// </summary>
    public sealed class ExpansionDirector : MonoBehaviour
    {
        enum SpawnKind { Ordinary, Champion, Boss }

        /// <summary>Shared by every spawn of one pulse: the unit (model) is picked by the first one and used by the rest.</summary>
        sealed class PulseUnit { public string modelId; }

        struct PendingSpawn { public float due; public SpawnKind kind; public PulseUnit unit; }

        const int MaxFailedSpawns = 10;   // in a row: past this a failed spawn is dropped instead of put back (a broken catalog must not stall the battle)

        ArenaFighterSpawner _arena;
        ExpansionSettings _s;
        FighterCatalog _catalog;
        ExpansionEncounterType _type;
        System.Random _rng;
        int _heroLevel;

        readonly List<PendingSpawn> _pending = new List<PendingSpawn>();   // requested spawns, in due order
        readonly HashSet<FighterIdentity> _counted = new HashSet<FighterIdentity>();
        readonly HashSet<FighterIdentity> _specials = new HashSet<FighterIdentity>();   // Loot1: the champions and the boss (they always drop)
        readonly List<FighterData> _defeatedData = new List<FighterData>();
        readonly List<FighterIdentity> _scratch = new List<FighterIdentity>();
        float _started, _lastDue;
        bool _began, _stopped;
        int _nextLane, _failStreak;

        // the current wave
        int _wave;                    // 1-based; in Waves the boss wave is WaveCount + 1
        int _ordinaryLeft;            // ordinary enemies of this wave not requested yet
        bool _specialLeft;            // the champion (or the boss) of this wave not requested yet
        SpawnKind _specialKind;
        bool _openingSent;            // the wave's first pulse has been requested
        float _countdownEndsAt = -1f; // Carl: the "New enemies in 5, 4, 3..." countdown runs out here (-1 = no countdown running)
        bool _inBreak;
        float _breakEndsAt;
        bool _allCleared;

        public int Spawned { get; private set; }
        public int Defeated { get; private set; }
        public int Removed { get; private set; }
        public int Pending { get { return _pending.Count; } }
        public int Arriving { get; private set; }
        public int Fighting { get; private set; }
        public int Population { get { return Pending + Arriving + Fighting; } }
        public int Escalation { get { return _s == null || _s.escalateEveryKills <= 0 ? 0 : Mathf.Min(_s.maxEscalation, Defeated / _s.escalateEveryKills); } }
        public float Elapsed { get { return _began ? Time.time - _started : 0f; } }
        public bool Stopped { get { return _stopped; } }
        /// <summary>Every enemy defeated so far (for XP).</summary>
        public IList<FighterData> DefeatedData { get { return _defeatedData; } }

        /// <summary>The wave being fought (1-based). During a break, the wave just cleared. In Waves the boss wave is TotalWaves + 1.</summary>
        public int CurrentWave { get { return _wave; } }
        /// <summary>Waves: the numbered waves (the boss wave comes on top). 0 in the other battle types (they have no last wave).</summary>
        public int TotalWaves { get { return _type == ExpansionEncounterType.Waves && _s != null ? _s.WaveCount : 0; } }
        /// <summary>Waves: the wave being fought is the final boss wave.</summary>
        public bool IsFinalBossWave { get { return _type == ExpansionEncounterType.Waves && _s != null && _s.finalBoss && _wave > _s.WaveCount; } }
        /// <summary>A break between waves, and the wave after it is the final boss wave.</summary>
        public bool NextWaveIsFinalBoss { get { return _inBreak && _type == ExpansionEncounterType.Waves && _s != null && _s.finalBoss && _wave == _s.WaveCount; } }
        /// <summary>Between two waves (the last one cleared, the next not started).</summary>
        public bool InBreak { get { return _inBreak; } }
        /// <summary>Waves: every wave (and the boss wave) cleared: the battle is won. Extermination: the whole budget defeated.</summary>
        public bool AllWavesCleared { get { return _allCleared; } }
        /// <summary>Enemies of this wave not requested yet.</summary>
        public int Unspawned { get { return _ordinaryLeft + (_specialLeft ? 1 : 0); } }
        /// <summary>Enemies left in this wave: not spawned yet + about to spawn + alive (arriving or fighting). 0 during a break.</summary>
        public int EnemiesLeftInWave { get { return _inBreak || _allCleared ? 0 : Unspawned + Pending + Arriving + Fighting; } }

        /// <summary>
        /// Seconds left on the pulse countdown (it only runs once few enemies are left), or during a break until the
        /// next wave. -1 when nothing more is due in this wave (or the battle is over).
        /// </summary>
        public float SecondsToNextPulse
        {
            get
            {
                if (!_began || _stopped || _allCleared) return -1f;
                if (_inBreak) return Mathf.Max(0f, _breakEndsAt - Time.time);
                if (Unspawned == 0) return -1f;
                return _countdownEndsAt < 0f ? -1f : Mathf.Max(0f, _countdownEndsAt - Time.time);   // shown only while a countdown runs
            }
        }

        public void Begin(ArenaFighterSpawner arena, ExpansionSettings settings, FighterCatalog catalog, ExpansionEncounterType type, int heroLevel, System.Random rng)
        {
            _arena = arena;
            _s = settings != null ? settings : ExpansionSettings.Current;
            _catalog = catalog;
            _type = type;
            _heroLevel = Mathf.Max(1, heroLevel);
            _rng = rng ?? new System.Random();
            _started = Time.time;
            _lastDue = Time.time;
            _began = true;
            _stopped = false;
            _allCleared = false;
            _failStreak = 0;
            _nextLane = _rng.Next(0, 5);
            StartWave(1);
        }

        /// <summary>The battle is over: nothing more is requested or spawned, and the pending requests are dropped.</summary>
        public void Stop()
        {
            _stopped = true;
            _pending.Clear();
            Combat.Projectile.ClearAll();   // nothing still in the air lands after the result
        }

        /// <summary>Victory or extraction: the enemies still standing stop fighting (so nobody falls after the result is decided).</summary>
        public void StandDownEnemies()
        {
            if (_arena == null || _arena.Foes == null) return;
            foreach (var f in _arena.Foes)
            {
                if (f == null) continue;
                var brain = f.GetComponent<Combat.FighterBrain>();
                if (brain != null) brain.enabled = false;
                var ai = f.GetComponent<Combat.MeleeAI>();
                if (ai != null) ai.enabled = false;
                var anim = f.GetComponent<Animator>();
                if (anim != null) anim.speed = 1f;
            }
        }

        /// <summary>The living enemy nearest to a point (who "killed" a hero, for the grave).</summary>
        public FighterData NearestLivingEnemy(Vector3 world)
        {
            if (_arena == null) return null;
            _arena.LivingFoes(_scratch);
            FighterData best = null;
            float bestSq = float.MaxValue;
            foreach (var f in _scratch)
            {
                float sq = (f.transform.position - world).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = f.Data; }
            }
            return best;
        }

        void Update()
        {
            if (!_began || _arena == null) return;
            Tally();
            if (_stopped) return;
            SpawnDue();
            Plan();
        }

        // Counts the enemies, takes the dead (counted once) and the vanished off the Foes list. A vanished enemy goes back into the wave.
        void Tally()
        {
            var foes = _arena.Foes;
            if (foes == null) return;
            int arriving = 0, fighting = 0;
            bool changed = false;
            for (int i = foes.Count - 1; i >= 0; i--)
            {
                var f = foes[i];
                if (f == null)
                {
                    foes.RemoveAt(i);
                    Removed++;
                    if (!_stopped && !_allCleared && !_inBreak) _ordinaryLeft++;
                    changed = true;
                    continue;
                }
                var hp = f.GetComponent<Health>();
                if (hp == null || hp.IsDead)
                {
                    if (_counted.Add(f))
                    {
                        Defeated++;
                        if (f.Data != null) _defeatedData.Add(f.Data);
                        if (!_stopped) Economy.ExpansionLoot.OnEnemyDefeated(f.Data != null ? f.Data.tier : FighterTier.Normal, _specials.Contains(f), _rng);   // Loot1
                    }
                    foes.RemoveAt(i);
                    changed = true;
                    continue;
                }
                var brain = f.GetComponent<Combat.FighterBrain>();
                if (brain != null && brain.IsArriving) arriving++;
                else fighting++;
            }
            Arriving = arriving;
            Fighting = fighting;
            if (changed && !_stopped && foes.Count > 0) _arena.RefreshCombatAndHud();   // combat drops the fallen
        }

        // ------------------------------------------------------------------ waves
        void StartWave(int wave)
        {
            _wave = wave;
            _inBreak = false;
            _openingSent = false;
            _countdownEndsAt = -1f;
            if (_type == ExpansionEncounterType.Extermination)
            {
                int total = Mathf.Max(1, _s.exterminationTarget);
                _specialLeft = _s.waveChampion;
                _specialKind = SpawnKind.Champion;
                _ordinaryLeft = total - (_specialLeft ? 1 : 0);   // the champion is the last of the total
            }
            else if (IsFinalBossWave)
            {
                _ordinaryLeft = Mathf.Max(0, _s.finalBossEscorts);
                _specialLeft = true;
                _specialKind = SpawnKind.Boss;
            }
            else
            {
                _ordinaryLeft = _s.WaveSize(wave);
                _specialLeft = _s.waveChampion;
                _specialKind = SpawnKind.Champion;
            }
        }

        // The wave is spent and its last enemy is down: the battle is won (last wave) or a break comes before the next one.
        void WaveCleared()
        {
            bool last;
            if (_type == ExpansionEncounterType.Extermination) last = true;
            else if (_type == ExpansionEncounterType.Waves) last = IsFinalBossWave || (_wave >= _s.WaveCount && !_s.finalBoss);
            else last = false;   // Endless and Endurance go on for ever

            if (last) { _allCleared = true; return; }
            _inBreak = true;
            _breakEndsAt = Time.time + _s.waveBreak;
        }

        void Plan()
        {
            if (_allCleared) return;
            if (_inBreak)
            {
                if (Time.time >= _breakEndsAt) StartWave(_wave + 1);
                return;
            }
            int living = Arriving + Fighting;
            if (Unspawned == 0)
            {
                if (Pending == 0 && living == 0) WaveCleared();
                return;
            }
            if (Pending > 0) return;   // a pulse is still coming out
            if (!_openingSent) { _countdownEndsAt = -1f; RequestPulse(); return; }   // a wave opens at once
            // Carl: a later pulse only once no more than pulseTriggerAlive enemies stand; then a countdown (pulseCountdown), then the pulse
            if (living > _s.pulseTriggerAlive) { _countdownEndsAt = -1f; return; }
            if (_countdownEndsAt < 0f) { _countdownEndsAt = Time.time + Mathf.Max(0f, _s.pulseCountdown); return; }
            if (Time.time < _countdownEndsAt) return;
            _countdownEndsAt = -1f;
            RequestPulse();
        }

        // One pulse: opening size or later size, cut down to the room on the field and to what is left of the wave. The champion (or the
        // boss) is added as the last of the pulse that spends the wave's ordinary enemies, if there is room; otherwise it comes next pulse.
        // The boss wave's opening pulse is every escort plus the boss.
        void RequestPulse()
        {
            int room = Mathf.Max(0, _s.maxOnField - Population);
            if (room <= 0) return;

            int want;
            if (IsFinalBossWave && !_openingSent) want = _ordinaryLeft;
            else
            {
                int lo = Mathf.Max(1, _openingSent ? _s.pulseMin : _s.openingPulseMin);
                int hi = Mathf.Max(lo, _openingSent ? _s.pulseMax : _s.openingPulseMax);
                want = _rng.Next(lo, hi + 1);
            }
            int ordinaries = Mathf.Min(want, Mathf.Min(room, _ordinaryLeft));
            bool special = _specialLeft && _ordinaryLeft - ordinaries == 0 && ordinaries < room;
            if (ordinaries <= 0 && !special) return;

            _openingSent = true;
            var unit = new PulseUnit();
            float t = Mathf.Max(Time.time, _lastDue);
            for (int i = 0; i < ordinaries; i++)
            {
                _pending.Add(new PendingSpawn { due = t, kind = SpawnKind.Ordinary, unit = unit });
                t += _s.spawnStagger;
            }
            if (special)
            {
                _pending.Add(new PendingSpawn { due = t, kind = _specialKind, unit = unit });
                t += _s.spawnStagger;
                _specialLeft = false;
            }
            _ordinaryLeft -= ordinaries;
            _lastDue = t;
        }

        void SpawnDue()
        {
            bool any = false;
            while (_pending.Count > 0 && _pending[0].due <= Time.time)
            {
                var p = _pending[0];
                _pending.RemoveAt(0);
                if (SpawnOne(p)) { any = true; _failStreak = 0; continue; }
                // the model had no enemy prefab (or nothing could be rolled): put it back in the wave, the next pulse tries a new unit
                if (++_failStreak > MaxFailedSpawns) continue;
                if (p.kind == SpawnKind.Ordinary) _ordinaryLeft++;
                else { _specialLeft = true; _specialKind = p.kind; }
            }
            if (any) _arena.RefreshCombatAndHud();
        }

        // Ordinary enemy: at least minLevelsBelow under the strongest hero, up to levelSpread further down; escalation lifts it, never past
        // that cap. Champion: the hero's level plus 0..bossLevelsAbove. Boss: the hero's level plus finalBossLevelsAbove.
        int EnemyLevel(SpawnKind kind)
        {
            if (kind == SpawnKind.Boss) return _heroLevel + _s.finalBossLevelsAbove;
            if (kind == SpawnKind.Champion) return _heroLevel + _rng.Next(0, _s.bossLevelsAbove + 1);
            int cap = Mathf.Max(1, _heroLevel - _s.minLevelsBelow);
            int level = _heroLevel - _s.minLevelsBelow - _rng.Next(0, _s.levelSpread + 1) + Escalation;
            return Mathf.Clamp(level, 1, cap);
        }

        bool SpawnOne(PendingSpawn p)
        {
            if (_catalog == null) return false;
            bool champion = p.kind != SpawnKind.Ordinary;
            bool boss = p.kind == SpawnKind.Boss;
            int level = EnemyLevel(p.kind);
            FighterTier tierCap = champion ? _s.bossMaxTier : _s.maxEnemyTier;
            string model = p.unit != null ? p.unit.modelId : null;
            FighterData d = null;
            for (int tries = 0; tries < 12 && (d == null || d.tier > tierCap); tries++)   // re-roll above the quality cap (stats follow the quality)
                d = string.IsNullOrEmpty(model)
                    ? FighterGenerator.Generate(_catalog, FighterSide.Enemy, _rng, level)
                    : FighterGenerator.GenerateEnemyOf(_catalog, model, _rng, level);   // the rest of the pulse: the same unit
            if (d == null) return false;
            ProgressionRules.ScaleToLevel(d, level, _rng);
            if (boss) d.displayName += " (Boss)";
            else if (champion) d.displayName += " (Champion)";
            var id = _arena.SpawnReinforcement(d, NextSpawnPoint(), champion, boss ? _s.finalBossSize : 0f);
            if (id == null)
            {
                if (p.unit != null) p.unit.modelId = null;   // that unit cannot be spawned: the rest of the pulse picks another
                return false;
            }
            if (p.unit != null && string.IsNullOrEmpty(p.unit.modelId)) p.unit.modelId = d.modelId;
            if (champion) _specials.Add(id);
            var held = id.GetComponent<Weaponary.WeaponHolder>();
            Economy.ExpansionLoot.OnEnemySpawned(held != null ? held.Current : null);   // Loot1: a sighting of what it carries
            Spawned++;   // counted even if it dies before it lands
            return true;
        }

        // Spread along the enemy entry edge: five lanes; take the free lane furthest from the enemies already near the edge.
        Vector3 NextSpawnPoint()
        {
            const int Lanes = 5;
            float half = Mathf.Max(0.05f, _s.laneHalfWidth);
            _arena.LivingFoes(_scratch);
            int bestLane = _nextLane % Lanes;
            float bestGap = -1f;
            for (int k = 0; k < Lanes; k++)
            {
                int lane = (_nextLane + k) % Lanes;
                float z = -half + 2f * half * lane / (Lanes - 1);
                var p = new Vector3(_s.entryX, 0f, z);
                float gap = float.MaxValue;
                foreach (var f in _scratch)
                {
                    Vector3 l = _arena.transform.InverseTransformPoint(f.transform.position);
                    l.y = 0f;
                    gap = Mathf.Min(gap, (l - p).magnitude);
                }
                if (gap > bestGap + 1e-4f) { bestGap = gap; bestLane = lane; }
            }
            _nextLane = bestLane + 1;
            float bz = -half + 2f * half * bestLane / (Lanes - 1);
            return new Vector3(_s.entryX, 0f, bz);
        }
    }
}

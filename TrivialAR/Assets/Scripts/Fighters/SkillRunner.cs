using System.Collections.Generic;
using Combat;
using Core;
using UnityEngine;
using UnityEngine.Events;

namespace Fighters
{
    /// <summary>
    /// Runs a fighter's skills in a fight. Put on every spawned fighter by FighterIdentity (it may have no skills at all: then nothing happens).
    /// FighterBrain asks it for the numbers (damage, speed, dodge ...) and tells it what just happened (a hit, a dodge, a kill ...).
    /// Every skill keeps its own cooldown, use count and stacks, so a skill never goes off more often than its asset allows.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed partial class SkillRunner : MonoBehaviour
    {
        sealed class Slot
        {
            public SkillDefinition def;
            public float rankMul = 1f;    // 1 at rank 1; bigger at higher talent ranks (TalentRules)
            public float activeUntil;     // a timed bonus is running until this time
            public int stacks;
            public float nextReady;       // cooldown
            public int uses;
            public int counter;           // for 'every Nth'
            public bool consumeOnHit;
            public float lastPopup = -999f;
            public float nextPeriodic;
            public FighterBrain lastTarget;   // for stacks that start again on a new target
        }

        sealed class Dot
        {
            public SkillDefinition def;
            public float perSecond;
            public float until;
        }

        sealed class External
        {
            public SkillDefinition def;
            public float until;
            public float mul = 1f;        // the rank of the skill it came from
            public SkillRunner source;    // who put it on (a friend's War Cry is a buff, an enemy's chill is a debuff)
            public int stacks = 1;        // skills with Max Stacks above 1 stack on the fighter they are put on (Expose Weakness)
        }

        // 'armour' = the damage-taken share that is ordinary physical protection (armour penetration ignores part of it); 'taken' = general reduction.
        struct Mods { public float dealt, taken, armour, takenBlunt, takenSharp, atkSpeed, move, dodge, poise, stagger, regen, heal, pickup, profDmg, critTaken, summonDmg, summonAtk; }

        public static readonly List<SkillRunner> All = new List<SkillRunner>();

        readonly List<Slot> _slots = new List<Slot>();
        readonly List<External> _externals = new List<External>();
        readonly List<Dot> _dots = new List<Dot>();
        float _lastHitDamage;
        float _shield, _shieldUntil;       // temporary shield (Ice Armour)
        float _graceUntil;                 // 'Lingering Death': fights on at 1 health until this time
        FighterBrain _curTarget;
        int _hitsOnTarget;
        Health _hp;
        FighterBrain _brain;
        MeleeAI _ai;
        FighterIdentity _identity;
        bool _started;
        int _hitsLanded;
        float _lastAnyPopup = -999f;

        /// <summary>Product of the Passive max-health skills (1 = none). FighterIdentity applies it to the health.</summary>
        public float MaxHealthMul { get; private set; }

        /// <summary>True when one of this fighter's skills makes it immune to life steal (Mechanical Body, Fleshless).</summary>
        public bool LifeStealImmune
        {
            get { foreach (var s in _slots) if (s.def.lifeStealImmune) return true; return false; }
        }

        public bool HasSkills { get { return _slots.Count > 0; } }
        public int SkillCount { get { return _slots.Count; } }

        // ------------------------------------------------------------------ setup
        /// <summary>Adds (or refreshes) the runner and gives it the skills this fighter has: the archetype's innate ones, the ones it learned, or all of them while testing.</summary>
        public static SkillRunner Attach(GameObject fighter, ArchetypeDefinition archetype, FighterData data)
        {
            var r = fighter.GetComponent<SkillRunner>();
            if (r == null) r = fighter.AddComponent<SkillRunner>();
            r.Setup(archetype, data);
            return r;
        }

        /// <summary>Combat Laboratory (Mode B) only: return false to leave a skill out of a lab fighter. Null in the game; reset when Play mode starts.</summary>
        public static System.Func<FighterData, string, bool> LabSkillFilter;

        void Setup(ArchetypeDefinition archetype, FighterData data)
        {
            _hp = GetComponent<Health>();
            _brain = GetComponent<FighterBrain>();
            _ai = GetComponent<MeleeAI>();
            _identity = GetComponent<FighterIdentity>();
            _slots.Clear();
            _externals.Clear();
            _dots.Clear();
            _shield = _shieldUntil = _graceUntil = 0f;
            _curTarget = null; _hitsOnTarget = 0;
            _hitsLanded = 0;
            _started = false;
            Archetype = archetype;
            ResetExpansionState();

            if (archetype != null && archetype.skills != null)
            {
                foreach (var entry in archetype.skills)
                {
                    if (entry.skill == null) continue;
                    int rank = TalentRules.RankOf(data, entry);   // 0 = the fighter does not have this skill
                    if (rank <= 0 && !SkillRules.GiveEverySkillForTesting) continue;
                    if (LabSkillFilter != null && !LabSkillFilter(data, entry.skill.Id)) continue;   // Combat Laboratory only: a skill switched off for a test
                    bool dup = false;
                    foreach (var s in _slots) if (s.def.Id == entry.skill.Id) { dup = true; break; }
                    if (dup) continue;
                    var def = entry.skill;
                    float rankMul = TalentRules.RankMultiplier(Mathf.Max(1, rank));
                    if (rank >= TalentRules.MaxRank && def.HasTopRank) { def = TalentRules.TopRankVersion(def); rankMul = 1f; }   // rank 2 has its own numbers
                    _slots.Add(new Slot { def = def, rankMul = rankMul });
                }
            }

            float hpMul = 1f;
            foreach (var s in _slots)
                if (s.def.trigger == SkillTrigger.Passive && s.def.condition == SkillCondition.None && s.def.maxHealth != 0f) hpMul += s.def.maxHealth * s.rankMul;
            MaxHealthMul = Mathf.Max(0.3f, hpMul);

            if (_hp != null)
            {
                _hp.damageGuard = Guard;
                if (_hp.onDeath == null) _hp.onDeath = new UnityEvent();
                _hp.onDeath.RemoveListener(OnDied);   // 'somebody died nearby' skills of the others
                _hp.onDeath.AddListener(OnDied);
            }
        }

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        // ------------------------------------------------------------------ queries (the numbers the brain uses)
        float HealthFraction { get { return _hp != null && _hp.MaxHP > 0f ? _hp.CurrentHP / _hp.MaxHP : 1f; } }

        bool CondHolds(SkillDefinition d, FighterBrain target, bool selfOnly)
        {
            if (d.alsoTargetLiving && (selfOnly || target == null || !CreatureTags.IsLiving(target))) return false;
            switch (d.condition)
            {
                case SkillCondition.None: return true;
                case SkillCondition.SelfHealthBelow: return HealthFraction < d.conditionValue;
                case SkillCondition.AllyNearby: return AllyNear(d.conditionValue);
                case SkillCondition.TargetHealthBelow: return !selfOnly && target != null && target.HealthFraction < d.conditionValue;
                case SkillCondition.TargetUndead: return !selfOnly && target != null && CreatureTags.IsUndead(target);
                case SkillCondition.TargetTargetsOther: return !selfOnly && target != null && target.TargetAI != null && target.TargetAI != _ai;
                case SkillCondition.FirstHitOfBattle: return !selfOnly && _hitsLanded == 0;
                case SkillCondition.TargetLiving: return !selfOnly && target != null && CreatureTags.IsLiving(target);
                case SkillCondition.SelfUnarmed: return _brain != null && _brain.IsUnarmed;
                case SkillCondition.TargetModelMark:
                    return !selfOnly && target != null && !string.IsNullOrEmpty(d.conditionText) && !string.IsNullOrEmpty(target.ModelId)
                           && target.ModelId.IndexOf(d.conditionText, System.StringComparison.OrdinalIgnoreCase) >= 0;
                case SkillCondition.SelfBluntOrUnarmed: return _brain != null && _brain.AttackIsBlunt;
                case SkillCondition.TargetIsolated: return !selfOnly && target != null && IsIsolated(target, d.conditionValue > 0f ? d.conditionValue : 8f);
                case SkillCondition.FirstAttackOnTarget: return !selfOnly && target != null && (target != _curTarget || _hitsOnTarget == 0);
                case SkillCondition.SelfBetterProficiency: return !selfOnly && target != null && _brain != null && _brain.ProfLevelNow > target.ProfLevelNow;
                case SkillCondition.SelfWeaponCategory: return _brain != null && _brain.WeaponCategoryNow == d.weaponCategory;
                case SkillCondition.SelfRangedWeapon: return _brain != null && _brain.HoldsRangedWeapon;
                case SkillCondition.SelfMeleeWeapon: return _brain != null && !_brain.HoldsRangedWeapon;
                case SkillCondition.TargetCreature: return !selfOnly && target != null && CreatureTags.Has(target, d.creatureTags);
                case SkillCondition.TargetLarger: return !selfOnly && target != null && IsLarger(target, d.conditionValue);
                case SkillCondition.AttackerInFront: return !selfOnly && target != null && AttackerInFront(target, d.conditionValue);
            }
            return true;
        }

        bool AllyNear(float heights)
        {
            if (_ai == null) return false;
            float radius = Mathf.Max(0.1f, heights) * BodyHeight();
            foreach (var r in All)
            {
                if (r == null || r == this || !IsFriend(r) || r._hp == null || r._hp.IsDead) continue;
                Vector3 d = r.transform.position - transform.position; d.y = 0f;
                if (d.magnitude <= radius) return true;
            }
            return false;
        }

        float BodyHeight() { return _brain != null ? _brain.BodyHeight : 0.09f; }

        // True when the target has no living friend (of ITS side) within 'heights' body heights.
        bool IsIsolated(FighterBrain target, float heights)
        {
            var tai = target.AI;
            if (tai == null) return false;
            float radius = heights * BodyHeight();
            foreach (var r in All)
            {
                if (r == null || r._hp == null || r._hp.IsDead || r._ai == null || r._ai == tai || MeleeAI.IsHostile(tai, r._ai)) continue;
                Vector3 d = r.transform.position - target.transform.position; d.y = 0f;
                if (d.magnitude <= radius) return false;
            }
            return true;
        }

        int SameModelAllies()
        {
            if (_ai == null || _brain == null) return 0;
            string mine = _brain.ModelId;
            int n = 0;
            foreach (var r in All)
            {
                if (r == null || r == this || !IsFriend(r) || r._hp == null || r._hp.IsDead || r._brain == null) continue;
                if (r._brain.ModelId == mine) n++;
            }
            return n;
        }

        // Adds up everything that is on right now. Conditions that need a target are skipped when selfOnly.
        Mods Gather(bool selfOnly)
        {
            var m = new Mods();
            _regenGroups.Clear();
            float now = Time.time;
            FighterBrain tgt = selfOnly || _brain == null ? null : _brain.TargetBrain;   // the fighter I am fighting right now (for 'while fighting a living opponent below 25%')
            foreach (var s in _slots)
            {
                var d = s.def;
                float mult;
                if (d.trigger == SkillTrigger.Passive)
                {
                    if (!CondHolds(d, tgt, selfOnly)) continue;
                    mult = Scale(d) * s.rankMul;
                }
                else if (s.activeUntil > now && d.appliesTo == SkillTarget.Self) mult = Mathf.Max(1, s.stacks) * s.rankMul;
                else continue;
                if (mult <= 0f) continue;
                Add(ref m, d, mult);
            }
            for (int i = _externals.Count - 1; i >= 0; i--)
            {
                var e = _externals[i];
                if (e.until <= now) { _externals.RemoveAt(i); continue; }
                Add(ref m, e.def, e.mul * Mathf.Max(1, e.stacks));
            }
            foreach (var g in _regenGroups) m.regen += g.Value;   // grouped regeneration: only the strongest of each group counts
            return m;
        }

        readonly Dictionary<string, float> _regenGroups = new Dictionary<string, float>();

        void Add(ref Mods m, SkillDefinition d, float mult)
        {
            m.dealt += d.damageDealt * mult;
            if (d.damageTakenIsArmour) m.armour += d.damageTaken * mult; else m.taken += d.damageTaken * mult;
            m.summonDmg += d.summonDamage * mult;
            m.summonAtk += d.summonAttackSpeed * mult;
            m.atkSpeed += d.attackSpeed * mult;
            m.move += d.moveSpeed * mult;
            m.dodge += d.dodge * mult;
            m.poise += d.poise * mult;
            m.stagger += d.staggerReduction * mult;
            if (d.regenPerSecond != 0f && !string.IsNullOrEmpty(d.regenGroup))
            {
                float cur;
                float v = d.regenPerSecond * mult;
                if (!_regenGroups.TryGetValue(d.regenGroup, out cur) || v > cur) _regenGroups[d.regenGroup] = v;
            }
            else m.regen += d.regenPerSecond * mult;
            m.heal += d.healingTaken * mult;
            m.pickup += d.pickupSpeed * mult;
            m.takenBlunt += d.damageTakenBlunt * mult;
            m.takenSharp += d.damageTakenSharp * mult;
            m.profDmg += d.proficiencyDamage * mult;
            m.critTaken += d.critDamageTaken * mult;
        }

        float Scale(SkillDefinition d)
        {
            if (d.perAllySameModel)
            {
                int n = SameModelAllies();
                return d.maxCount > 0 ? Mathf.Min(n, d.maxCount) : n;
            }
            if (d.perMissingHealthStep <= 0f) return 1f;
            float missing = 1f - HealthFraction;
            return Mathf.Floor(missing / d.perMissingHealthStep + 1e-4f);
        }

        /// <summary>What this fighter takes from a hit of 'attacker' (blunt or sharp weapons can differ). attacker may be null.</summary>
        public float DamageTakenFactor(FighterBrain attacker)
        {
            if (!HasAny) return 1f;
            var m = Gather(true);
            float pen = 0f;
            if (attacker != null) { var ar = attacker.GetComponent<SkillRunner>(); if (ar != null) pen = ar.PendingArmourPen; }
            // Armour penetration only takes away physical protection (a reduction, so only negative armour numbers); never general reduction, shields or immunity.
            float armour = m.armour < 0f ? m.armour * (1f - Mathf.Clamp01(pen)) : m.armour;
            float t = m.taken + armour;
            if (attacker != null) t += attacker.AttackIsBlunt ? m.takenBlunt : m.takenSharp;
            if (attacker != null) t += AttackerConditionedTaken(attacker, pen);
            return Mathf.Max(0.2f, 1f + t);
        }
        public float ProfDamageFactor() { return HasAny ? Mathf.Max(0.5f, 1f + Gather(true).profDmg) : 1f; }
        public float PickupFactor() { return HasAny ? Mathf.Max(0.5f, 1f + Gather(true).pickup) : 1f; }
        public float CritTakenFactor() { return HasAny ? Mathf.Max(0.2f, 1f + Gather(true).critTaken) : 1f; }

        /// <summary>Extra crit chance and crit damage of this fighter against 'target' right now.</summary>
        public void CritNumbers(FighterBrain target, out float chance, out float add)
        {
            chance = 0f; add = 0f;
            float now = Time.time;
            foreach (var s in _slots)
            {
                var d = s.def;
                if (d.critChance == 0f && d.critDamage == 0f) continue;
                float mult;
                if (d.trigger == SkillTrigger.Passive) { if (!CondHolds(d, target, false)) continue; mult = Scale(d) * s.rankMul; }
                else if (s.activeUntil > now && d.appliesTo == SkillTarget.Self) mult = Mathf.Max(1, s.stacks) * s.rankMul;
                else continue;
                if (mult <= 0f) continue;
                chance += d.critChance * mult; add += d.critDamage * mult;
            }
        }

        /// <summary>How far this fighter finds 'candidate' when choosing whom to fight (1 = as far as it is; below 1 = preferred; above 1 = avoided).</summary>
        public float TargetScale(FighterBrain candidate)
        {
            float pref = 0f;
            foreach (var s in _slots)
                if (s.def.targetPreference != 0f && s.def.trigger == SkillTrigger.Passive && CondHolds(s.def, candidate, false)) pref += s.def.targetPreference;
            float aggro = 0f;
            var cr = candidate != null ? candidate.GetComponent<SkillRunner>() : null;
            if (cr != null) foreach (var s in cr._slots) if (s.def.drawsAggro != 0f && s.def.trigger == SkillTrigger.Passive) aggro += s.def.drawsAggro * s.rankMul;
            return Mathf.Clamp(1f + pref, 0.3f, 3f) * Mathf.Clamp(1f + aggro, 0.3f, 3f);
        }
        public float AttackSpeedFactor() { return HasAny ? Mathf.Max(0.4f, 1f + Gather(false).atkSpeed) : 1f; }
        public float MoveFactor() { return HasAny ? Mathf.Max(0.4f, 1f + Gather(false).move) : 1f; }
        public float DodgeAdd() { return HasAny ? Gather(true).dodge : 0f; }
        public float PoiseAdd() { return HasAny ? Gather(true).poise : 0f; }
        /// <summary>A passive skill makes this fighter impossible to flinch or interrupt (Unstoppable rank 2).</summary>
        public bool Unflinching() { foreach (var s in _slots) if (s.def.unflinching && s.def.trigger == SkillTrigger.Passive) return true; return false; }
        public float StaggerFactor() { return HasAny ? Mathf.Clamp(1f - Gather(true).stagger, 0.2f, 1.5f) : 1f; }

        bool HasAny { get { return _slots.Count > 0 || _externals.Count > 0; } }

        // ------------------------------------------------------------------ events (the brain tells us what happened)
        /// <summary>A hit of this fighter is about to land on target. Returns the damage multiplier for this hit.</summary>
        public float BeforeAttack(FighterBrain target)
        {
            if (target != _curTarget) { _curTarget = target; _hitsOnTarget = 0; }
            ClearPenetration(); _pendingStagger = 0f;
            if (!HasAny) return 1f;
            float now = Time.time;
            float add = 0f;
            foreach (var s in _slots)
            {
                var d = s.def;
                if (d.trigger == SkillTrigger.Passive)
                {
                    if (d.codexKnowledge)
                    {
                        float kb = CodexStageValue(d.codexStageDamage, target) * s.rankMul;   // Knowledge Is Power: per opponent, from the Codex
                        if (kb != 0f) { add += kb; if (d.showPopup) Popup(s); }
                        continue;
                    }
                    if ((d.damageDealt == 0f && d.armourPenetration <= 0f) || !CondHolds(d, target, false)) continue;
                    float mult = Scale(d);
                    if (mult <= 0f) continue;
                    add += d.damageDealt * mult * s.rankMul;
                    NotePenetration(d);
                    if (d.showPopup && d.condition != SkillCondition.None) Popup(s);
                }
                else if (d.trigger == SkillTrigger.OnAttack)
                {
                    if (!CondHolds(d, target, false)) continue;
                    if (d.everyNth > 0) { s.counter++; if (s.counter % d.everyNth != 0) continue; }   // counts every hit that fits, cooldown or not
                    if (!Ready(s, now)) continue;
                    if (d.chance < 1f && Random.value > d.chance) continue;
                    s.uses++;
                    s.nextReady = now + d.cooldown;
                    float bonus = d.damageSpread > 0f ? Random.Range(-d.damageSpread, d.damageDealt) : d.damageDealt;
                    add += bonus * s.rankMul;
                    NotePenetration(d);
                    _pendingStagger = Mathf.Max(_pendingStagger, d.staggerSeconds);
                    Note(d, "went off (this hit " + (bonus >= 0f ? "+" : "") + Mathf.RoundToInt(bonus * s.rankMul * 100f) + "%)");
                    PlaySkillSounds(s, target);
                    Popup(s);
                }
                else if (s.activeUntil > now && d.appliesTo == SkillTarget.Self)
                {
                    add += d.damageDealt * Mathf.Max(1, s.stacks) * s.rankMul;
                    NotePenetration(d);
                    if (d.endsAfterNextHit) s.consumeOnHit = true;
                }
            }
            foreach (var e in _externals) if (e.until > now) add += e.def.damageDealt * e.mul * Mathf.Max(1, e.stacks);
            return Mathf.Max(0.2f, 1f + add);
        }

        /// <summary>This fighter's hit landed (damage already applied). killed = the target died of it.</summary>
        public void AfterHit(FighterBrain target, bool killed, float damage)
        {
            _hitsLanded++;
            _curTarget = target; _hitsOnTarget++;
            _lastHitDamage = damage;
            LifeSteal(target, damage);
            if (_pendingStagger > 0f && target != null && !killed) target.ApplySkillStagger(_pendingStagger);
            _pendingStagger = 0f; ClearPenetration();
            if (damage > 0f && !_firstHitDone) { _firstHitDone = true; FireTrigger(SkillTrigger.FirstSuccessfulHit, target); }
            foreach (var s in _slots)
            {
                var d = s.def;
                if (d.trigger == SkillTrigger.OnHit)
                {
                    if (d.stacksResetOnNewTarget && s.lastTarget != target) { s.stacks = 0; s.activeUntil = 0f; }
                    s.lastTarget = target;
                    TryFire(s, target);
                }
                else if (d.trigger == SkillTrigger.OnKill && killed) TryFire(s, target);
            }
            foreach (var s in _slots)
                if (s.consumeOnHit) { s.consumeOnHit = false; s.activeUntil = 0f; s.stacks = 0; }
        }

        // Life steal: every skill with a life-steal number that fits the target gives back a share of the damage, unless the target is immune.
        void LifeSteal(FighterBrain target, float damage)
        {
            if (_hp == null || damage <= 0f) return;
            float share = 0f;
            float now = Time.time;
            foreach (var s in _slots)
            {
                var d = s.def;
                if (d.lifeSteal <= 0f) continue;
                bool on = d.trigger == SkillTrigger.Passive ? CondHolds(d, target, false) : (s.activeUntil > now && d.appliesTo == SkillTarget.Self);
                if (on) share += d.lifeSteal * s.rankMul;
            }
            if (share <= 0f) return;
            var tr = target != null ? target.GetComponent<SkillRunner>() : null;
            if (tr != null && tr.LifeStealImmune) return;
            HealSelf(damage * share);
        }

        float HealFactor(Mods m) { return Mathf.Max(0f, 1f + m.heal); }

        /// <summary>Stats overhaul, opt-in per skill: this fighter's Healing power x the skill's healingPowerShare (0 when off).</summary>
        internal float HealingPowerBonus(SkillDefinition d)
        {
            if (d == null || d.healingPowerShare <= 0f || !StatTuning.On) return 0f;
            var fs = FighterStats.Of(gameObject);
            return fs != null ? fs.Now.healingPower * d.healingPowerShare : 0f;
        }

        /// <summary>Healing from a skill: reduced (or stopped) by 'healingTaken' debuffs.</summary>
        void HealSelf(float amount)
        {
            if (_hp == null || amount <= 0f) return;
            _hp.Heal(amount * (HasAny ? HealFactor(Gather(true)) : 1f));
        }

        /// <summary>This fighter's swing missed (out of reach, or the target dodged).</summary>
        public void Missed()
        {
            foreach (var s in _slots)
                if (s.def.resetStacksOnMiss) { s.stacks = 0; s.activeUntil = 0f; }
        }

        public void Dodged()
        {
            foreach (var s in _slots) if (s.def.trigger == SkillTrigger.OnDodge) TryFire(s, null);
        }

        public void Damaged(FighterBrain attacker, float amount, bool crit)
        {
            foreach (var s in _slots)
            {
                if (s.def.trigger == SkillTrigger.OnDamaged) TryFire(s, attacker);
                else if (s.def.trigger == SkillTrigger.OnCritTaken && crit) TryFire(s, attacker);
            }

            // Reflection: a share of what hit me goes back to the attacker (it does not set off anything else, so it cannot ping-pong).
            if (attacker != null && amount > 0f)
            {
                float share = 0f;
                foreach (var s in _slots) if (s.def.reflect > 0f) share += s.def.reflect * s.rankMul;
                if (share > 0f)
                {
                    var ah = attacker.GetComponent<Health>();
                    if (ah != null && !ah.IsDead)
                    {
                        ah.TakeDamage(amount * share);
                        foreach (var s in _slots) if (s.def.reflect > 0f) { Note(s.def, "reflected " + (amount * share).ToString("0.0")); Popup(s); break; }
                    }
                }
            }
        }

        public void BattleStart()
        {
            _started = true;
            float now = Time.time;
            foreach (var s in _slots)
            {
                if (s.def.trigger == SkillTrigger.BattleStart) TryFire(s, null);
                if (s.def.trigger == SkillTrigger.Periodic) s.nextPeriodic = now + Mathf.Max(0.5f, s.def.triggerValue);
            }
        }

        /// <summary>Called by Health just before damage is applied. A FatalDamage skill can turn a killing blow into "left on 1 health".</summary>
        float Guard(float amount)
        {
            if (_hp == null) return amount;
            float now = Time.time;
            if (_immuneUntil > now) return 0f;   // explicit immunity: nothing gets through, not even to the shield
            if (_shield > 0f)
            {
                if (_shieldUntil > 0f && now >= _shieldUntil) _shield = 0f;
                else
                {
                    float soak = Mathf.Min(_shield, amount);
                    _shield -= soak; amount -= soak;
                    if (CombatTelemetry.Enabled && soak > 0f) CombatTelemetry.Event(gameObject, "ShieldAbsorb", soak);
                    if (amount <= 0f) return 0f;
                }
            }
            if (_graceUntil > now) return Mathf.Max(0f, Mathf.Min(amount, _hp.CurrentHP - 1f));   // Lingering Death: fights on at 1 health
            if (amount < _hp.CurrentHP) return amount;
            foreach (var s in _slots)
            {
                var d = s.def;
                if (d.trigger != SkillTrigger.FatalDamage || !Ready(s, now)) continue;
                if (d.chance < 1f && Random.value > d.chance) continue;
                Activate(s, null);
                if (d.fatalGraceSeconds > 0f) _graceUntil = now + d.fatalGraceSeconds;
                if (d.fatalLeavesHealth > 0f)
                {
                    // Recovers to a share of maximum health instead of hanging on at 1 (Reassemble).
                    float left = Mathf.Max(1f, _hp.MaxHP * d.fatalLeavesHealth);
                    if (_hp.CurrentHP < left) _hp.Heal(left - _hp.CurrentHP);
                    return Mathf.Max(0f, _hp.CurrentHP - left);
                }
                return Mathf.Max(0f, _hp.CurrentHP - 1f);
            }
            return amount;
        }

        void Update()
        {
            if (_hp == null || _hp.IsDead) { _dots.Clear(); StopSkillLoops(); return; }
            float now = Time.time;
            if (_graceUntil > 0f && now >= _graceUntil)
            {
                _graceUntil = 0f; _shield = 0f;
                _hp.TakeDamage(_hp.MaxHP * 10f);   // the borrowed time is up
                return;
            }
            TickDots();
            TickSkillAudio();   // loops follow their effects (and stop when there is no fight)
            if (!_started || _slots.Count == 0 && _externals.Count == 0) return;
            float frac = HealthFraction;
            foreach (var s in _slots)
            {
                var d = s.def;
                if (d.trigger == SkillTrigger.HealthBelow && frac <= d.triggerValue) TryFire(s, null);
                else if (d.trigger == SkillTrigger.Periodic && now >= s.nextPeriodic)
                {
                    s.nextPeriodic = now + Mathf.Max(0.5f, d.triggerValue);
                    TryFire(s, null);
                }
            }
            TickExpansion(frac);
            if (_hp.IsDead) return;
            var m = Gather(true);
            if (m.regen > 0f)
            {
                float hpWas = _hp.CurrentHP;
                _hp.Heal(_hp.MaxHP * m.regen * Time.deltaTime * HealFactor(m));
                if (CombatTelemetry.Enabled && _hp.CurrentHP > hpWas) CombatTelemetry.Event(gameObject, "Regen", _hp.CurrentHP - hpWas);
            }
            foreach (var s in _slots)
            {
                var d = s.def;
                if (d.selfDamagePerSecond <= 0f || s.activeUntil <= now) continue;
                if (d.selfDamageOnlyAtMaxStacks && s.stacks < d.maxStacks) continue;
                _hp.TakeDamage(_hp.MaxHP * d.selfDamagePerSecond * Time.deltaTime);
                if (_hp.IsDead) return;
            }
        }

        // ------------------------------------------------------------------ deaths nearby
        void OnDied()
        {
            var all = new List<SkillRunner>(All);
            foreach (var r in all) if (r != null && r != this && r.isActiveAndEnabled) r.NearbyDeath(this);
        }

        void NearbyDeath(SkillRunner dead)
        {
            if (_hp == null || _hp.IsDead) return;
            foreach (var s in _slots)
            {
                var d = s.def;
                if (d.trigger != SkillTrigger.OnNearbyDeath) continue;
                Vector3 v = dead.transform.position - transform.position; v.y = 0f;
                if (v.magnitude > Mathf.Max(0.1f, d.radiusHeights) * BodyHeight()) continue;
                TryFire(s, dead._brain);
            }
        }

        // Damage over time: a little every frame until it runs out (a FatalDamage skill still guards against it; it shows no numbers).
        void TickDots()
        {
            if (_dots.Count == 0) return;
            float now = Time.time, total = 0f;
            for (int i = _dots.Count - 1; i >= 0; i--)
            {
                if (_dots[i].until <= now) { _dots.RemoveAt(i); continue; }
                total += _dots[i].perSecond * Time.deltaTime;
            }
            if (total > 0f) _hp.TakeDamage(total);
        }

        void AddDot(SkillDefinition d, float perSecond, float seconds)
        {
            float until = Time.time + seconds;
            foreach (var x in _dots) if (x.def == d) { x.until = until; x.perSecond = Mathf.Max(x.perSecond, perSecond); return; }
            _dots.Add(new Dot { def = d, perSecond = perSecond, until = until });
        }

        // ------------------------------------------------------------------ going off
        static bool Ready(Slot s, float now)
        {
            return now >= s.nextReady && (s.def.maxUsesPerBattle <= 0 || s.uses < s.def.maxUsesPerBattle);
        }

        void TryFire(Slot s, FighterBrain target)
        {
            if (_hp != null && _hp.IsDead) return;   // dead fighters set nothing off
            var d = s.def;
            float now = Time.time;
            if (!IsAura(d) && !CondHolds(d, target, false)) return;
            if (d.everyNth > 0) { s.counter++; if (s.counter % d.everyNth != 0) return; }
            if (!Ready(s, now)) return;
            if (d.chance < 1f && Random.value > d.chance) return;
            Activate(s, target);
        }

        // Skills that hit a whole group: their condition (undead / living) is checked on each one who gets the bonus, not on the fighter's target.
        static bool IsAura(SkillDefinition d)
        {
            return (d.appliesTo == SkillTarget.Allies || d.appliesTo == SkillTarget.Enemies)
                   && (d.condition == SkillCondition.TargetUndead || d.condition == SkillCondition.TargetLiving);
        }

        static bool RecipientOk(SkillDefinition d, SkillRunner r)
        {
            if (!IsAura(d)) return true;
            return d.condition == SkillCondition.TargetUndead ? CreatureTags.IsUndead(r._brain) : CreatureTags.IsLiving(r._brain);
        }

        void Activate(Slot s, FighterBrain target)
        {
            var d = s.def;
            float now = Time.time;
            s.uses++;
            s.nextReady = now + d.cooldown;
            Note(d, "went off");

            // Heals and shields go to whoever the skill is for: itself (Self / Target skills, as before), or each friend it reaches (Allies, LowestHealthAlly).
            bool forFriends = d.appliesTo == SkillTarget.Allies || d.appliesTo == SkillTarget.LowestHealthAlly || d.trigger == SkillTrigger.AllyHealthBelow;
            if (!forFriends && d.appliesTo != SkillTarget.Enemies && d.appliesTo != SkillTarget.NearestEnemy)
            {
                if (d.healPercentMax > 0f && _hp != null) HealSelf((_hp.MaxHP * d.healPercentMax + HealingPowerBonus(d)) * s.rankMul);
                if (d.shieldPercentMax > 0f && _hp != null) AddShield(_hp.MaxHP * d.shieldPercentMax * s.rankMul, d.duration);
            }

            switch (d.appliesTo)
            {
                case SkillTarget.Self:
                    if (d.duration > 0f)
                    {
                        if (s.activeUntil <= now) s.stacks = 0;
                        s.stacks = Mathf.Min(Mathf.Max(1, d.maxStacks), s.stacks + 1);
                        s.activeUntil = now + d.duration;
                    }
                    break;
                case SkillTarget.Target:
                    if (target != null && d.duration > 0f)
                    {
                        var tr = target.GetComponent<SkillRunner>();
                        if (tr != null)
                        {
                            tr.AddExternal(d, d.duration, s.rankMul, this);
                            if (d.damageOverTime > 0f && _lastHitDamage > 0f) tr.AddDot(d, _lastHitDamage * d.damageOverTime * s.rankMul, d.duration);
                        }
                    }
                    break;
                case SkillTarget.Allies:
                case SkillTarget.Enemies:
                    {
                        bool foes = d.appliesTo == SkillTarget.Enemies;
                        float radius = Mathf.Max(0.1f, d.radiusHeights) * BodyHeight();
                        foreach (var r in new List<SkillRunner>(All))
                        {
                            if (r == null || r._hp == null || r._hp.IsDead) continue;
                            bool mine = r == this;
                            if (foes)
                            {
                                if (mine || !IsHostileTo(r)) continue;   // the hostility rules of the mode (free-for-all included)
                            }
                            else if (mine ? d.excludeSelf : !IsFriend(r)) continue;   // friends = not hostile; itself only when not excluded
                            if (!mine)
                            {
                                Vector3 dv = r.transform.position - transform.position; dv.y = 0f;
                                if (dv.magnitude > radius) continue;
                            }
                            if (!RecipientOk(d, r)) continue;
                            if (d.duration > 0f) r.AddExternal(d, d.duration, s.rankMul, this);
                            if (!foes) GiveFriend(r, d, s.rankMul);
                        }
                    }
                    break;
                case SkillTarget.LowestHealthAlly:
                    {
                        var r = target != null && d.trigger == SkillTrigger.AllyHealthBelow ? target.GetComponent<SkillRunner>() : LowestHealthFriend(d);
                        if (r != null)
                        {
                            if (d.duration > 0f) r.AddExternal(d, d.duration, s.rankMul, this);
                            GiveFriend(r, d, s.rankMul);
                        }
                    }
                    break;
                case SkillTarget.NearestEnemy:
                    {
                        var r = NearestHostile();
                        if (r != null && d.duration > 0f) r.AddExternal(d, d.duration, s.rankMul, this);
                        if (r != null) target = r._brain;
                    }
                    break;
            }
            ActivateExtras(s, target);
            PlaySkillSounds(s, target);
            Popup(s);
        }

        /// <summary>
        /// Puts a timed effect on this fighter that no skill of its own made (a shop scroll). It counts like any other buff: damage dealt / taken,
        /// health per second and so on are read from the definition. Putting the same definition on again only renews it.
        /// </summary>
        public void ApplyTimedEffect(SkillDefinition d, float seconds)
        {
            if (d == null) return;
            AddExternal(d, Mathf.Max(0.1f, seconds), 1f, null);
        }

        /// <summary>Takes a timed effect added with ApplyTimedEffect off again.</summary>
        public void RemoveTimedEffect(SkillDefinition d)
        {
            if (d == null) return;
            for (int i = _externals.Count - 1; i >= 0; i--)
                if (_externals[i].def == d) _externals.RemoveAt(i);
        }

        void AddExternal(SkillDefinition d, float seconds, float mul, SkillRunner source)
        {
            float until = Time.time + seconds;
            foreach (var e in _externals)
                if (e.def == d)
                {
                    e.until = until; e.mul = Mathf.Max(e.mul, mul); e.source = source;
                    if (d.maxStacks > 1) e.stacks = Mathf.Min(d.maxStacks, e.stacks + 1);   // stacking debuffs (Expose Weakness); others just refresh
                    return;
                }
            _externals.Add(new External { def = d, until = until, mul = mul, source = source, stacks = 1 });
        }

        // ------------------------------------------------------------------ what is on this fighter right now (for the icons next to the portrait)
        /// <summary>One icon in the status rows.</summary>
        public struct StatusInfo
        {
            public string name;
            public Sprite icon;
            public int stacks;        // 0 or 1 = no number
            public float remaining;   // seconds left
            public bool showTimer;    // false for things that are renewed all the time (auras, stacking skills)
        }

        static bool Harmful(SkillDefinition d, int stacks)
        {
            if (d.selfDamagePerSecond > 0f && (!d.selfDamageOnlyAtMaxStacks || stacks >= d.maxStacks)) return true;
            float good = d.damageDealt + d.attackSpeed + d.moveSpeed + d.dodge + d.poise + d.staggerReduction + d.regenPerSecond * 10f
                         - d.damageTaken + d.healingTaken + d.critChance + d.critDamage;
            return good < 0f;
        }

        static StatusInfo Info(SkillDefinition d, float remaining, int stacks, bool timer)
        {
            return new StatusInfo { name = d.displayName, icon = d.icon, stacks = stacks, remaining = remaining, showTimer = timer && remaining < 100f };
        }

        /// <summary>Fills the two lists with what is running on this fighter: buffs (good things) and debuffs (bad things, burning, slowed ...).</summary>
        public void GetStatuses(List<StatusInfo> buffs, List<StatusInfo> debuffs)
        {
            if (_hp == null || _hp.IsDead) return;
            float now = Time.time;
            foreach (var s in _slots)
            {
                var d = s.def;
                if (d.appliesTo != SkillTarget.Self) continue;

                // Passive skills that depend on the fighter's own state show while that state holds (Blood Rage, Frenzy, Inner Flame ...).
                // Always-on ones (Orcish Constitution) and ones that depend on whom it is fighting (they would flicker) do not.
                if (d.trigger == SkillTrigger.Passive)
                {
                    bool selfState = d.perMissingHealthStep > 0f || d.perAllySameModel
                                     || d.condition == SkillCondition.SelfHealthBelow || d.condition == SkillCondition.AllyNearby
                                     || d.condition == SkillCondition.FirstHitOfBattle;
                    if (!selfState) continue;
                    if (d.condition != SkillCondition.None && !CondHolds(d, null, d.condition != SkillCondition.FirstHitOfBattle)) continue;
                    float steps = Scale(d);
                    if (steps <= 0f) continue;
                    bool counts = d.perMissingHealthStep > 0f || d.perAllySameModel;
                    var pinfo = Info(d, 0f, counts ? Mathf.RoundToInt(steps) : 0, false);
                    if (Harmful(d, 0)) debuffs.Add(pinfo); else buffs.Add(pinfo);
                    continue;
                }

                if (s.activeUntil > now && d.duration > 0f)
                {
                    bool timer = d.trigger != SkillTrigger.Periodic;
                    var info = Info(d, s.activeUntil - now, s.stacks, timer);
                    if (Harmful(d, s.stacks)) debuffs.Add(info); else buffs.Add(info);
                }
                if (d.fatalGraceSeconds > 0f && _graceUntil > now) debuffs.Add(Info(d, _graceUntil - now, 0, true));   // borrowed time
                if (d.shieldPercentMax > 0f && _shield > 0f && (_shieldUntil <= 0f || _shieldUntil > now))
                    buffs.Add(Info(d, _shieldUntil > 0f ? _shieldUntil - now : 0f, 0, _shieldUntil > 0f));
            }
            foreach (var x in _dots) if (x.until > now) debuffs.Add(Info(x.def, x.until - now, 0, true));
            foreach (var e in _externals)
            {
                if (e.until <= now) continue;
                bool foe = e.source != null && e.source != this && _ai != null && e.source._ai != null && MeleeAI.IsHostile(_ai, e.source._ai);
                bool timer = e.def.trigger != SkillTrigger.Periodic;   // auras are renewed every second: no countdown
                var info = Info(e.def, e.until - now, e.stacks > 1 ? e.stacks : 0, timer);
                if (foe) debuffs.Add(info); else buffs.Add(info);
            }
        }

        void Note(SkillDefinition d, string what)
        {
            if (CombatTelemetry.Enabled) CombatTelemetry.Event(gameObject, "Skill:" + d.displayName);   // Combat Laboratory only: counts activations
            if (SkillRules.LogActivations) Debug.Log("[Skill] " + (_identity != null && _identity.Data != null ? _identity.Data.displayName : name) + ": " + d.displayName + " " + what, this);
        }

        // ------------------------------------------------------------------ feedback
        void Popup(Slot s)
        {
            var d = s.def;
            if (!d.showPopup || _silent) return;
            float now = Time.time;
            if (now - s.lastPopup < d.popupCooldown) return;
            if (now - _lastAnyPopup < SkillRules.PopupGapPerFighter) return;
            s.lastPopup = now; _lastAnyPopup = now;
            Color c = d.appliesTo == SkillTarget.Target ? new Color(0.85f, 0.55f, 1f)
                    : d.appliesTo == SkillTarget.Allies ? new Color(0.55f, 0.9f, 1f)
                    : new Color(1f, 0.86f, 0.35f);
            SkillPopup.Show(transform.position, BodyHeight(), d.PopupLabel, d.icon, c);
        }
    }
}

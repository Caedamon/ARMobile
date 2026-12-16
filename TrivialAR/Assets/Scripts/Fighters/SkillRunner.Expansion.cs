using System.Collections.Generic;
using Combat;
using Core;
using UnityEngine;

namespace Fighters
{
    /// <summary>
    /// The shared skill effects added for the new archetypes (Phase 0): friend / foe checks that follow the mode's hostility rules,
    /// one-off triggers (arena entry, first engagement, first attack, first successful hit), immunity, stagger, area damage, zones,
    /// temporary summons, ally heals and shields, attacker-dependent protection and the clean-up at the end of an encounter.
    /// Everything is neutral for a fighter whose skills do not use the new fields, so existing skills behave as before.
    /// </summary>
    public sealed partial class SkillRunner
    {
        /// <summary>The archetype this fighter was set up with (null for fighters without one).</summary>
        public ArchetypeDefinition Archetype { get; private set; }

        /// <summary>Armour penetration of the hit that is landing right now (set in BeforeAttack, cleared after the hit).</summary>
        public float PendingArmourPen { get; private set; }
        /// <summary>Stats overhaul: flat Armour penetration and "ignores Armour" of the hit landing now (same life as PendingArmourPen).</summary>
        public float PendingArmourPenFlat { get; private set; }
        public bool PendingIgnoresArmour { get; private set; }
        /// <summary>Stats overhaul: the same three for Magical Resistance.</summary>
        public float PendingResistancePen { get; private set; }
        public float PendingResistancePenFlat { get; private set; }
        public bool PendingIgnoresResistance { get; private set; }

        void NotePenetration(SkillDefinition d)
        {
            PendingArmourPen = Mathf.Max(PendingArmourPen, d.armourPenetration);
            PendingArmourPenFlat = Mathf.Max(PendingArmourPenFlat, d.armourPenetrationFlat);
            PendingIgnoresArmour = PendingIgnoresArmour || d.ignoresArmour;
            PendingResistancePen = Mathf.Max(PendingResistancePen, d.resistancePenetration);
            PendingResistancePenFlat = Mathf.Max(PendingResistancePenFlat, d.resistancePenetrationFlat);
            PendingIgnoresResistance = PendingIgnoresResistance || d.ignoresResistance;
        }

        /// <summary>Magic1: the six penetration values of one hit, kept by a projectile from launch to impact.</summary>
        public struct PenetrationSnapshot
        {
            public float armour, armourFlat, resistance, resistanceFlat;
            public bool ignoresArmour, ignoresResistance;
        }

        /// <summary>The penetration of the hit being prepared now (right after BeforeAttack).</summary>
        public PenetrationSnapshot CapturePenetration()
        {
            return new PenetrationSnapshot
            {
                armour = PendingArmourPen, armourFlat = PendingArmourPenFlat, ignoresArmour = PendingIgnoresArmour,
                resistance = PendingResistancePen, resistanceFlat = PendingResistancePenFlat, ignoresResistance = PendingIgnoresResistance,
            };
        }

        /// <summary>
        /// Puts a captured penetration back as the pending one and returns what was pending before, so the caller can restore it.
        /// Used by Projectile around the victim's IncomingDamageFactor: a shot lands with the penetration it was fired with, whatever
        /// its owner has done since (a newer attack or a miss clears or replaces the pending values).
        /// </summary>
        public PenetrationSnapshot SwapPenetration(PenetrationSnapshot p)
        {
            var before = CapturePenetration();
            PendingArmourPen = p.armour; PendingArmourPenFlat = p.armourFlat; PendingIgnoresArmour = p.ignoresArmour;
            PendingResistancePen = p.resistance; PendingResistancePenFlat = p.resistanceFlat; PendingIgnoresResistance = p.ignoresResistance;
            return before;
        }

        void ClearPenetration()
        {
            PendingArmourPen = 0f; PendingArmourPenFlat = 0f; PendingIgnoresArmour = false;
            PendingResistancePen = 0f; PendingResistancePenFlat = 0f; PendingIgnoresResistance = false;
        }

        float _pendingStagger;
        bool _firstHitDone, _entered, _engaged, _attacked, _firstHitTakenUsed, _silent;
        float _immuneUntil;

        sealed class Prop { public GameObject go; public float until; }
        readonly List<Prop> _props = new List<Prop>();

        void ResetExpansionState()
        {
            ClearPenetration(); _pendingStagger = 0f;
            _firstHitDone = _entered = _engaged = _attacked = _firstHitTakenUsed = _silent = false;
            _immuneUntil = 0f;
            _codex = null;
            _regenGroups.Clear();
            DestroyProps();
            ResetSkillSounds();
        }

        // ------------------------------------------------------------------ friend or foe (the mode's hostility rules, never team ids)
        /// <summary>Another fighter on this fighter's side in this mode (never itself; nobody is a friend in a free-for-all).</summary>
        bool IsFriend(SkillRunner r)
        {
            if (r == null || r == this || _ai == null || r._ai == null) return false;
            return !MeleeAI.IsHostile(_ai, r._ai);
        }

        bool IsHostileTo(SkillRunner r)
        {
            if (r == null || r == this || _ai == null || r._ai == null) return false;
            return MeleeAI.IsHostile(_ai, r._ai);
        }

        bool Alive(SkillRunner r) { return r != null && r._hp != null && !r._hp.IsDead && r.isActiveAndEnabled; }

        // ------------------------------------------------------------------ conditions
        // 'Larger': a large model against a normal one, otherwise taller by 'ratio' (default 1.25).
        bool IsLarger(FighterBrain t, float ratio)
        {
            if (t == null) return false;
            if (_brain != null && t.IsLargeModel && !_brain.IsLargeModel) return true;
            if (ratio <= 0f) ratio = 1.25f;
            return t.BodyHeight >= BodyHeight() * ratio;
        }

        // The attacker stands in front of this fighter (within 'deg' degrees, default 60) and this fighter carries a shield.
        bool AttackerInFront(FighterBrain attacker, float deg)
        {
            if (attacker == null || _brain == null || !_brain.HoldsShield) return false;
            if (deg <= 0f) deg = 60f;
            Vector3 to = attacker.transform.position - transform.position; to.y = 0f;
            Vector3 fwd = transform.forward; fwd.y = 0f;
            if (to.sqrMagnitude < 1e-8f || fwd.sqrMagnitude < 1e-8f) return true;
            return Vector3.Angle(fwd, to) <= deg;
        }

        static bool IsAttackerCondition(SkillCondition c)
        {
            switch (c)
            {
                case SkillCondition.TargetHealthBelow:
                case SkillCondition.TargetUndead:
                case SkillCondition.TargetLiving:
                case SkillCondition.TargetModelMark:
                case SkillCondition.TargetIsolated:
                case SkillCondition.TargetCreature:
                case SkillCondition.TargetLarger:
                case SkillCondition.AttackerInFront:
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Protection that depends on who is hitting (barn-door shield against attacks from the front, Thick Hide against larger foes ...)
        /// plus the one-off 'first hit taken' reduction. Negative = less damage. Armour parts are reduced by the attacker's penetration.
        /// </summary>
        float AttackerConditionedTaken(FighterBrain attacker, float pen)
        {
            float t = 0f, firstHit = 0f;
            foreach (var s in _slots)
            {
                var d = s.def;
                if (d.trigger != SkillTrigger.Passive) continue;
                if (d.codexKnowledge) { t += CodexStageValue(d.codexStageTaken, attacker) * s.rankMul; continue; }   // Knowledge Is Power
                if (d.firstHitTakenReduction > 0f && (d.condition == SkillCondition.None || CondHolds(d, attacker, false)))
                    firstHit = Mathf.Max(firstHit, d.firstHitTakenReduction);
                if (d.damageTaken == 0f || !IsAttackerCondition(d.condition) || !CondHolds(d, attacker, false)) continue;
                float v = d.damageTaken * Scale(d) * s.rankMul;
                if (d.damageTakenIsArmour && v < 0f) v *= 1f - Mathf.Clamp01(pen);
                t += v;
            }
            if (firstHit > 0f && !_firstHitTakenUsed) { _firstHitTakenUsed = true; t -= firstHit; }
            return t;
        }

        // ------------------------------------------------------------------ heals and shields
        void AddShield(float amount, float duration)
        {
            if (amount <= 0f) return;
            _shield += amount;
            _shieldUntil = duration > 0f ? Time.time + duration : 0f;
        }

        /// <summary>A heal or shield from a skill reaches a friend (or the caster itself): sized on THAT fighter's maximum health.</summary>
        void GiveFriend(SkillRunner r, SkillDefinition d, float mul)
        {
            if (!Alive(r)) return;
            if (d.healPercentMax > 0f) r.HealSelf((r._hp.MaxHP * d.healPercentMax + HealingPowerBonus(d)) * mul);   // the caster's Healing power, if the skill opts in
            if (d.shieldPercentMax > 0f) r.AddShield(r._hp.MaxHP * d.shieldPercentMax * mul, d.duration);
        }

        SkillRunner LowestHealthFriend(SkillDefinition d)
        {
            SkillRunner best = null;
            float bestFrac = 2f;
            float radius = Mathf.Max(0.1f, d.radiusHeights) * BodyHeight();
            foreach (var r in All)
            {
                if (!Alive(r)) continue;
                bool mine = r == this;
                if (mine ? d.excludeSelf : !IsFriend(r)) continue;
                if (!mine)
                {
                    Vector3 v = r.transform.position - transform.position; v.y = 0f;
                    if (v.magnitude > radius) continue;
                }
                float f = r.HealthFraction;
                if (f < bestFrac) { bestFrac = f; best = r; }
            }
            return best;
        }

        SkillRunner NearestHostile()
        {
            SkillRunner best = null;
            float bestSq = float.MaxValue;
            foreach (var r in All)
            {
                if (!Alive(r) || !IsHostileTo(r)) continue;
                float sq = (r.transform.position - transform.position).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = r; }
            }
            return best;
        }

        // ------------------------------------------------------------------ one-off triggers
        void FireTrigger(SkillTrigger t, FighterBrain target)
        {
            if (_hp != null && _hp.IsDead) return;
            foreach (var s in _slots) if (s.def.trigger == t) TryFire(s, target);
        }

        /// <summary>The fighter has finished arriving in the arena. Today this is the same moment as BattleStart (there is no separate release step).</summary>
        public void ArenaEntry()
        {
            if (_entered) return;
            _entered = true;
            FireTrigger(SkillTrigger.ArenaEntry, null);
        }

        /// <summary>A hostile fighter is within this fighter's effective attack range for the first time this encounter.</summary>
        public void FirstEngagement(FighterBrain target)
        {
            if (_engaged) return;
            _engaged = true;
            FireTrigger(SkillTrigger.FirstEngagement, target);
        }

        /// <summary>This fighter starts its first attack of the encounter.</summary>
        public void FirstAttack(FighterBrain target)
        {
            if (_attacked) return;
            _attacked = true;
            FireTrigger(SkillTrigger.FirstAttack, target);
        }

        /// <summary>This fighter just blocked a hit with a shield.</summary>
        public void Blocked(FighterBrain attacker)
        {
            FireTrigger(SkillTrigger.OnBlock, attacker);
            if (_hp != null && _hp.IsDead) return;
            foreach (var s in _slots) if (s.def.trigger == SkillTrigger.OnDodge && s.def.alsoOnBlock) TryFire(s, null);   // Calculated Counter: a parry counts as a dodge
        }

        // ------------------------------------------------------------------ Codex knowledge (Lorekeeper: Knowledge Is Power)
        CodexProgress _codex;   // read once per encounter (the Codex only changes on the result screen)

        /// <summary>0 unknown, 1 discovered, 2 some lore, 3 lore complete, 4 fully researched: how well the player's Codex knows the archetype of 'other'.</summary>
        int CodexStageOf(FighterBrain other)
        {
            var r = other != null ? other.GetComponent<SkillRunner>() : null;
            var a = r != null ? r.Archetype : null;
            if (a == null) return 0;
            if (_codex == null) _codex = CodexStore.Load();
            var k = _codex.Get(a.Id);
            if (k == null || !k.discovered) return 0;
            if (CodexRewards.FullyResearched(k, a)) return 4;
            if (CodexRewards.LoreComplete(k, a)) return 3;
            return k.words != null && k.words.Count > 0 ? 2 : 1;
        }

        float CodexStageValue(float[] perStage, FighterBrain other)
        {
            if (perStage == null || perStage.Length == 0 || other == null) return 0f;
            int stage = Mathf.Min(CodexStageOf(other), perStage.Length - 1);   // stages do not add up: only the reached one counts
            return perStage[stage];
        }

        // ------------------------------------------------------------------ the extra effects of a skill that went off
        void ActivateExtras(Slot s, FighterBrain target)
        {
            var d = s.def;
            float now = Time.time;

            if (d.immunitySeconds > 0f) _immuneUntil = Mathf.Max(_immuneUntil, now + d.immunitySeconds * s.rankMul);
            if (d.repositionHeights > 0f && _brain != null) _brain.SkillReposition(target, d.repositionHeights);   // Jetpack Evasion

            float radius = Mathf.Max(0.1f, d.areaRadiusHeights) * BodyHeight();

            // Stagger: the target of the skill; area skills stagger everyone hostile they reach (handled below with the area damage).
            bool area = d.areaDamage > 0f;
            if (d.staggerSeconds > 0f && !area && d.trigger != SkillTrigger.OnAttack && target != null && target.AI != null && _ai != null && MeleeAI.IsHostile(_ai, target.AI))
                target.ApplySkillStagger(d.staggerSeconds);

            if (area)
            {
                foreach (var r in new List<SkillRunner>(All))
                {
                    if (!Alive(r) || !IsHostileTo(r)) continue;
                    Vector3 v = r.transform.position - transform.position; v.y = 0f;
                    if (v.magnitude > radius) continue;
                    DealSkillDamage(r, NormalAttackDamage(r._brain) * d.areaDamage * s.rankMul);
                    NoteSoundImpact(r);
                    if (d.staggerSeconds > 0f && Alive(r) && r._brain != null) r._brain.ApplySkillStagger(d.staggerSeconds);
                }
            }

            bool zone = d.areaDamagePerSecond > 0f && d.duration > 0f;
            if (zone) CombatZone.Create(this, d, radius, d.areaDamagePerSecond * s.rankMul, d.duration);   // the zone shows effectProp itself

            if (d.summonPrefab != null) CombatSummon.Create(this, d);

            if (d.effectProp != null && d.summonPrefab == null && !zone)
                AddProp(d.effectProp, d.duration > 0f ? d.duration : InstantPropSeconds);   // an instant skill (a heal) shows its prop briefly
        }

        // How long the prop of a skill without a duration (Emergency Rations: an instant heal) stays visible.
        const float InstantPropSeconds = 1.5f;

        void AddProp(GameObject prefab, float seconds)
        {
            var go = Instantiate(prefab, transform);
            go.transform.localPosition = prefab.transform.localPosition;
            go.transform.localRotation = prefab.transform.localRotation;
            foreach (var c in go.GetComponentsInChildren<Collider>()) c.enabled = false;   // a prop is never hit or picked up
            _props.Add(new Prop { go = go, until = seconds > 0f ? Time.time + seconds : float.MaxValue });
        }

        void TickProps()
        {
            float now = Time.time;
            for (int i = _props.Count - 1; i >= 0; i--)
                if (_props[i].go == null || _props[i].until <= now) { if (_props[i].go != null) Destroy(_props[i].go); _props.RemoveAt(i); }
        }

        void DestroyProps()
        {
            foreach (var p in _props) if (p.go != null) Destroy(p.go);
            _props.Clear();
        }

        // ------------------------------------------------------------------ every frame
        void TickExpansion(float frac)
        {
            TickProps();
            float now = Time.time;
            foreach (var s in _slots)
            {
                var d = s.def;
                if (d.trigger == SkillTrigger.EnemyInMelee)
                {
                    if (!Ready(s, now) || _brain == null) continue;
                    if (d.repositionHeights > 0f && !_brain.CanSkillReposition) continue;   // waits until the fighter is free to move (not mid-swing or staggered)
                    foreach (var r in All)
                    {
                        if (!Alive(r) || !IsHostileTo(r) || r._brain == null) continue;
                        if (_brain.MeleeRangeTo(r._brain)) { TryFire(s, r._brain); break; }
                    }
                }
                else if (d.trigger == SkillTrigger.AllyHealthBelow)
                {
                    if (!Ready(s, now)) continue;
                    float radius = Mathf.Max(0.1f, d.radiusHeights) * BodyHeight();
                    foreach (var r in All)
                    {
                        if (!Alive(r)) continue;
                        bool mine = r == this;
                        if (mine ? d.excludeSelf : !IsFriend(r)) continue;
                        if (r.HealthFraction > d.triggerValue) continue;
                        if (!mine)
                        {
                            Vector3 v = r.transform.position - transform.position; v.y = 0f;
                            if (v.magnitude > radius) continue;
                        }
                        TryFire(s, r._brain);
                        break;
                    }
                }
            }
        }

        // ------------------------------------------------------------------ damage that does not come from a swing
        /// <summary>Damage from a skill, zone or summon of this fighter: goes through the target's protection, shield, immunity and fatal-blow skills.</summary>
        internal void DealSkillDamage(SkillRunner target, float amount)
        {
            if (!Alive(target) || amount <= 0f) return;
            float dmg = amount * (target._brain != null ? target._brain.IncomingDamageFactor(_brain) : 1f);
            if (dmg <= 0f) return;
            float before = target._hp.CurrentHP;
            target._hp.TakeDamage(dmg);
            float dealt = Mathf.Max(0f, before - target._hp.CurrentHP);
            if (target._ai != null) BattleEvents.AnnounceDamage(target._ai, dealt);
            target.Damaged(_brain, dealt, false);
        }

        /// <summary>The damage of an ordinary swing of this fighter against 'target' (no move, crit or skill bonus).</summary>
        internal float NormalAttackDamage(FighterBrain target) { return _brain != null ? _brain.NormalAttackDamage(target) : 10f; }

        internal float SummonDamageFactor() { return HasAny ? Mathf.Max(0.2f, 1f + Gather(true).summonDmg) : 1f; }
        internal float SummonAttackSpeedFactor() { return HasAny ? Mathf.Max(0.4f, 1f + Gather(true).summonAtk) : 1f; }
        internal bool IsDeadNow { get { return _hp == null || _hp.IsDead || !isActiveAndEnabled; } }
        internal bool HostileTo(SkillRunner r) { return IsHostileTo(r); }
        internal bool AliveRunner(SkillRunner r) { return Alive(r); }
        internal float BodyHeightNow { get { return BodyHeight(); } }
        internal FighterBrain Brain { get { return _brain; } }

        // ------------------------------------------------------------------ end of an encounter
        /// <summary>
        /// Called once when a fight ends (GameController.EnterResult): BattleEnd skills go off quietly, then every timed effect, shield,
        /// immunity, zone, summon and prop is removed, so nothing carries over into the result screen or the next encounter.
        /// </summary>
        public static void EndEncounter()
        {
            var all = new List<SkillRunner>(All);
            foreach (var r in all)
            {
                if (r == null) continue;
                r._silent = true;
                r.FireTrigger(SkillTrigger.BattleEnd, null);
            }
            foreach (var r in all)
            {
                if (r == null) continue;
                r._externals.Clear();
                r._dots.Clear();
                r._shield = r._shieldUntil = 0f;
                r._immuneUntil = 0f;
                r._started = false;
                foreach (var s in r._slots) { s.activeUntil = 0f; s.stacks = 0; s.consumeOnHit = false; }
                r.DestroyProps();
                r.ResetSkillSounds();
            }
            CombatZone.ClearAll();
            CombatSummon.ClearAll();
            SkillAudio.StopAll();   // nothing of the fight is heard on the result screen
        }

        void OnDestroy()
        {
            DestroyProps();
            StopSkillLoops();
            CombatZone.ClearOwnedBy(this);
            CombatSummon.ClearOwnedBy(this);
        }
    }
}

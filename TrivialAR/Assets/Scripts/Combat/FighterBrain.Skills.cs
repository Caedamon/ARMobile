using Fighters;
using UnityEngine;

namespace Combat
{
    /// <summary>
    /// The link between the fight and the skills (SkillRunner, put on the fighter by FighterIdentity). Every value is neutral
    /// (x1 or +0) when the fighter has no skills, so a fighter without any fights exactly as before.
    /// </summary>
    public sealed partial class FighterBrain
    {
        SkillRunner _skillRunner;

        SkillRunner Skills
        {
            get
            {
                if (_skillRunner == null) _skillRunner = GetComponent<SkillRunner>();
                return _skillRunner;
            }
        }

        // What the skills (and the skill conditions of OTHER fighters) need to know about this one.
        public MeleeAI AI { get { return _ai; } }
        public MeleeAI TargetAI { get { return _target; } }
        public FighterBrain TargetBrain { get { return _targetBrain; } }
        /// <summary>No weapon in hand (claws, fists): what 'unarmed' skills look at.</summary>
        public bool AttackIsBlunt { get { return SkillTags.IsBlunt(HeldWeapon); } }
        public float ProfLevelNow
        {
            get
            {
                var d = Data();
                return d != null ? ProgressionRules.ProfLevel(d, ProgressionRules.StyleKey(HeldWeapon)) : 0f;
            }
        }
        public bool IsUnarmed { get { return ProgressionRules.StyleKey(HeldWeapon) == ProgressionRules.Unarmed; } }
        public float HealthFraction { get { return _hp != null && _hp.MaxHP > 0f ? _hp.CurrentHP / _hp.MaxHP : 1f; } }
        public string ModelId
        {
            get
            {
                if (_identity == null) _identity = GetComponent<FighterIdentity>();
                return _identity != null && _identity.Data != null ? _identity.Data.modelId : null;
            }
        }

        float SkillBeforeHit() { var s = Skills; return s != null ? s.BeforeAttack(_targetBrain) : 1f; }
        void SkillAfterHit(bool killed, float damage) { var s = Skills; if (s != null) s.AfterHit(_targetBrain, killed, damage); }
        void SkillMiss() { var s = Skills; if (s != null) s.Missed(); }
        void SkillDodged() { var s = Skills; if (s != null) s.Dodged(); }
        void SkillBattleStart() { var s = Skills; if (s != null) s.BattleStart(); }

        /// <summary>Called on the victim by the attacker, after the damage is applied.</summary>
        public void SkillDamaged(FighterBrain attacker, float amount, bool crit) { var s = Skills; if (s != null) s.Damaged(attacker, amount, crit); }

        /// <summary>Crit numbers from skills for the hit that is about to land on the current target.</summary>
        void SkillCrit(out float chance, out float add)
        {
            chance = 0f; add = 0f;
            var s = Skills;
            if (s != null) s.CritNumbers(_targetBrain, out chance, out add);
        }

        /// <summary>Crits against this fighter do more or less (Reinforced Chassis).</summary>
        public float SkillCritTakenFactor { get { var s = Skills; return s != null ? s.CritTakenFactor() : 1f; } }
        float SkillProfMul { get { var s = Skills; return s != null ? s.ProfDamageFactor() : 1f; } }
        float SkillPickupMul { get { var s = Skills; return s != null ? s.PickupFactor() : 1f; } }

        /// <summary>Whom to fight: how far 'u' seems (1 = as it is). Skills can prefer or avoid fighters.</summary>
        float SkillTargetScale(MeleeAI u)
        {
            var s = Skills;
            if (s == null || u == null) return 1f;
            return s.TargetScale(u.GetComponent<FighterBrain>());
        }

        float SkillTakenFactorFrom(FighterBrain attacker) { var s = Skills; return s != null ? s.DamageTakenFactor(attacker) : 1f; }
        float SkillAttackSpeedMul { get { var s = Skills; return s != null ? s.AttackSpeedFactor() : 1f; } }
        float SkillMoveMul { get { var s = Skills; return s != null ? s.MoveFactor() : 1f; } }
        float SkillDodgeAdd { get { var s = Skills; return s != null ? s.DodgeAdd() : 0f; } }
        float SkillPoiseAdd { get { var s = Skills; return s != null ? s.PoiseAdd() : 0f; } }
        bool SkillUnflinching { get { var s = Skills; return s != null && s.Unflinching(); } }
        float SkillStaggerMul { get { var s = Skills; return s != null ? s.StaggerFactor() : 1f; } }
    }
}

using Combat;
using UnityEngine;

namespace Fighters
{
    /// <summary>
    /// What a fighter's four stats (and class) turn into: the numbers on the Hero pages of the Book. One function, so the page can show
    /// what a point WOULD do before it is spent. Where the fights already have a formula it is used here (CombatTuning for dodge, speed
    /// and poise, StatRules for health, ArchetypeEffects.Compute for the class). The two that live inside CharacterStats (melee damage
    /// and crits) are copied below - keep them in step with CharacterStats.
    /// Base values only: the quality tier, the weapon and weapon proficiency come on top in the fight.
    /// </summary>
    public static class StatSheet
    {
        public struct Sheet
        {
            public int might, ego, education, insight;
            public float maxHealth;
            public float meleeDamage;      // 1 = 100%
            public float critChance;       // 0..1
            public float critDamage;       // multiplier on a crit
            public float attackSpeed;      // 1 = 100%
            public float movement;         // 1 = 100%
            public float dodge;            // 0..1
            public float poise;            // 0..1: chance to shrug off a flinch while attacking
            public float xpGain;           // 1 = 100%
            public float training;         // weapon proficiency gain, 1 = 100%
        }

        /// <param name="plus">extra points on might, ego, education, insight (what the player is trying out); may be null</param>
        public static Sheet Compute(FighterData d, ArchetypeDefinition archetype, CombatTuning tuning, int[] plus)
        {
            var t = tuning != null ? tuning : CombatTuning.Default();
            int pm = plus != null && plus.Length > 0 ? plus[0] : 0;
            int pe = plus != null && plus.Length > 1 ? plus[1] : 0;
            int pd = plus != null && plus.Length > 2 ? plus[2] : 0;
            int pi = plus != null && plus.Length > 3 ? plus[3] : 0;

            var s = new Sheet();
            s.might = d.might + pm;
            s.ego = d.ego + pe;
            s.education = d.education + pd;
            s.insight = d.insight + pi;

            var a = ArchetypeEffects.Compute(archetype, d.level);

            // health: the same formula as FighterIdentity (StatRules.MaxHP with the new might, times the class)
            s.maxHealth = (StatRules.HpBase + StatRules.HpPerMight * s.might + StatRules.HpPerLevel * (d.level - 1)) * a.HealthMul;

            // CharacterStats: 5% melee damage per MIGHT; crit 5% + 0.5% per (INSIGHT + LUCK); crit damage 1.5x + 1% per INSIGHT
            s.meleeDamage = (1f + 0.05f * Mathf.Max(0f, s.might)) * a.DamageMul;
            s.critChance = Mathf.Clamp01(0.05f + 0.005f * (Mathf.Max(0f, s.insight) + Mathf.Max(0f, d.luck)));
            s.critDamage = 1.5f + 0.01f * Mathf.Max(0f, s.insight);

            // FighterBrain: swing speed per INSIGHT above 5, dodge per INSIGHT, poise per EGO
            s.attackSpeed = Mathf.Max(0.3f, 1f + t.attackSpeedPerInsight * (s.insight - 5f)) * a.AttackSpeedMul;
            s.movement = a.MoveMul;
            s.dodge = Mathf.Clamp01(t.DodgeChance(s.insight) + a.DodgeAdd);
            s.poise = Mathf.Clamp01(s.ego * t.egoPoisePerPoint + a.PoiseAdd);

            // ProgressionRules: XP from a win and weapon training speed, both from EDUCATION
            s.xpGain = Mathf.Clamp(1f + 0.05f * (s.education - 5), 0.7f, 1.5f);
            s.training = Mathf.Clamp(1f + 0.06f * (s.education - 5), 0.7f, 1.5f);
            return s;
        }
    }
}

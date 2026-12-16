using Combat;
using UnityEngine;

namespace Fighters
{
    /// <summary>
    /// What a fighter's four stats (and class) turn into: the numbers on the Hero pages of the Book. One function, so the page can show
    /// what a point WOULD do before it is spent. Where the fights already have a formula it is used here (CombatTuning for dodge, speed
    /// and poise, StatRules for health, ArchetypeEffects.Compute for the class). The two that live inside CharacterStats (melee damage
    /// and crits) are copied below - keep them in step with CharacterStats.
    /// Base values plus the always-on skills (see AddSkills). The quality tier, the weapon, weapon proficiency and situational skills come on top in the fight.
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
            // stats overhaul: base + growth (FighterStats.Compute), the same numbers the fight uses
            public float physicalPower, magicalPower, healingPower, armour, resistance;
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

            // health: the same formula as FighterIdentity (base + the new might + growth, times the class where it still applies)
            s.maxHealth = GrowthRules.UnmodifiedMaxHP(d, archetype, s.might) * a.HealthMul;

            // With the new stats (StatTuning), points above 15 count half in the percentages below, and the ceilings apply. Unchanged when off.
            var st = StatTuning.Current;
            float em = StatTuning.Eff(s.might), ee = StatTuning.Eff(s.ego), ei = StatTuning.Eff(s.insight), el = StatTuning.Eff(d.luck);

            // CharacterStats: 5% melee damage per MIGHT; crit 5% + 0.5% per (INSIGHT + LUCK); crit damage 1.5x + 1% per INSIGHT
            s.meleeDamage = (1f + 0.05f * Mathf.Max(0f, em)) * a.DamageMul;
            s.critChance = StatTuning.Ceil(0.05f + 0.005f * (Mathf.Max(0f, ei) + Mathf.Max(0f, el)), st.critChanceCap);
            s.critDamage = 1.5f + 0.01f * Mathf.Max(0f, ei);
            if (StatTuning.On) s.critDamage = Mathf.Min(s.critDamage, st.critMultiplierCap);

            // FighterBrain: swing speed per INSIGHT above 5, dodge per INSIGHT, poise per EGO
            s.attackSpeed = Mathf.Max(0.3f, 1f + t.attackSpeedPerInsight * (ei - 5f)) * a.AttackSpeedMul;
            s.movement = a.MoveMul;
            s.dodge = StatTuning.Ceil(t.DodgeChance(ei) + a.DodgeAdd, st.dodgeCeiling);
            s.poise = StatTuning.Ceil(ee * t.egoPoisePerPoint + a.PoiseAdd, st.poiseCeiling);

            var fv = FighterStats.Compute(d, archetype);
            s.physicalPower = fv.physicalPower; s.magicalPower = fv.magicalPower; s.healingPower = fv.healingPower;
            s.armour = fv.armour; s.resistance = fv.resistance;

            // ProgressionRules: XP from a win and weapon training speed, both from EDUCATION
            s.xpGain = Mathf.Clamp(1f + 0.05f * (s.education - 5), 0.7f, 1.5f);
            s.training = Mathf.Clamp(1f + 0.06f * (s.education - 5), 0.7f, 1.5f);

            AddSkills(ref s, d, archetype);
            return s;
        }

        // The always-on skills (passive, no condition: Orcish Constitution, Shadow Step, Relentless Assault ...) are part of what the fighter IS,
        // so they are in the numbers. Skills that need a situation (below 30% health, against undead ...) are not: they show as icons in the fight.
        static void AddSkills(ref Sheet s, FighterData d, ArchetypeDefinition archetype)
        {
            if (archetype == null || archetype.skills == null) return;
            float hp = 0f, dmg = 0f, crit = 0f, atk = 0f, move = 0f, dodge = 0f, poise = 0f;
            foreach (var entry in archetype.skills)
            {
                var k = entry.skill;
                if (k == null || k.trigger != SkillTrigger.Passive || k.condition != SkillCondition.None || k.alsoTargetLiving) continue;
                if (k.perMissingHealthStep > 0f || k.perAllySameModel) continue;
                int rank = TalentRules.RankOf(d, entry);
                if (rank <= 0) continue;
                float m = TalentRules.RankMultiplier(rank);
                hp += k.maxHealth * m;
                dmg += k.damageDealt * m;
                crit += k.critChance * m;
                atk += k.attackSpeed * m;
                move += k.moveSpeed * m;
                dodge += k.dodge * m;
                poise += k.poise * m;
            }
            s.maxHealth *= Mathf.Max(0.3f, 1f + hp);
            s.meleeDamage *= Mathf.Max(0.2f, 1f + dmg);
            var st = StatTuning.Current;
            s.critChance = StatTuning.Ceil(s.critChance + crit, st.critChanceCap);
            s.attackSpeed *= Mathf.Max(0.4f, 1f + atk);
            if (StatTuning.On) s.attackSpeed = Mathf.Min(s.attackSpeed, st.attackSpeedCeiling);
            s.movement *= Mathf.Max(0.4f, 1f + move);
            s.dodge = StatTuning.Ceil(s.dodge + dodge, st.dodgeCeiling);
            s.poise = StatTuning.Ceil(s.poise + poise, st.poiseCeiling);
        }
    }
}

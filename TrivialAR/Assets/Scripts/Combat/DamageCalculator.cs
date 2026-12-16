using Characters;
using Fighters;
using UnityEngine;
using Weaponary;

namespace Combat
{
    public static class DamageCalculator
    {
        // Safe fetchers
        static CharacterStats StatsOf(GameObject go)
        {
            if (!go) return null;
            return go.GetComponent<CharacterStats>() ?? go.GetComponentInParent<CharacterStats>();
        }

        static WeaponDamage WeaponOf(GameObject go)
        {
            if (!go) return null;
            // prefer equipped weapon in children, else self
            var wd = go.GetComponentInChildren<WeaponDamage>();
            return wd ? wd : go.GetComponent<WeaponDamage>();
        }

        /// <summary>A physical hit. With the new stats on (StatTuning) it never crits here: the attacker rolls one crit for the whole hit.</summary>
        public static float ComputeMelee(GameObject attacker, GameObject target, float fallbackDamage)
        {
            return Compute(attacker, target, fallbackDamage, DamageKind.Physical, !StatTuning.On);
        }

        /// <summary>
        /// Raw damage of one hit, before the fighting style, skills and the target's defences.
        /// Old rules: weapon x (1 + 5% per MIGHT), crit rolled here.
        /// New stats (StatTuning on): HitMath.AttackBase, by the weapon scaling alternative in StatTuning (weapon part with quality and
        /// +5% per MIGHT or EDUCATION, combined with Physical or Magical power).
        /// </summary>
        public static float Compute(GameObject attacker, GameObject target, float fallbackDamage, DamageKind kind, bool rollCrit)
        {
            var atkStats = StatsOf(attacker);
            var wpn = WeaponOf(attacker);

            // Base damage (weapon quality is already in it)
            float baseDmg = wpn ? wpn.GetBaseDamage() : Mathf.Max(1f, fallbackDamage);

            float scaled;
            float tWeapon = 0f, tQuality = 1f, tPower = 0f, tCoef = 0f, tProf = 0f;   // Combat Laboratory telemetry only
            if (StatTuning.On)
            {
                var t = StatTuning.Current;
                var fs = FighterStats.Of(attacker);
                int level = fs != null ? fs.Level : (atkStats ? atkStats.Level : 1);
                float attr = atkStats ? (kind == DamageKind.Magical ? atkStats.EDUCATION : atkStats.MIGHT) : 0f;
                float weapon = baseDmg * HitMath.WeaponScale(level, attr, t);

                // what HitMath needs besides the weapon part: the quality on its own, the weapon's style and proficiency with it
                var holder = attacker ? attacker.GetComponentInParent<WeaponHolder>() : null;
                var def = holder != null ? holder.Current : null;
                float quality = def != null ? WeaponQualityConfig.Current.DamageMultiplier(def, holder.MainRoll, holder.OffhandRoll) : 1f;
                string style = ProgressionRules.StyleKey(def);
                var id = attacker ? attacker.GetComponentInParent<FighterIdentity>() : null;
                float prof = id != null && id.Data != null ? ProgressionRules.ProfLevel(id.Data, style) : 0f;
                float power = fs != null ? fs.Now.Power(kind) : 0f;
                float coef = kind == DamageKind.Magical ? t.magicalCoefficient : t.physicalCoefficient;
                scaled = HitMath.AttackBase(weapon, quality, power, coef, style, prof, t);
                tWeapon = weapon; tQuality = quality; tPower = power; tCoef = coef; tProf = prof;
            }
            else
            {
                // Scale by MIGHT
                scaled = baseDmg * (atkStats ? atkStats.GetMeleeScale() : 1f);
            }

            // Weapons2 (Carl: "whole hit"): a hero with their archetype's own weapon in the Expansion Arena, once, on the whole attacker-side hit
            float tBase = scaled;
            scaled *= Weaponary.WeaponAffinity.DamageMul(attacker);

            // ±10% variance
            float variance = Random.Range(0.9f, 1.1f);
            float outDmg = scaled * variance;
            float tPreCrit = outDmg;

            // Crit (old rules only)
            if (rollCrit && atkStats)
            {
                float critP = atkStats.GetCritChance01();
                if (Random.value < critP)
                    outDmg *= atkStats.GetCritMultiplier();
            }

            if (CombatTelemetry.Enabled)   // records what was computed; changes nothing
                CombatTelemetry.LastWeapon = new CombatTelemetry.Weapon
                {
                    attacker = attacker, newStats = StatTuning.On, baseDamage = baseDmg, weaponPart = StatTuning.On ? tWeapon : tBase, quality = tQuality, power = tPower,
                    coefficient = tCoef, proficiency = tProf, attackBase = tBase, ownerMul = tBase > 0f ? scaled / tBase : 1f, variance = variance,
                    oldRulesCrit = tPreCrit > 0f ? outDmg / tPreCrit : 1f,
                };

            return Mathf.Max(1f, outDmg);
        }
    }
}
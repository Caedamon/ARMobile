using UnityEngine;

namespace Fighters
{
    /// <summary>How weapon quality and personal power combine (stats overhaul). Under test: none is final yet.</summary>
    public enum WeaponScaling
    {
        A_QualityOnWeapon = 0,      // q x W + c x P
        B_QualityOnSomePower = 1,   // q x W + c x P x (1 + share x (q - 1))
        C_PerWeaponClass = 2,       // q x W + c x classCoef x P x q^exponent
        D_Proficiency = 3,          // (q x W + c x P) x (1 + k x proficiency level)
        E_QualityOnAll = 4          // q x (W + c x P)
    }

    /// <summary>
    /// The one formula for the attack base of a hit (stats overhaul). Pure maths: no scene objects, so the game (DamageCalculator),
    /// the Growth Report and the Combat Laboratory all get the same number. Variance, crits, moveset, style, skills and defences come after.
    /// </summary>
    public static class HitMath
    {
        /// <param name="weaponPart">the weapon part with quality already in it (q x W), plus anything else that scales only the weapon (owner bonus, level, MIGHT/EDUCATION)</param>
        /// <param name="quality">the quality multiplier on its own (0.8 / 1 / 1.25 / 1.6)</param>
        /// <param name="power">Physical or Magical power, by the attack's damage kind</param>
        /// <param name="coefficient">the power coefficient for that kind</param>
        /// <param name="style">the proficiency key of the weapon (ProgressionRules.OneHand, TwoHand ...); used by C</param>
        /// <param name="profLevel">proficiency level with that style; used by D</param>
        public static float AttackBase(float weaponPart, float quality, float power, float coefficient, string style, float profLevel,
                                       WeaponScaling mode, StatTuning t = null)
        {
            if (t == null) t = StatTuning.Current;
            float q = Mathf.Max(0.01f, quality);
            float p = Mathf.Max(0f, power) * coefficient;
            float w = Mathf.Max(0f, weaponPart);
            switch (mode)
            {
                case WeaponScaling.B_QualityOnSomePower:
                    return w + p * Mathf.Max(0f, 1f + t.bPowerQualityShare * (q - 1f));
                case WeaponScaling.C_PerWeaponClass:
                    return w + p * ClassCoefficient(style, t) * Mathf.Pow(q, t.cQualityExponent);
                case WeaponScaling.D_Proficiency:
                    return (w + p) * (1f + t.dDamagePerProfLevel * Mathf.Max(0f, profLevel));
                case WeaponScaling.E_QualityOnAll:
                    return w + p * q;   // = q x (W + c x P), because the weapon part already carries q
                default:
                    return w + p;
            }
        }

        public static float AttackBase(float weaponPart, float quality, float power, float coefficient, string style, float profLevel, StatTuning t = null)
        {
            if (t == null) t = StatTuning.Current;
            return AttackBase(weaponPart, quality, power, coefficient, style, profLevel, StatTuning.LabScaling ?? t.weaponScaling, t);   // LabScaling: Combat Laboratory only
        }

        /// <summary>Alternative C: how much of personal power each kind of weapon carries.</summary>
        public static float ClassCoefficient(string style, StatTuning t = null)
        {
            if (t == null) t = StatTuning.Current;
            switch (style)
            {
                case ProgressionRules.Unarmed: return t.cUnarmed;
                case ProgressionRules.TwoHand: return t.cTwoHand;
                case ProgressionRules.Dual:    return t.cDual;
                case ProgressionRules.Shield:  return t.cShield;
                case ProgressionRules.Ranged:  return t.cRanged;
                case ProgressionRules.Magic:   return t.cMagic;
                default:                       return t.cOneHand;
            }
        }

        /// <summary>The weapon part before quality: W x (1 + level scale) x (1 + per-attribute bonus). Multiply by quality and the owner bonus.</summary>
        public static float WeaponScale(int level, float attribute, StatTuning t = null)
        {
            if (t == null) t = StatTuning.Current;
            return (1f + t.experimentalWeaponLevelScale * (Mathf.Max(1, level) - 1)) * (1f + t.weaponPerAttribute * StatTuning.Eff(Mathf.Max(0f, attribute)));
        }
    }
}

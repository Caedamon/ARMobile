using UnityEngine;

namespace Fighters
{
    /// <summary>
    /// The combat side of the stats overhaul (Phase 2): power, armour and resistance in damage, one crit roll, and the attribute
    /// rebalance above 15. Lives at Resources/StatTuning.asset (Tools > Kaiju > Stats > Set Up Stat Tuning); without it the defaults
    /// below are used. Everything here is off until "New Stats In Combat" is ticked: then the game fights exactly as before.
    /// </summary>
    [CreateAssetMenu(fileName = "StatTuning", menuName = "Kaiju/Stat Tuning")]
    public sealed class StatTuning : ScriptableObject
    {
        [Tooltip("The master switch. Ticked: max HP from archetype base + MIGHT + growth, power added to damage, armour and resistance, " +
                 "one crit roll, attributes above 15 at half value, the archetype Health/Damage modifiers replaced by base stats. " +
                 "Unticked: everything as before (growth is still saved).")]
        public bool newStatsInCombat = false;

        [Header("Damage = weapon part + power x coefficient")]
        [Tooltip("How much of Physical power each physical hit adds.")]
        public float physicalCoefficient = 1f;
        [Tooltip("How much of Magical power each magical hit adds.")]
        public float magicalCoefficient = 1f;
        [Header("Weapon scaling (E approved 14 Dec 2026; A-D kept for the Combat Laboratory)")]
        [Tooltip("How weapon quality and personal power combine. E (approved): (base weapon + power) x quality. A: quality on the weapon only. B: quality also on a share of power. C: per weapon class. D: proficiency on the whole hit. Only used when New Stats In Combat is on.")]
        public WeaponScaling weaponScaling = WeaponScaling.E_QualityOnAll;
        [Tooltip("B: how much of the quality bonus reaches power (0.5 = a Legendary adds 30% power, a Low weapon takes 10% off).")]
        public float bPowerQualityShare = 0.5f;
        [Tooltip("C: power x quality^this, times the weapon class coefficient below.")]
        public float cQualityExponent = 0.5f;
        [Tooltip("C: share of personal power each kind of weapon carries.")]
        public float cUnarmed = 0.8f, cOneHand = 1f, cShield = 0.9f, cTwoHand = 1.2f, cDual = 0.9f, cRanged = 1f, cMagic = 1f;
        [Tooltip("D: the whole hit grows this much per proficiency level with the weapon (on top of the usual proficiency bonus).")]
        public float dDamagePerProfLevel = 0.03f;

        [Tooltip("EXPERIMENTAL (lab only for now): the weapon part grows by this much per level above 1 (0.01 = +1% per level). 0 = off. Weapon scaling alternatives A-E are still being tested.")]
        public float experimentalWeaponLevelScale = 0f;
        [Tooltip("Immediate bonus of the weapon part per point of MIGHT (physical) or EDUCATION (magical). The old rule was 5% per MIGHT on the whole hit.")]
        public float weaponPerAttribute = 0.05f;

        [Header("Armour (physical damage only): two layers")]
        [Tooltip("Defence constant. Raw reduction = Armour / (K + Armour). 100 = 100 Armour gives 50%.")]
        public float defenceK = 100f;
        [Tooltip("CONFIRMED DESIGN, do not change in balancing: ordinary physical hits are reduced by at most this much by Armour. Anything above becomes Armour Bypass Protection.")]
        [Range(0f, 1f)] public float armourStandardCap = 0.5f;
        [Tooltip("EXPERIMENTAL (lab only): K grows by this much per level of the attacker. 0 = a fixed K (the default).")]
        public float experimentalKPerLevel = 0f;

        [Header("Magical Resistance (magical damage only): the same two layers as Armour")]
        [Tooltip("Defence constant for Resistance, independent of Armour. Raw reduction = Resistance / (K + Resistance).")]
        public float resistanceK = 100f;
        [Tooltip("CONFIRMED DESIGN, do not change in balancing: ordinary magical hits are reduced by at most this much by Resistance. Anything above becomes Resistance Bypass Protection.")]
        [Range(0f, 1f)] public float resistanceStandardCap = 0.5f;

        [Header("Magic (Magic1, 16 Dec 2026)")]
        [Tooltip("OFF (default) = the Standard Arena is all melee, as before: wands and staves are swung like any other weapon. " +
                 "ON = wands and staves cast Magical bolts in the Standard Arena too, with the Wand / Staff profiles of ExpansionSettings > Ranged Profiles " +
                 "(range, speed, damage multiplier). Bows, crossbows and guns stay melee there until ranged combat is done. The Expansion Arena casts either way.")]
        public bool magicInStandardArena = false;

        [Header("Crits (one roll per hit)")]
        [Range(0f, 1f)] public float critChanceCap = 0.5f;
        public float critMultiplierCap = 2f;

        [Header("Attributes above the soft cap count less (Expansion heroes can reach 30)")]
        public float softCap = 15f;
        [Range(0f, 1f)] public float aboveSoftCapRate = 0.5f;

        [Header("Hard ceilings")]
        [Range(0f, 1f)] public float dodgeCeiling = 0.60f;
        [Range(0f, 1f)] public float blockCeiling = 0.75f;
        [Range(0f, 1f)] public float poiseCeiling = 0.85f;
        public float attackSpeedCeiling = 2f;
        public float searchRadiusCeiling = 2f;

        static StatTuning _current;

        public static StatTuning Current
        {
            get
            {
                if (_current == null) _current = Resources.Load<StatTuning>("StatTuning");
                if (_current == null)
                {
                    _current = CreateInstance<StatTuning>();
                    _current.hideFlags = HideFlags.DontSave;
                }
                return _current;
            }
        }

        /// <summary>True when the new stats are used in combat.</summary>
        public static bool On { get { return LabOverride ?? Current.newStatsInCombat; } }

        /// <summary>
        /// Combat Laboratory Mode B only: forces the new stats on (or off) for one lab run without touching the asset. Never saved: it is
        /// cleared when the run ends and by every domain reload. Null = follow newStatsInCombat. The live game never sets it.
        /// </summary>
        public static bool? LabOverride;
        /// <summary>Combat Laboratory Mode B only (weapon scaling comparison): the alternative to use for one run. Never saved; null in the game.</summary>
        public static WeaponScaling? LabScaling;
        /// <summary>Combat Laboratory Mode B only: magic in the Standard Arena for one run. Never saved; null in the game.</summary>
        public static bool? LabStandardMagic;

        /// <summary>Do wands and staves cast in the Standard Arena right now (magicInStandardArena, or the lab's override)?</summary>
        public static bool StandardArenaMagic { get { return LabStandardMagic ?? Current.magicInStandardArena; } }

        /// <summary>The value an attribute counts as in the percentage formulas (dodge, block, poise, crit, speed). Unchanged when off.</summary>
        public static float Eff(float attribute)
        {
            var t = Current;
            if (!On || attribute <= t.softCap) return attribute;
            return t.softCap + (attribute - t.softCap) * t.aboveSoftCapRate;
        }

        static float K(float baseK, StatTuning t, int attackerLevel)
        {
            return Mathf.Max(1f, baseK + t.experimentalKPerLevel * (Mathf.Max(1, attackerLevel) - 1));
        }

        /// <summary>Armour (or Resistance) after penetration: (value - flat) x (1 - percentage), never below 0.</summary>
        public static float EffectiveArmour(float armour, float flatPen, float percentPen)
        {
            float a = (Mathf.Max(0f, armour) - Mathf.Max(0f, flatPen)) * (1f - Mathf.Clamp01(percentPen));
            return float.IsNaN(a) ? 0f : Mathf.Max(0f, a);
        }

        /// <summary>The theoretical reduction: effective Armour / (K + effective Armour).</summary>
        public static float RawArmourReduction(float effectiveArmour, int attackerLevel, StatTuning t = null)
        {
            if (t == null) t = Current;
            float a = Mathf.Max(0f, effectiveArmour);
            float k = K(t.defenceK, t, attackerLevel);
            return a / (k + a);
        }

        /// <summary>Ordinary physical hits: min(cap, raw).</summary>
        public static float StandardReduction(float raw, StatTuning t = null)
        {
            if (t == null) t = Current;
            return Mathf.Clamp(raw, 0f, t.armourStandardCap);
        }

        /// <summary>Armour-ignoring physical hits: max(0, raw - cap).</summary>
        public static float BypassProtection(float raw, StatTuning t = null)
        {
            if (t == null) t = Current;
            return Mathf.Max(0f, raw - t.armourStandardCap);
        }

        /// <summary>
        /// The damage multiplier from Armour for ONE physical hit: (1 - standard reduction) for an ordinary hit, or (1 - bypass protection)
        /// for a hit that ignores Armour. Never both. Ignoring Armour does not zero the Armour (that would erase bypass protection).
        /// </summary>
        public static float ArmourFactor(float armour, int attackerLevel, float percentPen, float flatPen, bool ignoresArmour, StatTuning t = null)
        {
            if (t == null) t = Current;
            float raw = RawArmourReduction(EffectiveArmour(armour, flatPen, percentPen), attackerLevel, t);
            return 1f - (ignoresArmour ? BypassProtection(raw, t) : StandardReduction(raw, t));
        }

        /// <summary>Raw magical reduction: effective Resistance / (resistance K + effective Resistance).</summary>
        public static float RawResistanceReduction(float effectiveResistance, int attackerLevel, StatTuning t = null)
        {
            if (t == null) t = Current;
            float r = Mathf.Max(0f, effectiveResistance);
            float k = K(t.resistanceK, t, attackerLevel);
            return r / (k + r);
        }

        /// <summary>
        /// The damage multiplier from Magical Resistance for ONE magical hit, mirroring Armour: (1 - min(cap, raw)) for an ordinary hit,
        /// (1 - max(0, raw - cap)) for a hit that ignores Resistance. Never both. Penetration lowers effective Resistance first.
        /// </summary>
        public static float ResistanceFactor(float resistance, int attackerLevel, float percentPen, float flatPen, bool ignoresResistance, StatTuning t = null)
        {
            if (t == null) t = Current;
            float raw = RawResistanceReduction(EffectiveArmour(resistance, flatPen, percentPen), attackerLevel, t);
            float cap = t.resistanceStandardCap;
            return 1f - (ignoresResistance ? Mathf.Max(0f, raw - cap) : Mathf.Clamp(raw, 0f, cap));
        }

        /// <summary>A probability with this ceiling when the new stats are on, else just 0..1.</summary>
        public static float Ceil(float chance, float ceiling)
        {
            return Mathf.Clamp(chance, 0f, On ? ceiling : 1f);
        }
    }
}

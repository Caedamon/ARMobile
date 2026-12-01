// File: Assets/Scripts/Weaponry/WeaponQualityConfig.cs
using System;
using UnityEngine;

namespace Weaponary
{
    /// <summary>
    /// Every number and look of the weapon qualities in one asset (Assets/Resources/WeaponQualityConfig.asset, made by
    /// Tools > Kaiju > Weapons > Set Up Weapon Quality): chance to spawn, damage and defence multipliers, colours and the effect prefab of each tier.
    /// Without the asset the built-in defaults below are used (no effects).
    /// </summary>
    [CreateAssetMenu(fileName = "WeaponQualityConfig", menuName = "Kaiju/Weapon Quality Config")]
    public sealed class WeaponQualityConfig : ScriptableObject
    {
        public const string ResourceName = "WeaponQualityConfig";

        [Serializable]
        public sealed class Tier
        {
            public string label = "Normal";
            [Tooltip("Short name on the Armoury selector.")]
            public string shortLabel = "Normal";
            [Tooltip("Colour on dark backgrounds and in the world.")]
            public Color colour = Color.white;
            [Tooltip("Colour of the name on the (light) Armoury page. Transparent = leave the page's own colour.")]
            public Color pageColour = Color.clear;
            [Tooltip("Relative chance to spawn with this quality.")]
            [Min(0f)] public float spawnWeight = 1f;
            [Tooltip("Damage multiplier of weapons. Reach is never changed by quality.")]
            [Min(0.01f)] public float damageMultiplier = 1f;
            [Tooltip("Multiplier of how much damage a shield takes away.")]
            [Min(0.01f)] public float defenceMultiplier = 1f;
            [Tooltip("Reusable effect prefab (a QualityAura). Empty = no effect.")]
            public GameObject auraPrefab;
            [Tooltip("How strong the effect is on the floor.")]
            [Range(0f, 2f)] public float groundIntensity = 1f;
            [Tooltip("How strong the effect is while a fighter holds the weapon (keep it low: it should not hide the fight).")]
            [Range(0f, 2f)] public float wieldedIntensity = 0.35f;
        }

        [Header("Tiers (order: Low, Normal, Magical, Legendary)")]
        public Tier[] tiers = DefaultTiers();

        [Header("Shields")]
        [Tooltip("A shield can never take away more than this share of a hit, whatever its quality.")]
        [Range(0.5f, 0.98f)] public float maxBlockReduction = 0.90f;

        [Header("Effects")]
        public bool effectsEnabled = true;
        [Tooltip("One knob for how strong all quality effects are: more particles, a little bigger. 1 = as built, 2 = about twice as many and 40% bigger. Works at once, no rebuild needed.")]
        [Range(0.5f, 4f)] public float effectStrength = 2f;
        [Tooltip("Writes a line to the Console for every piece that spawns with a quality, and says whether its effect was made (or why not).")]
        public bool debugLogs = false;

        [Header("Armoury")]
        [Tooltip("The damage bars of the Armoury are this many times longer than the strongest Normal weapon needs, so a Legendary one still fits. 1 = the old look.")]
        [Range(1f, 2f)] public float barHeadroom = 1.6f;

        // ------------------------------------------------------------------ access
        static WeaponQualityConfig _current;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _current = null; }

        /// <summary>The configured asset, or the built-in defaults.</summary>
        public static WeaponQualityConfig Current
        {
            get
            {
                if (_current == null)
                {
                    _current = Resources.Load<WeaponQualityConfig>(ResourceName);
                    if (_current == null)
                    {
                        _current = CreateInstance<WeaponQualityConfig>();
                        _current.hideFlags = HideFlags.HideAndDontSave;
                    }
                }
                return _current;
            }
        }

        public Tier Get(WeaponQuality q)
        {
            int i = (int)q;
            if (tiers == null || tiers.Length != 4) tiers = DefaultTiers();
            return tiers[Mathf.Clamp(i, 0, 3)];
        }

        public float DamageMul(WeaponQuality q) { return Get(q).damageMultiplier; }
        public float DefenceMul(WeaponQuality q) { return Get(q).defenceMultiplier; }
        public string Label(WeaponQuality q) { return Get(q).label; }
        public Color Colour(WeaponQuality q) { return Get(q).colour; }

        /// <summary>Rolls a quality by the spawn weights.</summary>
        public WeaponQuality RollQuality(System.Random rng)
        {
            float total = 0f;
            for (int i = 0; i < 4; i++) total += Mathf.Max(0f, Get((WeaponQuality)i).spawnWeight);
            if (total <= 0f) return WeaponQuality.Normal;
            double r = rng.NextDouble() * total;
            for (int i = 0; i < 4; i++)
            {
                r -= Mathf.Max(0f, Get((WeaponQuality)i).spawnWeight);
                if (r <= 0.0) return (WeaponQuality)i;
            }
            return WeaponQuality.Normal;
        }

        /// <summary>A new roll for one piece of equipment.</summary>
        public WeaponRoll Roll(System.Random rng)
        {
            var roll = new WeaponRoll(RollQuality(rng));
            RollAffixes(roll, rng);
            return roll;
        }

        // Hook for the magical properties of later: nothing is rolled yet.
        static void RollAffixes(WeaponRoll roll, System.Random rng) { }

        // ------------------------------------------------------------------ what a roll means
        /// <summary>What a piece of equipment is for (decides which number its quality changes).</summary>
        public static QualityRole RoleOfOffhand(WeaponDefinition def)
        {
            if (def == null || def.offhandVisualPrefab == null) return QualityRole.Utility;
            if (def.weaponClass == WeaponClass.OneHandAndShield || def.weaponClass == WeaponClass.ShieldOnly) return QualityRole.Defence;
            string n = def.offhandVisualPrefab.name.ToLowerInvariant();
            if (n.Contains("shield")) return QualityRole.Defence;
            if (n.Contains("book") || n.Contains("tome") || n.Contains("grimoire") || n.Contains("wand")) return QualityRole.Utility;
            return QualityRole.Damage;
        }

        /// <summary>
        /// The factor on a loadout's damage. The main weapon's damage follows the main roll; a second weapon in the left hand adds its own share
        /// (WeaponDefinition.offhandDamagePart) which follows the off-hand roll. Shields and books do not change damage.
        /// </summary>
        public float DamageMultiplier(WeaponDefinition def, WeaponRoll main, WeaponRoll off)
        {
            float mMain = DamageMul(WeaponRoll.QualityOf(main));
            if (def == null) return mMain;
            float total = Mathf.Max(1f, def.baseDamage);
            float offPart = Mathf.Clamp(def.offhandDamagePart, 0f, total);
            if (offPart <= 0f || RoleOfOffhand(def) != QualityRole.Damage) return mMain;
            float mOff = DamageMul(WeaponRoll.QualityOf(off));
            return ((total - offPart) * mMain + offPart * mOff) / total;
        }

        /// <summary>
        /// A shield's damage factor (1 = takes nothing away, 0.4 = a blocked hit does 40%) changed by its quality. Normal leaves it exactly as it is.
        /// </summary>
        public float ScaleShieldFactor(float factor, float defenceMul)
        {
            float reduction = Mathf.Clamp01(1f - factor);
            float scaled = reduction * Mathf.Max(0.01f, defenceMul);
            float ceiling = Mathf.Max(reduction, maxBlockReduction);
            return 1f - Mathf.Clamp(scaled, 0f, ceiling);
        }

        // ------------------------------------------------------------------ defaults
        public static Tier[] DefaultTiers()
        {
            return new[]
            {
                new Tier { label = "Low Quality", shortLabel = "Low", colour = new Color(0.65f, 0.65f, 0.65f), pageColour = new Color(0.42f, 0.42f, 0.42f),
                           spawnWeight = 20f, damageMultiplier = 0.80f, defenceMultiplier = 0.80f, groundIntensity = 0f, wieldedIntensity = 0f },
                new Tier { label = "Normal", shortLabel = "Normal", colour = Color.white, pageColour = Color.clear,
                           spawnWeight = 60f, damageMultiplier = 1.00f, defenceMultiplier = 1.00f, groundIntensity = 0f, wieldedIntensity = 0f },
                new Tier { label = "Magical", shortLabel = "Magical", colour = new Color(0.40f, 0.80f, 1.00f), pageColour = new Color(0.10f, 0.38f, 0.78f),
                           spawnWeight = 17f, damageMultiplier = 1.25f, defenceMultiplier = 1.25f, groundIntensity = 1f, wieldedIntensity = 0.35f },
                new Tier { label = "Legendary", shortLabel = "Legendary", colour = new Color(1.00f, 0.80f, 0.20f), pageColour = new Color(0.68f, 0.46f, 0.02f),
                           spawnWeight = 3f, damageMultiplier = 1.60f, defenceMultiplier = 1.60f, groundIntensity = 1f, wieldedIntensity = 0.4f },
            };
        }
    }
}

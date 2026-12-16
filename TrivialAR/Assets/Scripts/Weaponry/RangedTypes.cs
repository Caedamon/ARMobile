// File: Assets/Scripts/Weaponry/RangedTypes.cs
using System;
using UnityEngine;

namespace Weaponary
{
    /// <summary>What kind of damage a hit does. Melee hits are Physical. Saved as numbers: append only.</summary>
    public enum DamageKind { Physical = 0, Magical = 1 }

    /// <summary>
    /// How an attack reaches its target. Only Melee and Projectile exist today; the others are reserved so they can be added later
    /// without changing the FighterBrain again (an attack with a reserved kind falls back to Melee). Saved as numbers: append only.
    /// </summary>
    public enum AttackDelivery { Melee = 0, Projectile = 1, Hitscan = 2, Area = 3, Zone = 4, Beam = 5, Summon = 6 }

    /// <summary>
    /// How one weapon category fights at range in the Expansion Arena (ExpansionSettings.rangedProfiles). The Standard Arena never reads
    /// this: there every weapon keeps its melee behaviour. Distances and speeds are in ARENA-LOCAL units (fighters stand at x = -0.6 / +0.6
    /// in the Standard Arena, the Expansion zones at -0.2 / -0.5 / -0.8), so they follow the AR placement and scale.
    /// </summary>
    [Serializable]
    public sealed class RangedProfile
    {
        [Tooltip("The weapon category this applies to (Ranged = bows, crossbows, guns; Wand; Staff).")]
        public WeaponCategory category = WeaponCategory.Ranged;
        public DamageKind damageKind = DamageKind.Physical;
        [Tooltip("Projectile is the only one that works today. Melee = this category keeps fighting up close.")]
        public AttackDelivery delivery = AttackDelivery.Projectile;
        [Tooltip("The wielder shoots from this far away (arena-local units).")]
        [Min(0.05f)] public float effectiveRange = 1.0f;
        [Tooltip("Closer than this and a hero steps back inside their zone if they can (otherwise they shoot point-blank).")]
        [Min(0f)] public float minimumRange = 0.2f;
        [Tooltip("Arena-local units per second.")]
        [Min(0.1f)] public float projectileSpeed = 2.5f;
        [Tooltip("Seconds before a projectile that hit nothing disappears.")]
        [Min(0.1f)] public float maxLifetime = 2f;
        [Tooltip("Optional model for the projectile (pointed along +z). Empty = a small glowing ball made in code (gold for Physical, violet for Magical).")]
        public GameObject projectilePrefab;
        [Tooltip("Size of the ball made in code (arena-local units).")]
        [Min(0.005f)] public float fallbackSize = 0.03f;

        [Header("Shooting animation")]
        [Tooltip("The shoot / cast clip (Rig_Medium_CombatRanged). Empty = the weapon's own first attack clip.")]
        public AnimationClip shootClip;
        [Tooltip("Fraction of the clip at which the projectile leaves.")]
        [Range(0.05f, 0.95f)] public float releaseAt = 0.45f;
        [Tooltip("Fraction of the clip at which the wielder may act again.")]
        [Range(0.3f, 1f)] public float endAt = 0.9f;
        [Tooltip("Seconds between shots (random in this range).")]
        public Vector2 cooldownRange = new Vector2(0.6f, 1.0f);
        [Tooltip("Damage of one shot compared with a normal swing of the same weapon.")]
        [Min(0.1f)] public float damageMul = 1f;
        [Tooltip("Knockback on a hit, in model metres (melee moves use about 0.35).")]
        [Min(0f)] public float knockbackModelMeters = 0.1f;
        [Tooltip("Multiplies the victim's hit-stun time.")]
        [Min(0f)] public float stagger = 0.6f;
    }
}

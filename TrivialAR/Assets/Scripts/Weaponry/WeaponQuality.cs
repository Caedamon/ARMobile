// File: Assets/Scripts/Weaponry/WeaponQuality.cs
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Weaponary
{
    /// <summary>How good ONE spawned piece of equipment is. (Fighters have their own, separate tiers: FighterTier.)</summary>
    public enum WeaponQuality { Low = 0, Normal = 1, Magical = 2, Legendary = 3 }

    /// <summary>What a piece of equipment does, which decides which quality number applies to it.</summary>
    public enum QualityRole
    {
        Damage,     // weapons, wands, staves, fist weapons: quality scales damage (never reach)
        Defence,    // shields: quality scales how much damage they take away
        Utility     // books and the like: no number yet, only the look; room for spell power later
    }

    /// <summary>
    /// Room for magical properties (life steal, regeneration, elemental damage ...). NOTHING uses these yet: add a kind here, give it a meaning in
    /// the combat code, and roll it in WeaponQualityConfig.RollAffixes. Old saves and prefabs are not affected.
    /// </summary>
    public enum AffixKind { None = 0 }

    [Serializable]
    public struct WeaponAffix
    {
        public AffixKind kind;
        public float magnitude;
    }

    /// <summary>
    /// The quality (and, later, the magical properties) of ONE piece of equipment lying on the floor or held by a fighter. It belongs to that single
    /// instance: two copies of the same weapon definition can have different rolls, and the shared WeaponDefinition asset is never changed.
    /// </summary>
    [Serializable]
    public sealed class WeaponRoll
    {
        public WeaponQuality quality = WeaponQuality.Normal;
        public List<WeaponAffix> affixes = new List<WeaponAffix>();     // always empty for now

        public WeaponRoll() { }
        public WeaponRoll(WeaponQuality q) { quality = q; }

        public static WeaponQuality QualityOf(WeaponRoll r) { return r != null ? r.quality : WeaponQuality.Normal; }
    }
}

using Fighters;
using UnityEngine;

namespace Weaponary
{
    /// <summary>
    /// Weapons2: a hero fights better with their archetype's own weapon (WeaponDefinition.ownerArchetype), in the Expansion Arena only.
    /// The one place the bonus is worked out; DamageCalculator.Compute applies it to the weapon part of every hit (melee and ranged).
    /// </summary>
    public static class WeaponAffinity
    {
        /// <summary>The bonus as a fraction (0.25 = +25%), from ExpansionSettings > Owner Weapon Bonus.</summary>
        public static float Bonus
        {
            get { var s = ExpansionSettings.Current; return s != null ? Mathf.Max(0f, s.ownerWeaponBonus) : 0f; }
        }

        /// <summary>1, or 1 + Bonus when the weapon is this archetype's own and the fight is in the Expansion Arena.</summary>
        public static float DamageMul(string archetypeId, WeaponDefinition weapon)
        {
            if (!ArenaRules.IsExpansion || weapon == null || !weapon.IsOwnedBy(archetypeId)) return 1f;
            return 1f + Bonus;
        }

        /// <summary>The same for a spawned fighter: its archetype (FighterIdentity) and the weapon it holds (WeaponHolder).</summary>
        public static float DamageMul(GameObject fighter)
        {
            if (!ArenaRules.IsExpansion || fighter == null) return 1f;
            var id = fighter.GetComponentInParent<FighterIdentity>();
            var holder = fighter.GetComponentInParent<WeaponHolder>();
            if (id == null || holder == null) return 1f;
            return DamageMul(id.ArchetypeId, holder.Current);
        }
    }
}

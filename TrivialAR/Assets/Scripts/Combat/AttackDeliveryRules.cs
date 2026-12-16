// File: Assets/Scripts/Combat/AttackDeliveryRules.cs
using Fighters;
using Weaponary;

namespace Combat
{
    /// <summary>
    /// The seam between the FighterBrain and the ways an attack can reach its target. The brain asks here how the weapon in hand delivers
    /// its attacks; it never decides "melee" by itself. Today: Melee everywhere, and Projectile for the categories that have a ranged
    /// profile in ExpansionSettings, in the Expansion Arena; in the Standard Arena only the Magical ones (wands, staves), and only when
    /// StatTuning > Magic In Standard Arena is on (Magic1; off by default, so nothing changes there until it is ticked).
    /// Hitscan, Area, Zone, Beam and Summon are reserved: until they are written they are treated as Melee (see Implemented).
    /// </summary>
    public static class AttackDeliveryRules
    {
        /// <summary>The ranged profile in force for this weapon right now, or null (melee).</summary>
        public static RangedProfile ProfileFor(WeaponDefinition weapon)
        {
            if (weapon == null) return null;
            bool expansion = ArenaRules.IsExpansion;
            if (!expansion && !StatTuning.StandardArenaMagic) return null;   // Magic1: the Standard Arena casts only with the switch on
            var p = ExpansionSettings.Current.RangedProfileFor(weapon.category);
            if (p == null || !Implemented(p.delivery) || p.delivery == AttackDelivery.Melee) return null;
            if (!expansion && p.damageKind != DamageKind.Magical) return null;   // bows, crossbows and guns stay melee in the Standard Arena for now
            return p;
        }

        /// <summary>How an attack with this weapon reaches its target right now.</summary>
        public static AttackDelivery For(WeaponDefinition weapon)
        {
            var p = ProfileFor(weapon);
            return p != null ? p.delivery : AttackDelivery.Melee;
        }

        /// <summary>Delivery kinds that have code behind them. Add a kind here when its FighterBrain.Ranged.cs branch exists.</summary>
        public static bool Implemented(AttackDelivery d)
        {
            return d == AttackDelivery.Melee || d == AttackDelivery.Projectile;
        }
    }
}

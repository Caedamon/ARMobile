namespace Weaponary
{
    /// <summary>
    /// What kind of weapon a model is, for skill conditions ("+25% with polearms"). Separate from WeaponClass, which says how it is held.
    /// None = not set yet: the old name matching (SkillTags.IsBlunt) is used for it, so nothing changes for weapons nobody has tagged.
    /// Set by Tools > Kaiju > Expansion > Set Up Expansion Archetypes (only where it is still None). Append new values at the END only (saved as numbers).
    /// </summary>
    public enum WeaponCategory
    {
        None = 0,
        Blade = 1,     // swords, katanas, sabres
        Axe = 2,
        Blunt = 3,     // hammers, clubs, maces, wrenches
        Polearm = 4,   // spears, halberds, scythes, pitchforks
        Staff = 5,
        Wand = 6,
        Dagger = 7,    // knives and daggers
        Fist = 8,      // fist weapons
        Ranged = 9,    // bows, crossbows, guns (ranged combat comes in Phase 3)
        Shield = 10,
        Book = 11
    }

    /// <summary>Which arena the current fight is in. Today every fight is Standard: nothing sets Expansion yet (the Expansion Arena does not exist).</summary>
    public enum ArenaMode { Standard, Expansion }

    public static class ArenaRules
    {
        /// <summary>The arena of the fight being built. Left on Standard until the Expansion Arena exists.</summary>
        public static ArenaMode Current = ArenaMode.Standard;

        /// <summary>May an item marked 'expansion only' be used in the current arena? Everything else is allowed everywhere.</summary>
        public static bool Allows(bool expansionOnly) { return !expansionOnly || Current == ArenaMode.Expansion; }

        public static bool IsExpansion { get { return Current == ArenaMode.Expansion; } }
    }
}

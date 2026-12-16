using System;

namespace Fighters
{
    /// <summary>Where a hero's growth record came from.</summary>
    public enum GrowthOrigin
    {
        None = 0,        // never set up (an old save, before the stats overhaul)
        Native = 1,      // every level was grown as it happened
        Estimated = 2    // the levels before the overhaul were estimated once (see GrowthRules.Estimate); later levels are native
    }

    /// <summary>What one level (or several) added. Fractions are kept; the UI rounds.</summary>
    [Serializable]
    public struct GrowthGain
    {
        public float hp, physical, magical, healing, armour, resistance;

        public bool IsZero { get { return hp == 0f && physical == 0f && magical == 0f && healing == 0f && armour == 0f && resistance == 0f; } }

        public void Add(GrowthGain g)
        {
            hp += g.hp; physical += g.physical; magical += g.magical;
            healing += g.healing; armour += g.armour; resistance += g.resistance;
        }
    }

    /// <summary>
    /// A hero's historical growth (stats overhaul, layer B): the permanent stats gained at every level-up, worked out from the
    /// attributes the hero had AT THAT MOMENT and never recalculated. Saved on FighterData. Accumulated totals only, no per-level list.
    /// Old saves read an empty record (lastGrowthLevel 0), which GrowthRules.EnsureInitialised fills in once.
    /// </summary>
    [Serializable]
    public sealed class HeroGrowth
    {
        public float hp;
        public float physical;
        public float magical;
        public float healing;
        public float armour;
        public float resistance;

        public int lastGrowthLevel;     // the highest level whose growth has been added; 0 = not set up yet
        public int profileVersion;      // GrowthProfile.version used for the most recent level
        public int origin;              // GrowthOrigin
        public int estimatedLevels;     // how many levels were estimated by the one-off migration (0 for a native hero)
        public int migrationVersion;    // GrowthRules.MigrationVersion that produced the estimate (0 = none)

        public bool IsInitialised { get { return lastGrowthLevel > 0; } }
        public GrowthOrigin Origin { get { return (GrowthOrigin)origin; } }

        public void Add(GrowthGain g)
        {
            hp += g.hp; physical += g.physical; magical += g.magical;
            healing += g.healing; armour += g.armour; resistance += g.resistance;
        }

        public GrowthGain Totals()
        {
            return new GrowthGain { hp = hp, physical = physical, magical = magical, healing = healing, armour = armour, resistance = resistance };
        }
    }
}

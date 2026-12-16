using System;
using System.Collections.Generic;
using Weaponary;

namespace Fighters
{
    /// <summary>XP in one fighting style (Unarmed, OneHand, TwoHand, Dual). See ProgressionRules.</summary>
    [Serializable]
    public sealed class ProficiencyEntry
    {
        public string style;
        public int xp;
    }

    /// <summary>The rank a fighter has bought in one skill (see TalentRules).</summary>
    [Serializable]
    public sealed class SkillRankEntry
    {
        public string id;
        public int rank;
    }

    /// <summary>One quality step bought with Gems (see Economy.Ascension). Kept on the hero for good, through death and resurrection.</summary>
    [Serializable]
    public sealed class AscensionRecord
    {
        public int from;       // FighterTier before, as a number
        public int to;         // FighterTier after
        public int gems;       // what it cost
        public int level;      // the hero's level at the time
        public int fights;     // fights fought by then
        public string date;    // when (UTC, "yyyy-MM-dd")
    }

    /// <summary>
    /// Everything that defines one fighter. Plain serializable class on purpose:
    /// the roster UI, the spawner and the save file (JsonUtility) all use it.
    /// </summary>
    [Serializable]
    public sealed class FighterData
    {
        public string id = Guid.NewGuid().ToString("N");
        public string displayName = "Unnamed";
        public string modelId;                 // key into FighterCatalog

        public FighterTier tier = FighterTier.Normal;

        // Visible stats (1-10 at level 1)
        public int might = 1;
        public int ego = 1;
        public int education = 1;
        public int insight = 1;
        // Hidden
        public int luck;

        public bool hasPreferredClass;
        public WeaponClass preferredClass = WeaponClass.OneHand;

        public int level = 1;
        public int xp;
        public int wins;
        public int fights;   // fights fought, wins and losses (shown on the tombstone)
        public int statPoints;   // unspent level-up points (spent on the Hero pages of the Book, or Stats on the hub)
        public int talentPoints;          // unspent talent points (the talent tree comes later; they are saved from now on)
        public List<SkillRankEntry> skillRanks = new List<SkillRankEntry>();   // what was bought with talent points (innate skills are rank 1 without buying); see TalentRules
        public int talentPointsEarned;    // every talent point this fighter has ever earned (so old heroes can be topped up once, see ProgressionRules.SyncTalentPoints)

        // Legacy (shown on the hero's pages in the Memento Mori section of the Book). Old saves simply start at 0.
        public int bossesDefeated;
        public int streak;        // victories in a row, back to 0 after any defeat
        public int bestStreak;

        // Death and resurrection history (Scroll of Resurrection). It travels with the hero: it is part of the copy that the grave keeps, so it survives every
        // resurrection. Old saves start with none. The records themselves (and their frozen epitaphs) are in DeathRecord.
        public int resurrections;                                         // times resurrected
        public List<DeathRecord> deathHistory = new List<DeathRecord>();  // one record per death, oldest first
        public List<string> titles = new List<string>();                  // legacy titles earned (ids, see Game.DeathLegacy); kept through resurrection

        // Ascension (quality bought with Gems, see Economy.Ascension). -1 = not recorded: old saves and new recruits. EnsureAscensionHistory fills them in
        // from the current tier (SaveSystem.Load does it for every hero, Ascension before every step), so an old hero's start is the quality they have now.
        public int originalTier = -1;                                           // the quality the hero was recruited with
        public int highestTier = -1;                                            // the best quality ever reached
        public int gemsInvested;                                                // every Gem spent on this hero's ascension
        public List<AscensionRecord> ascensions = new List<AscensionRecord>();  // one per step, oldest first

        public int AscensionCount { get { return ascensions != null ? ascensions.Count : 0; } }
        public FighterTier OriginalTier { get { return originalTier >= 0 ? (FighterTier)originalTier : tier; } }
        public FighterTier HighestTier { get { return (FighterTier)Math.Max(highestTier, (int)tier); } }

        /// <summary>Fills in what old saves (and new recruits) do not have yet. Safe to call any number of times.</summary>
        public void EnsureAscensionHistory()
        {
            if (ascensions == null) ascensions = new List<AscensionRecord>();
            if (originalTier < 0) originalTier = (int)tier;
            if (highestTier < (int)tier) highestTier = (int)tier;
        }

        /// <summary>Times fallen: the deaths recorded so far (a living hero who has never died has 0).</summary>
        public int TimesFallen { get { return deathHistory != null ? deathHistory.Count : 0; } }
        /// <summary>Times resurrected.</summary>
        public int TimesResurrected { get { return resurrections; } }

        // Weapon proficiency (XP per fighting style). Old saves without this simply start empty.
        public List<ProficiencyEntry> proficiency = new List<ProficiencyEntry>();

        // Expansion Arena: the class and zone this hero was last deployed with (the deployment screen starts from them). Old saves read
        // 0 = Tank, Close. The class levels themselves belong to the player, not to the hero (Phase F).
        public int expansionClass;   // CombatClass
        public int expansionZone;    // DeployZone
        // Expansion Arena gear (Armoury1): the stash items (Economy.ExpansionStash uid) in the main and off hand. Empty = nothing. Old saves
        // read empty. An item counts as this hero's only while the hero is alive in the roster (a fallen hero's gear goes back to the stash).
        public string expansionMainItem = "";
        public string expansionOffItem = "";

        // Stats overhaul: the permanent stats this hero gained at every level-up (GrowthRules). Old saves read an empty record,
        // which is filled in once (estimated) the first time it is needed.
        public HeroGrowth growth = new HeroGrowth();

        public int VisibleTotal => might + ego + education + insight;

        public string PreferredStyleLabel
        {
            get
            {
                if (!hasPreferredClass) return "None";
                switch (preferredClass)
                {
                    case WeaponClass.OneHand:          return "One-handed";
                    case WeaponClass.TwoHand:          return "Two-handed";
                    case WeaponClass.DualOneHand:      return "Dual wield";
                    case WeaponClass.OneHandAndShield: return "Sword and shield";
                    case WeaponClass.ShieldOnly:       return "Shield";
                    default:                           return preferredClass.ToString();
                }
            }
        }

        public string Summary()
        {
            return $"{displayName} [{FighterTiers.Label(tier)}] Lv{level}  " +
                   $"MIGHT {might}  EGO {ego}  EDU {education}  INSIGHT {insight}  (LUCK {luck})  " +
                   $"prefers {PreferredStyleLabel}  model {modelId}";
        }
    }
}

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

    /// <summary>One death of a hero who came back (kept on the hero, see Resurrection).</summary>
    [Serializable]
    public sealed class DeathNote
    {
        public string killerName = "";
        public int killerLevel;
        public int heroLevel;
        public int fights;
        public FightMode mode = FightMode.DeathMatch;
        public bool resurrected;     // true once a Scroll of Resurrection has brought him back from this death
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

        // Resurrection (Scroll of Resurrection). Old saves start with none.
        public int resurrections;
        public List<DeathNote> deathHistory = new List<DeathNote>();

        // Weapon proficiency (XP per fighting style). Old saves without this simply start empty.
        public List<ProficiencyEntry> proficiency = new List<ProficiencyEntry>();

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

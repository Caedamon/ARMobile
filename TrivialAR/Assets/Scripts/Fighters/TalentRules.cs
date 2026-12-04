using UnityEngine;

namespace Fighters
{
    /// <summary>
    /// The rules of the talent pages. Every skill of an archetype is a node: a skill you do not have costs LearnCost talent points to learn
    /// (innate skills are free); every skill can then be upgraded once more, up to MaxRank. A higher rank makes the skill's numbers bigger.
    /// Change numbers here, nowhere else. (FighterData.skillRanks holds what a fighter has bought.)
    /// </summary>
    public static class TalentRules
    {
        public const int MaxRank = 2;
        public const int LearnCost = 1;
        public const int UpgradeCost = 1;
        /// <summary>Every rank above the first makes the skill's numbers this much bigger (0.5 = rank 2 is +50%). Chances and times stay the same.</summary>
        public const float RankBonus = 0.5f;

        public static float RankMultiplier(int rank) { return 1f + RankBonus * (Mathf.Max(1, rank) - 1); }

        /// <summary>The highest rank this skill can reach: MaxRank, or 1 for a skill where a higher rank would change nothing (Last Stand, Fleshless ...).</summary>
        public static int MaxRankOf(SkillDefinition skill)
        {
            if (skill == null) return 0;
            return TalentText.GrowsWithRank(skill) ? MaxRank : 1;
        }

        static readonly System.Collections.Generic.Dictionary<SkillDefinition, SkillDefinition> _topRank = new System.Collections.Generic.Dictionary<SkillDefinition, SkillDefinition>();

        /// <summary>
        /// The skill as it works at the top rank when it has 'Top talent rank' numbers: a copy with those numbers filled in (made once per skill, kept for the session).
        /// Returns the skill itself when it has none.
        /// </summary>
        public static SkillDefinition TopRankVersion(SkillDefinition d)
        {
            if (d == null || !d.HasTopRank) return d;
            SkillDefinition top;
            if (_topRank.TryGetValue(d, out top) && top != null) return top;
            top = Object.Instantiate(d);
            top.name = d.name;
            top.hideFlags = HideFlags.DontSave;
            if (d.topRankChance > 0f) top.chance = d.topRankChance;
            if (d.topRankFatalLeavesHealth > 0f) top.fatalLeavesHealth = d.topRankFatalLeavesHealth;
            if (d.topRankFatalGraceSeconds > 0f) top.fatalGraceSeconds = d.topRankFatalGraceSeconds;
            if (d.topRankDamageDealt > 0f) top.damageDealt = d.topRankDamageDealt;
            if (d.topRankUnflinching) top.unflinching = true;
            _topRank[d] = top;
            return top;
        }

        /// <summary>What the fighter bought for this skill (0 = nothing; innate skills are rank 1 without buying).</summary>
        public static int BoughtRank(FighterData f, string skillId)
        {
            if (f == null || f.skillRanks == null || string.IsNullOrEmpty(skillId)) return 0;
            foreach (var e in f.skillRanks) if (e != null && e.id == skillId) return e.rank;
            return 0;
        }

        /// <summary>The rank the skill works at: 0 = the fighter does not have it.</summary>
        public static int RankOf(FighterData f, ArchetypeSkill s)
        {
            if (s.skill == null) return 0;
            int bought = BoughtRank(f, s.skill.Id);
            int rank = s.innate ? Mathf.Max(1, bought) : bought;
            return Mathf.Min(rank, MaxRankOf(s.skill));
        }

        public static int CostOf(FighterData f, ArchetypeSkill s)
        {
            return RankOf(f, s) <= 0 ? LearnCost : UpgradeCost;
        }

        public static bool CanBuy(FighterData f, ArchetypeSkill s)
        {
            if (f == null || s.skill == null) return false;
            int rank = RankOf(f, s);
            return rank < MaxRankOf(s.skill) && f.talentPoints >= CostOf(f, s);
        }

        /// <summary>Spends the points and raises the rank. Returns false (and changes nothing) if it cannot be bought.</summary>
        public static bool Buy(FighterData f, ArchetypeSkill s)
        {
            if (!CanBuy(f, s)) return false;
            int cost = CostOf(f, s);
            int newRank = RankOf(f, s) + 1;
            if (f.skillRanks == null) f.skillRanks = new System.Collections.Generic.List<SkillRankEntry>();
            SkillRankEntry entry = null;
            foreach (var e in f.skillRanks) if (e != null && e.id == s.skill.Id) { entry = e; break; }
            if (entry == null) { entry = new SkillRankEntry { id = s.skill.Id }; f.skillRanks.Add(entry); }
            entry.rank = newRank;
            f.talentPoints -= cost;
            return true;
        }
    }
}

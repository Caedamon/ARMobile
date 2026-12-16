using UnityEngine;

namespace Fighters
{
    /// <summary>
    /// The tuning sheet: how stats turn into gameplay numbers. Change numbers here, nowhere else.
    /// Already handled elsewhere (CharacterStats / DamageCalculator):
    ///   MIGHT   -> +5% melee damage per point
    ///   INSIGHT -> crit chance and crit multiplier
    ///   LUCK    -> crit chance (hidden)
    /// EGO and EDUCATION have no effect yet.
    /// </summary>
    public static class StatRules
    {
        // MIGHT -> max HP. The old rules, still used while StatTuning "New Stats In Combat" is off and by the old Balance Simulator.
        // With it on, max HP = archetype base HP + 16 per MIGHT + historical growth (GrowthRules, GrowthProfile).
        public const float HpBase = 120f;
        public const float HpPerMight = 16f;
        public const float LegacyHpPerLevel = 8f;   // replaced by historical growth (stats overhaul)

        // INSIGHT -> how far (world meters) a fighter notices weapons
        public const float SearchBase = 0.5f;
        public const float SearchPerInsight = 0.1f;

        /// <summary>Max HP before the percentage modifiers (archetype Health on old archetypes, skills).</summary>
        public static float MaxHP(FighterData d, ArchetypeDefinition archetype = null)
        {
            return GrowthRules.UnmodifiedMaxHP(d, archetype, d.might);
        }

        public static float SearchRadius(FighterData d)
        {
            float r = SearchBase + SearchPerInsight * StatTuning.Eff(d.insight);
            return StatTuning.On ? Mathf.Min(r, StatTuning.Current.searchRadiusCeiling) : r;
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fighters
{
    /// <summary>
    /// The numbers behind the Codex discovery system. Nothing is hard-coded elsewhere: change them on the ArchetypeLibrary asset.
    /// </summary>
    [Serializable]
    public sealed class CodexSettings
    {
        [Tooltip("Chance that defeating an opponent gives a knowledge fragment about its archetype (0.4 = 40%). One roll per defeated opponent.")]
        [Range(0f, 1f)] public float fragmentChanceOnVictory = 0.40f;

        [Tooltip("Chance that winning a battle gives a fragment about the archetype you are PLAYING as (practical experience). One roll per won battle.")]
        [Range(0f, 1f)] public float fragmentChanceAsHero = 0.25f;

        [Tooltip("How many fragments complete the lore text. Each one reveals about 1/N of the words still hidden, so the last one reveals the rest.")]
        [Min(1)] public int fragmentsForLore = 4;
    }

    /// <summary>
    /// The list of all archetypes, in the order they appear in the Codex, and the discovery settings. The FighterCatalog points at
    /// it, so the fights (modifiers), the rewards (discovery) and the Book (pages) all find the same data.
    /// </summary>
    [CreateAssetMenu(fileName = "ArchetypeLibrary", menuName = "Kaiju/Archetype Library")]
    public sealed class ArchetypeLibrary : ScriptableObject
    {
        public List<ArchetypeDefinition> entries = new List<ArchetypeDefinition>();

        [Header("Codex discovery")]
        public CodexSettings codex = new CodexSettings();

        public ArchetypeDefinition Find(string modelId)
        {
            if (string.IsNullOrEmpty(modelId)) return null;
            foreach (var a in entries) if (a != null && a.AppliesTo(modelId)) return a;
            return null;
        }

        [Tooltip("Archetypes that fighters use but the Codex does not list yet (expansion archetypes before any of their models is available). Fights, skills, talent pages and the hero page find them here; the Codex pages only read 'entries'. Filled by Tools > Kaiju > Expansion > Set Up Expansion Archetypes.")]
        public List<ArchetypeDefinition> outsideCodex = new List<ArchetypeDefinition>();

        /// <summary>The archetype of a fighter's model: the Codex list first, then the archetypes that are not in the Codex yet.</summary>
        public ArchetypeDefinition FindForFighter(string modelId)
        {
            var a = Find(modelId);
            if (a != null || string.IsNullOrEmpty(modelId) || outsideCodex == null) return a;
            foreach (var x in outsideCodex) if (x != null && x.AppliesTo(modelId)) return x;
            return null;
        }

        public ArchetypeDefinition FindById(string archetypeId)
        {
            if (string.IsNullOrEmpty(archetypeId)) return null;
            foreach (var a in entries) if (a != null && a.Id == archetypeId) return a;
            return null;
        }
    }
}

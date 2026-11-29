using System;
using System.Collections.Generic;

namespace Fighters
{
    /// <summary>
    /// What the player has learned about ONE archetype. Plain saved data, nothing else: the rules that change it are in CodexRewards,
    /// how it looks in the Book is in CodexPresenter. Keyed by the stable archetype id (never by fighter name, gender or quality tier),
    /// so it belongs to the player, not to any fighter, and survives their deaths.
    /// </summary>
    [Serializable]
    public sealed class ArchetypeKnowledge
    {
        public string id;
        public bool discovered;        // the name and portrait are known
        public int encounters;         // fighters of this archetype met in the arena (opponents and teammates)
        public int victories;          // opponents of this archetype defeated
        public int winsAs;             // battles won playing as this archetype
        public int fragments;          // knowledge fragments received in total (from any source)
        public int loreFragments;      // how many of those went into the lore text
        public int loreHash;           // fingerprint of the lore text the revealed word numbers belong to
        public List<int> words = new List<int>();            // word numbers of the lore text that are revealed
        public List<int> modifierKinds = new List<int>();    // ArchetypeModifierKind values of the revealed modifiers
    }

    /// <summary>All discovery progress. Saved on its own (see CodexStore), so it is independent of the fighters and of the save of the current run.</summary>
    [Serializable]
    public sealed class CodexProgress
    {
        public int version = 1;
        public List<ArchetypeKnowledge> entries = new List<ArchetypeKnowledge>();

        /// <summary>The knowledge of an archetype, or null if the player has none yet.</summary>
        public ArchetypeKnowledge Get(string archetypeId)
        {
            if (string.IsNullOrEmpty(archetypeId) || entries == null) return null;
            for (int i = 0; i < entries.Count; i++)
                if (entries[i] != null && entries[i].id == archetypeId) return entries[i];
            return null;
        }

        public ArchetypeKnowledge GetOrCreate(string archetypeId)
        {
            var k = Get(archetypeId);
            if (k != null) return k;
            if (entries == null) entries = new List<ArchetypeKnowledge>();
            k = new ArchetypeKnowledge { id = archetypeId };
            entries.Add(k);
            return k;
        }

        public bool IsDiscovered(string archetypeId)
        {
            var k = Get(archetypeId);
            return k != null && k.discovered;
        }
    }
}

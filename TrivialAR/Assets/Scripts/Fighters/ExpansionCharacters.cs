using System.Collections.Generic;
using UnityEngine;

namespace Fighters
{
    /// <summary>Where an expansion character will be sold. Not decided yet.</summary>
    public enum ExpansionStore { Undecided, RealMoney, InGameGold }

    /// <summary>
    /// The buyable expansion characters (Assets/Prefabs/Buyable Characters). Made and topped up by
    /// Tools > Kaiju > Fighters > Register Expansion Characters, which never changes an entry that is already here.
    ///
    /// Today every one of them is unavailable: not for sale, and never rolled among the three random recruits (FighterCatalog.ForSide skips them).
    /// Planned (not built yet): buying one puts the hero straight into the roster (mind SaveData.RosterMax: a purchase into a full roster
    /// must be refused or wait); if that hero dies, the character may come back among the random recruits. Whether they are sold for
    /// real money or for Gold is still open (see store).
    /// Their models are plain model prefabs for now: before one can fight it needs a fighter prefab in Prefabs/Player (and Enemy) like the others.
    /// </summary>
    [CreateAssetMenu(fileName = "ExpansionCharacters", menuName = "Kaiju/Expansion Characters")]
    public sealed class ExpansionCharacters : ScriptableObject
    {
        [System.Serializable]
        public sealed class Entry
        {
            [Tooltip("The prefab's file name. A fighter prefab made for it later should use the same name, so the catalog model id matches.")]
            public string id;
            public GameObject prefab;
            public bool large;
            [Tooltip("Off = expansion-only and not for sale: not in any shop and never among the random recruits.")]
            public bool available;
            [Tooltip("Real-money store or in-game shop: not decided yet.")]
            public ExpansionStore store = ExpansionStore.Undecided;
            [Tooltip("Price in the chosen store (0 = not set).")]
            public int price;
        }

        public List<Entry> characters = new List<Entry>();

        public Entry Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var e in characters) if (e != null && e.id == id) return e;
            return null;
        }

        /// <summary>True if this model may not be rolled at random. Today: every expansion character, available or not.</summary>
        public bool BlocksRandom(string modelId)
        {
            return Find(modelId) != null;
        }
    }
}

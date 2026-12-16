using System.Collections.Generic;
using UnityEngine;

namespace Fighters
{
    /// <summary>Where an expansion character will be sold. Not decided yet.</summary>
    public enum ExpansionStore { Undecided, RealMoney, InGameGold }

    /// <summary>
    /// The purchasable characters: being listed here (a model entry, or an offer for its archetype) is what makes a character purchasable.
    /// Made and topped up by Tools > Kaiju > Expansion (and Tools > Kaiju > Fighters > Register Expansion Characters); neither changes an entry already here.
    ///
    /// The rules (all in CharacterAvailability):
    ///   never a random opponent, ally or boss, bought or not, whatever prefabs the catalog has for it;
    ///   a recruit only once its archetype has been bought (Offers; one purchase per archetype, account-wide, ArchetypeUnlocks), the model is
    ///     'available' (released) and it is not a variant form;
    ///   left out of the Codex until bought.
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
            [Tooltip("Released: may be sold and, once its archetype is bought, recruited. Off = not finished yet: not in any shop and never recruited. Never makes it an opponent either way.")]
            public bool available;
            [Tooltip("Real-money store or in-game shop: not decided yet.")]
            public ExpansionStore store = ExpansionStore.Undecided;
            [Tooltip("Price in the chosen store (0 = not set). Archetype purchases use the price in 'Offers' instead.")]
            public int price;
            [Tooltip("The archetype this model belongs to (both Farmer models share one). Unlocks are stored by this ID.")]
            public string archetypeId;
            [Tooltip("A form of another model (4GTN Forgotten, Space Ranger in flight): never rolled or sold on its own.")]
            public bool variantOnly;
        }

        /// <summary>One purchase per archetype (not per model). Prices are set here, per archetype.</summary>
        [System.Serializable]
        public sealed class Offer
        {
            public string archetypeId;
            [Tooltip("Gold. Provisional: 10,000.")]
            public int price = 10000;
            [Tooltip("Shown in the shop and can be bought. Off until the archetype's phase is finished and tested.")]
            public bool forSale;
        }

        public List<Entry> characters = new List<Entry>();
        public List<Offer> offers = new List<Offer>();

        /// <summary>The loaded registry (the one the FighterCatalog points at), for code that has no catalog at hand (the Codex rules).</summary>
        public static ExpansionCharacters Active { get; private set; }

        void OnEnable() { if (Active == null) Active = this; }   // the first one loaded (the real asset); a temporary copy never replaces it
        void OnDisable() { if (Active == this) Active = null; }

        public Offer FindOffer(string archetypeId)
        {
            if (string.IsNullOrEmpty(archetypeId)) return null;
            foreach (var o in offers) if (o != null && o.archetypeId == archetypeId) return o;
            return null;
        }

        /// <summary>Buys the archetype of an offer for Gold (once, account-wide).</summary>
        public Economy.ArchetypeUnlocks.BuyResult Buy(string archetypeId)
        {
            var o = FindOffer(archetypeId);
            if (o == null) return Economy.ArchetypeUnlocks.BuyResult.Unknown;
            return Economy.ArchetypeUnlocks.TryBuy(o.archetypeId, o.price, o.forSale);
        }

        public Entry Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var e in characters) if (e != null && e.id == id) return e;
            return null;
        }

        /// <summary>
        /// True if this model may not be rolled at random for this side. Not listed here: never blocked. Enemy side: always blocked (purchasable
        /// characters are never random opponents). Player side (recruits): blocked unless available, not a variant form, and unlocked.
        /// Kept for older callers; the full rules (allies, bosses, the Codex) are in CharacterAvailability.
        /// </summary>
        public bool BlocksRandom(string modelId, FighterSide side)
        {
            var e = Find(modelId);
            if (e == null) return false;
            if (side == FighterSide.Enemy) return true;
            if (e.variantOnly || !e.available) return true;
            return !Economy.ArchetypeUnlocks.IsUnlocked(e.archetypeId);
        }

        /// <summary>The recruit (Player side) rule.</summary>
        public bool BlocksRandom(string modelId) { return BlocksRandom(modelId, FighterSide.Player); }
    }
}

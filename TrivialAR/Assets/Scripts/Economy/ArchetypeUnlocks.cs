using System;
using System.Collections.Generic;
using UnityEngine;

namespace Economy
{
    /// <summary>
    /// Archetypes bought for good: account-wide, stored by archetype ID in shop.json (ShopSave.unlockedArchetypes), never bought twice.
    /// One purchase unlocks every model of the archetype (both Farmers). Buying does not reveal anything in the Codex.
    /// Unlocking only makes the archetype recruitable (and part of the Codex); it never makes it an opponent (Fighters.CharacterAvailability).
    /// </summary>
    public static class ArchetypeUnlocks
    {
        public enum BuyResult { Bought, AlreadyOwned, NotForSale, NotEnoughGold, Unknown }

        static List<string> Ids
        {
            get
            {
                var d = ShopState.Data;
                if (d.unlockedArchetypes == null) d.unlockedArchetypes = new List<string>();
                return d.unlockedArchetypes;
            }
        }

        public static bool IsUnlocked(string archetypeId)
        {
            return !string.IsNullOrEmpty(archetypeId) && Ids.Contains(archetypeId);
        }

        /// <summary>Spends the price and unlocks the archetype. Changes nothing unless it returns Bought.</summary>
        public static BuyResult TryBuy(string archetypeId, int price, bool forSale)
        {
            if (string.IsNullOrEmpty(archetypeId)) return BuyResult.Unknown;
            if (IsUnlocked(archetypeId)) return BuyResult.AlreadyOwned;
            if (!forSale) return BuyResult.NotForSale;
            if (!Wallet.CanAfford(price)) return BuyResult.NotEnoughGold;
            Ids.Add(archetypeId);                       // added before the spend, so the one Commit in TrySpend saves both together
            if (!Wallet.TrySpend(Mathf.Max(0, price))) { Ids.Remove(archetypeId); return BuyResult.NotEnoughGold; }
            Debug.Log("[Shop] Unlocked archetype '" + archetypeId + "' for " + price + " Gold.");
            return BuyResult.Bought;
        }

        /// <summary>Testing: unlocks without paying.</summary>
        public static void UnlockFree(string archetypeId)
        {
            if (string.IsNullOrEmpty(archetypeId) || IsUnlocked(archetypeId)) return;
            Ids.Add(archetypeId);
            ShopState.Commit();
        }

        /// <summary>Testing: forgets every unlock.</summary>
        public static void ResetAll()
        {
            Ids.Clear();
            ShopState.Commit();
        }

        public static IList<string> All { get { return Ids.AsReadOnly(); } }
    }
}

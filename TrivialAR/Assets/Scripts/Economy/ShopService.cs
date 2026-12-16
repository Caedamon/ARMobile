// File: Assets/Scripts/Economy/ShopService.cs
using UnityEngine;

namespace Economy
{
    public enum PurchaseResult { Ok, UnknownItem, NotForSale, NotEnoughGold, StackFull }

    /// <summary>Buying. The only place that turns Gold into items.</summary>
    public static class ShopService
    {
        public static PurchaseResult CanBuy(ShopItemDefinition item, ItemQuality q)
        {
            if (item == null) return PurchaseResult.UnknownItem;
            if (item.PaidInGems) return PurchaseResult.NotForSale;     // Gem items are never bought with Gold: they go through Ascension
            if (!item.Offers(q)) return PurchaseResult.NotForSale;
            if (Inventory.IsFull(item, q)) return PurchaseResult.StackFull;
            if (!Wallet.CanAfford(item.Price(q))) return PurchaseResult.NotEnoughGold;
            return PurchaseResult.Ok;
        }

        /// <summary>Buys one. Either you get the item and pay, or nothing changes.</summary>
        public static PurchaseResult Purchase(ShopItemDefinition item, ItemQuality q)
        {
            var check = CanBuy(item, q);
            if (check != PurchaseResult.Ok) return check;

            int price = item.Price(q);
            if (!Wallet.TrySpend(price)) return PurchaseResult.NotEnoughGold;
            if (!Inventory.AddNoCommit(item, q))
            {
                // cannot happen after CanBuy, but never keep the Gold of a purchase that gave nothing
                Wallet.Add(price);
                return PurchaseResult.StackFull;
            }
            ShopState.Commit();
            global::Game.GameEventSounds.Current.shopPurchase.Play();   // both shops buy through here; a failed purchase returned above
            Debug.Log("[Shop] Bought " + item.FullName(q) + " for " + price + " Gold. Balance " + Wallet.Gold);
            return PurchaseResult.Ok;
        }

        public static string Describe(PurchaseResult r, ShopItemDefinition item, ItemQuality q)
        {
            switch (r)
            {
                case PurchaseResult.Ok:            return "Bought " + (item != null ? item.FullName(q) : "item") + ".";
                case PurchaseResult.NotEnoughGold: return "Not enough Gold.";
                case PurchaseResult.StackFull:     return "You cannot carry any more of these.";
                case PurchaseResult.NotForSale:    return "That quality is not for sale.";
                default:                           return "Unknown item.";
            }
        }
    }
}

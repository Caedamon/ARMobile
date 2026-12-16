// File: Assets/Scripts/Economy/Gems.cs
using System;
using UnityEngine;

namespace Economy
{
    /// <summary>
    /// How hard a finale boss is. Rolled when the finale cards are made and saved on the card (FightCard.bossDifficulty), so it never
    /// changes between seeing the card and winning the fight. The odds, extra levels and Gem ranges are in ShopConfig.
    /// </summary>
    public enum BossDifficulty { Normal = 0, Hard = 1, Epic = 2 }

    public static class BossDifficulties
    {
        public static string Label(BossDifficulty d)
        {
            switch (d)
            {
                case BossDifficulty.Hard: return "Hard";
                case BossDifficulty.Epic: return "Epic";
                default:                  return "Normal";
            }
        }

        /// <summary>The Gem colour of each difficulty: small blue, medium green, large red (the three gem models).</summary>
        public static Color Colour(BossDifficulty d)
        {
            switch (d)
            {
                case BossDifficulty.Hard: return new Color(0.40f, 0.92f, 0.45f, 1f);
                case BossDifficulty.Epic: return new Color(1f, 0.32f, 0.30f, 1f);
                default:                  return new Color(0.40f, 0.70f, 1f, 1f);
            }
        }
    }

    /// <summary>
    /// The Gem balance (account-wide, in shop.json next to the Gold). Gems are EARN-ONLY: there is deliberately no way to turn Gold
    /// (or real money) into Gems. Only boss victories add them for now. The only thing they buy is quality: hero ascension (Economy.Ascension);
    /// skill books come with the innate skills.
    /// </summary>
    public static class GemWallet
    {
        public static int Gems { get { return Mathf.Max(0, ShopState.Data.gems); } }

        public static bool CanAfford(int amount) { return amount <= 0 || Gems >= amount; }

        public static void Add(int amount, string reason = null)
        {
            if (amount <= 0) return;
            var d = ShopState.Data;
            long sum = (long)Mathf.Max(0, d.gems) + amount;
            d.gems = (int)Math.Min(sum, ShopConfig.Current.maxGems);
            d.gemsEarned += amount;
            ShopState.Commit();
            if (!string.IsNullOrEmpty(reason)) Debug.Log("[Shop] +" + amount + (amount == 1 ? " Gem (" : " Gems (") + reason + "). Balance " + d.gems);
        }

        /// <summary>Takes the Gems if there are enough. Returns false (and changes nothing) otherwise. Only Ascension spends Gems.</summary>
        public static bool TrySpend(int amount)
        {
            if (amount < 0) return false;
            var d = ShopState.Data;
            if (d.gems < amount) return false;
            d.gems -= amount;
            d.gemsSpent += amount;
            ShopState.Commit();
            return true;
        }
    }
}

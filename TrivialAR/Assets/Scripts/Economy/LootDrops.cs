// File: Assets/Scripts/Economy/LootDrops.cs
using System.Collections.Generic;
using System.Text;
using Fighters;
using UnityEngine;

namespace Economy
{
    /// <summary>
    /// What defeated opponents drop besides Gold for the fight and Codex lore: a scroll or tome (any item that is for sale) and a purse of Gold.
    /// One roll of each per defeated opponent, like the lore fragments. All numbers are on the ShopConfig asset.
    /// The Scroll of Resurrection has its own, far lower weight: it is the rarest drop of all.
    /// </summary>
    public static class LootDrops
    {
        public sealed class Result
        {
            public int gold;
            public readonly List<string> lines = new List<string>();
            public readonly List<Drop> items = new List<Drop>();     // what was found, for the reward cards (already in the inventory)
        }

        /// <summary>One item that dropped.</summary>
        public struct Drop
        {
            public ShopItemDefinition item;
            public ItemQuality quality;
        }

        struct Candidate
        {
            public ShopItemDefinition item;
            public ItemQuality quality;
            public float weight;
        }

        /// <summary>Rolls the drops for a won fight, puts them in the wallet and the inventory (saved), and returns what to tell the player.</summary>
        public static Result Roll(FighterData hero, IList<FighterData> foes, System.Random rng)
        {
            var result = new Result();
            if (foes == null || foes.Count == 0 || rng == null) return result;
            var cfg = ShopConfig.Current;

            int purse = 0;
            bool changedInventory = false;
            foreach (var foe in foes)
            {
                if (foe == null) continue;

                if (rng.NextDouble() < cfg.itemDropChance)
                {
                    Candidate c;
                    if (PickItem(cfg, rng, out c) && Inventory.AddNoCommit(c.item, c.quality))
                    {
                        changedInventory = true;
                        result.items.Add(new Drop { item = c.item, quality = c.quality });
                        result.lines.Add("Found:  " + c.item.FullName(c.quality));          // "Scroll of Shielding (Magical)", or just "Tome of Might" for an item with one quality
                    }
                }

                if (rng.NextDouble() < cfg.goldDropChance)
                {
                    float share = Mathf.Lerp(cfg.goldDropMin, Mathf.Max(cfg.goldDropMin, cfg.goldDropMax), (float)rng.NextDouble());
                    int g = Mathf.Max(1, Mathf.RoundToInt(GoldRewards.ValueOf(hero, foe) * share));
                    purse += g;
                }
            }

            if (purse > 0)
            {
                result.gold = purse;
                Wallet.Add(purse, "drop");                   // saves
                result.lines.Add("A purse of Gold:  +" + purse.ToString("N0"));
            }
            if (changedInventory) ShopState.Commit();
            return result;
        }

        // The dropped item: every quality of every item that is for sale and not already at the stack limit is a candidate.
        // An item's weight is split between its qualities by the quality weights, so a Legendary drop is rarer than a Normal one.
        static bool PickItem(ShopConfig cfg, System.Random rng, out Candidate picked)
        {
            picked = new Candidate();
            if (cfg.catalog == null) return false;

            var list = new List<Candidate>();
            float total = 0f;
            foreach (var item in cfg.catalog)
            {
                if (item == null || item.PaidInGems) continue;     // Gem items (ascension) never drop

                float itemWeight = item.effect == ItemEffectKind.ResurrectHero ? cfg.resurrectionDropWeight
                                 : item.dropWeight >= 0f ? item.dropWeight : cfg.itemDropWeight;
                if (itemWeight <= 0f) continue;

                float qualitySum = 0f;
                for (int i = 0; i < 3; i++) if (item.Offers((ItemQuality)i)) qualitySum += cfg.QualityDropWeight((ItemQuality)i);
                if (qualitySum <= 0f) continue;

                for (int i = 0; i < 3; i++)
                {
                    var q = (ItemQuality)i;
                    if (!item.Offers(q) || Inventory.IsFull(item, q)) continue;
                    float w = itemWeight * cfg.QualityDropWeight(q) / qualitySum;
                    if (w <= 0f) continue;
                    list.Add(new Candidate { item = item, quality = q, weight = w });
                    total += w;
                }
            }
            if (list.Count == 0 || total <= 0f) return false;

            double roll = rng.NextDouble() * total;
            foreach (var c in list)
            {
                roll -= c.weight;
                if (roll <= 0.0) { picked = c; return true; }
            }
            picked = list[list.Count - 1];
            return true;
        }

        /// <summary>For the Console / a testing menu: the chance of each drop per defeated opponent, in percent.</summary>
        public static string Table()
        {
            var cfg = ShopConfig.Current;
            var sb = new StringBuilder();
            float total = 0f;
            var rows = new List<KeyValuePair<string, float>>();
            if (cfg.catalog != null)
                foreach (var item in cfg.catalog)
                {
                    if (item == null || item.PaidInGems) continue;
                    float iw = item.effect == ItemEffectKind.ResurrectHero ? cfg.resurrectionDropWeight : item.dropWeight >= 0f ? item.dropWeight : cfg.itemDropWeight;
                    float qs = 0f;
                    for (int i = 0; i < 3; i++) if (item.Offers((ItemQuality)i)) qs += cfg.QualityDropWeight((ItemQuality)i);
                    if (iw <= 0f || qs <= 0f) continue;
                    for (int i = 0; i < 3; i++)
                        if (item.Offers((ItemQuality)i))
                        {
                            float w = iw * cfg.QualityDropWeight((ItemQuality)i) / qs;
                            rows.Add(new KeyValuePair<string, float>(item.displayName + " (" + ItemQualities.Label((ItemQuality)i) + ")", w));
                            total += w;
                        }
                }
            foreach (var r in rows)
                sb.AppendLine("  " + r.Key + ": " + (cfg.itemDropChance * 100f * r.Value / Mathf.Max(0.0001f, total)).ToString("0.00") + "%");
            sb.AppendLine("  A purse of Gold: " + (cfg.goldDropChance * 100f).ToString("0.#") + "%");
            return sb.ToString();
        }
    }
}

// File: Assets/Scripts/Economy/Ascension.cs
using System;
using System.Collections.Generic;
using Fighters;
using UnityEngine;

namespace Economy
{
    /// <summary>
    /// Hero ascension: one quality step (Pathetic > Normal > High Quality > Elite) bought with Gems for one chosen hero. This is the ONLY thing Gems buy
    /// (skill books follow with the innate skills). It is a direct purchase, never an inventory item, so it cannot be used on the wrong hero.
    /// Nothing is rerolled: name, model, attributes, level, XP, talents, proficiencies, titles and history all stay. The hero gets the difference in
    /// quality benefits instead: unspent attribute points (ShopConfig.ascensionStatPoints; points that cannot fit under today's attribute cap stay banked
    /// as unspent points, to be placed once the expansion raises the cap to 25-30), and the new quality's starting proficiency in the preferred style
    /// when they are below it.
    /// Legendary is not in the game yet (expansion only), so Elite is the top.
    /// Like TomeEffects, this only changes the numbers and takes the Gems. It does not save the hero (the shop UI raises HeroChanged) and draws nothing.
    /// </summary>
    public static class Ascension
    {
        /// <summary>The highest quality ascension reaches today. Legendary comes with the expansion.</summary>
        public const FighterTier Top = FighterTier.Elite;

        public static bool IsAscensionItem(ShopItemDefinition item)
        {
            return item != null && item.PaidInGems && item.effect == ItemEffectKind.FighterQualityUpgrade;
        }

        /// <summary>The scroll for this hero's next step (null when there is none: no hero, already at the top, or the scroll is not set up).</summary>
        public static ShopItemDefinition NextScroll(FighterData hero)
        {
            if (hero == null || hero.tier >= Top) return null;
            var cfg = ShopConfig.Current;
            if (cfg.catalog == null) return null;
            foreach (var it in cfg.catalog)
                if (IsAscensionItem(it) && it.forSale && it.ascendFrom == hero.tier) return it;
            return null;
        }

        /// <summary>The Gem price (the item's Normal quality).</summary>
        public static int Cost(ShopItemDefinition item) { return item != null ? item.Price(ItemQuality.Normal) : 0; }

        static FighterTier StepUp(FighterTier t) { return (FighterTier)((int)t + 1); }

        /// <summary>
        /// The step's attribute points, all given as unspent points (banked, never converted). banked = how many of them cannot be placed
        /// under today's cap (after the points already waiting); they wait for the expansion's higher cap. talentPoints is always 0 now (kept for the shop text).
        /// </summary>
        public static void SplitPoints(FighterData hero, out int statPoints, out int talentPoints, out int banked)
        {
            int total = ShopConfig.Current.AscensionStatPoints(hero.tier);
            int room = Mathf.Max(0, ProgressionRules.StatCap - hero.might) + Mathf.Max(0, ProgressionRules.StatCap - hero.ego)
                     + Mathf.Max(0, ProgressionRules.StatCap - hero.education) + Mathf.Max(0, ProgressionRules.StatCap - hero.insight);
            room = Mathf.Max(0, room - Mathf.Max(0, hero.statPoints));
            statPoints = total;
            talentPoints = 0;
            banked = Mathf.Max(0, total - room);
        }

        /// <summary>The proficiency level the new quality starts with in the hero's preferred style, when that is higher than what they have (else -1).</summary>
        static int ProficiencyRaise(FighterData hero, FighterTier to, out string key)
        {
            key = null;
            if (!hero.hasPreferredClass) return -1;
            key = ProgressionRules.StyleKey(hero.preferredClass);
            int want = ProgressionRules.StartProfLevel(to);
            return ProgressionRules.ProfLevel(hero, key) < want ? want : -1;
        }

        /// <summary>Can this hero use this scroll right now? When not, why (a sentence for the player).</summary>
        public static bool CanAscend(FighterData hero, ShopItemDefinition item, out string why)
        {
            why = null;
            if (hero == null) { why = "You need a hero first."; return false; }
            if (!IsAscensionItem(item) || !item.forSale) { why = "That is not for sale."; return false; }
            if (hero.tier >= Top) { why = hero.displayName + " is already " + FighterTiers.Label(hero.tier) + ". Nothing higher is for sale yet."; return false; }
            if (item.ascendFrom != hero.tier) { why = "That scroll is for a " + FighterTiers.Label(item.ascendFrom) + " hero."; return false; }
            int cost = Cost(item);
            if (!GemWallet.CanAfford(cost)) { why = "Not enough Gems: " + cost + " needed, you have " + GemWallet.Gems + "."; return false; }
            return true;
        }

        /// <summary>What the step would do, for the "Ascend?" question and the shop row.</summary>
        public static string Preview(FighterData hero)
        {
            if (hero == null || hero.tier >= Top) return "";
            var to = StepUp(hero.tier);
            int stat, talent, banked;
            SplitPoints(hero, out stat, out talent, out banked);
            var parts = new List<string>();
            if (stat > 0) parts.Add("+" + stat + (stat == 1 ? " attribute point" : " attribute points") +
                                    (banked > 0 ? " (" + banked + " kept until the attribute maximum rises)" : ""));
            if (talent > 0) parts.Add("+" + talent + (talent == 1 ? " talent point" : " talent points"));
            string key;
            int prof = ProficiencyRaise(hero, to, out key);
            if (prof > 0) parts.Add(ProgressionRules.StyleLabel(key) + " proficiency to " + prof);
            return FighterTiers.Label(hero.tier) + "  >  " + FighterTiers.Label(to) + (parts.Count > 0 ? "\n" + string.Join(", ", parts.ToArray()) : "");
        }

        /// <summary>
        /// Takes the Gems and raises the hero one step. Returns false (nothing changes, no Gems taken) when it cannot be done.
        /// message is what to tell the player either way; titles are the ids of the legacy titles this step earned (Game.DeathLegacy).
        /// </summary>
        public static bool Ascend(FighterData hero, ShopItemDefinition item, out string message, out List<string> titles)
        {
            titles = new List<string>();
            if (!CanAscend(hero, item, out message)) return false;

            hero.EnsureAscensionHistory();                                  // records the original quality before it changes
            var from = hero.tier;
            var to = StepUp(from);
            int cost = Cost(item);
            int stat, talent, banked;
            SplitPoints(hero, out stat, out talent, out banked);
            string key;
            int prof = ProficiencyRaise(hero, to, out key);

            if (!GemWallet.TrySpend(cost)) { message = "Not enough Gems."; return false; }

            hero.tier = to;
            hero.statPoints += stat;
            if (talent > 0)
            {
                ProgressionRules.SyncTalentPoints(hero);                    // settle the level allowance first, as the Tome of Enlightenment does
                hero.talentPoints += talent;
                hero.talentPointsEarned += talent;
            }
            if (prof > 0) ProgressionRules.GrantProfLevel(hero, key, prof);

            hero.gemsInvested += cost;
            hero.ascensions.Add(new AscensionRecord
            {
                from = (int)from, to = (int)to, gems = cost, level = hero.level, fights = hero.fights,
                date = DateTime.UtcNow.ToString("yyyy-MM-dd")
            });
            hero.EnsureAscensionHistory();                                  // highest quality reached

            titles = global::Game.DeathLegacy.Award(hero, null, global::Game.LegacyTrigger.OnAscension);
            global::Game.GameEventSounds.Current.shopPurchase.Play();

            message = hero.displayName + " is now " + FighterTiers.Label(to) + "." +
                      (stat > 0 ? "  +" + stat + " attribute points to place." : "") +
                      (talent > 0 ? "  +" + talent + " talent points." : "");
            Debug.Log("[Shop] Ascension: " + hero.displayName + " " + FighterTiers.Label(from) + " > " + FighterTiers.Label(to) + " for " + cost + " Gems. Balance " + GemWallet.Gems);
            return true;
        }
    }
}

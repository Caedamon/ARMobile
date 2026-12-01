// File: Assets/Scripts/Economy/TomeEffects.cs
using Fighters;
using UnityEngine;

namespace Economy
{
    /// <summary>
    /// Reading a tome: the permanent improvements (Tome of Might / Ego / Education / Insight raise one attribute by 1, Tome of Enlightenment gives one talent point).
    /// This class only decides and changes the hero's numbers and uses the book up; it does not save the hero (the shop UI raises HeroChanged and the
    /// GameController saves) and it draws nothing.
    /// Tome of Mastery (+1 to a weapon proficiency of your choice) is NOT here yet: it needs a picker for the proficiency.
    /// </summary>
    public static class TomeEffects
    {
        /// <summary>Is this a book that is read (as opposed to a scroll that is armed before a fight)?</summary>
        public static bool IsReadable(ShopItemDefinition item)
        {
            return item != null && item.use == ItemUse.Instant &&
                   (item.effect == ItemEffectKind.PermanentStat || item.effect == ItemEffectKind.TalentPoint);
        }

        public static string StatName(TomeStat s)
        {
            switch (s)
            {
                case TomeStat.Ego:       return "Ego";
                case TomeStat.Education: return "Education";
                case TomeStat.Insight:   return "Insight";
                default:                 return "Might";
            }
        }

        static int Get(FighterData h, TomeStat s)
        {
            switch (s)
            {
                case TomeStat.Ego:       return h.ego;
                case TomeStat.Education: return h.education;
                case TomeStat.Insight:   return h.insight;
                default:                 return h.might;
            }
        }

        static void Set(FighterData h, TomeStat s, int v)
        {
            switch (s)
            {
                case TomeStat.Ego:       h.ego = v; break;
                case TomeStat.Education: h.education = v; break;
                case TomeStat.Insight:   h.insight = v; break;
                default:                 h.might = v; break;
            }
        }

        /// <summary>Can this hero read this tome right now? When not, why (a sentence for the player).</summary>
        public static bool CanRead(FighterData hero, ShopItemDefinition item, out string why)
        {
            why = null;
            if (!IsReadable(item)) { why = "That cannot be read."; return false; }
            if (hero == null) { why = "You need a hero to read it."; return false; }
            if (item.effect == ItemEffectKind.PermanentStat && Get(hero, item.stat) >= ProgressionRules.StatCap)
            {
                why = hero.displayName + "'s " + StatName(item.stat) + " is already at the maximum (" + ProgressionRules.StatCap + ").";
                return false;
            }
            return true;
        }

        /// <summary>What reading would do, for the "Read it?" question: "Might 5 -> 6".</summary>
        public static string Preview(FighterData hero, ShopItemDefinition item)
        {
            if (hero == null || !IsReadable(item)) return "";
            if (item.effect == ItemEffectKind.PermanentStat)
            {
                int now = Get(hero, item.stat);
                return StatName(item.stat) + "  " + now + "  >  " + Mathf.Min(ProgressionRules.StatCap, now + 1);
            }
            return "+1 talent point  (you have " + hero.talentPoints + ")";
        }

        /// <summary>
        /// Reads one tome of the given quality: raises the number and uses the book up. Returns false (nothing changes, nothing is used up) when the hero
        /// cannot read it or the player does not own it. message is what to tell the player either way.
        /// </summary>
        public static bool Read(FighterData hero, ShopItemDefinition item, ItemQuality quality, out string message)
        {
            if (!CanRead(hero, item, out message)) return false;
            if (Inventory.Count(item, quality) <= 0) { message = "You do not have that book."; return false; }

            if (item.effect == ItemEffectKind.PermanentStat)
            {
                int before = Get(hero, item.stat);
                if (!Inventory.TryRemove(item, quality)) { message = "You do not have that book."; return false; }
                Set(hero, item.stat, Mathf.Min(ProgressionRules.StatCap, before + 1));
                message = item.displayName + " read:  " + StatName(item.stat) + " " + before + " > " + Get(hero, item.stat) + ".";
                return true;
            }

            // Tome of Enlightenment: one more talent point. The level-based allowance is settled first so the extra point is never "caught up" later.
            ProgressionRules.SyncTalentPoints(hero);
            if (!Inventory.TryRemove(item, quality)) { message = "You do not have that book."; return false; }
            hero.talentPoints += 1;
            hero.talentPointsEarned += 1;
            message = item.displayName + " read:  +1 talent point (" + hero.talentPoints + " to spend).";
            return true;
        }
    }
}

// File: Assets/Scripts/Economy/GoldRewards.cs
using System.Collections.Generic;
using Fighters;
using UnityEngine;

namespace Economy
{
    /// <summary>How much Gold a fight pays. Every number is in the ShopConfig asset.</summary>
    public static class GoldRewards
    {
        /// <summary>What one defeated opponent is normally worth in Gold (before the fight type's factor). A Gold drop is a share of this.</summary>
        public static int ValueOf(FighterData hero, FighterData foe)
        {
            var cfg = ShopConfig.Current;
            if (hero == null || foe == null) return 0;
            float gap = Mathf.Clamp(1f + cfg.levelGapStep * (foe.level - hero.level), 0.5f, 2f);
            return Mathf.Max(0, Mathf.RoundToInt((cfg.baseGold + cfg.goldPerEnemyLevel * foe.level) * cfg.TierMul(foe.tier) * gap));
        }

        /// <summary>
        /// hero: the player's fighter. foes: everyone beaten (or fought). won: the hero's side won. heroFell: a team fight that was won although the hero went down.
        /// </summary>
        public static int ForFight(FightMode mode, FighterData hero, IList<FighterData> foes, bool won, bool heroFell)
        {
            var cfg = ShopConfig.Current;
            if (hero == null || foes == null || foes.Count == 0) return 0;

            float sum = 0f;
            int counted = 0;
            foreach (var foe in foes)
            {
                if (foe == null) continue;
                float gap = Mathf.Clamp(1f + cfg.levelGapStep * (foe.level - hero.level), 0.5f, 2f);
                sum += (cfg.baseGold + cfg.goldPerEnemyLevel * foe.level) * cfg.TierMul(foe.tier) * gap;
                counted++;
            }
            if (counted == 0) return 0;

            float factor;
            switch (mode)
            {
                case FightMode.Duel:            factor = won ? cfg.duelWinFactor : cfg.duelLossFactor; break;
                case FightMode.Boss:            factor = cfg.bossFactor; break;
                case FightMode.Group:
                case FightMode.GroupDeathMatch: factor = cfg.groupPerFoeFactor; break;
                case FightMode.LastHero:        factor = cfg.lastHeroPerFoeFactor; break;
                default:                        factor = cfg.deathMatchFactor; break;
            }

            // The finale (Boss, Group Death Match, Last Hero Standing) pays a flat amount when it is won.
            int flat = cfg.FinaleGold(mode);
            if (won && flat > 0)
                return Mathf.Max(0, Mathf.RoundToInt(heroFell ? flat * cfg.heroFellFactor : flat));

            float gold = sum * factor;
            if (mode != FightMode.Duel)
            {
                if (heroFell) gold *= cfg.heroFellFactor;
                else if (!won) gold *= cfg.defeatFactor;
            }
            return Mathf.Max(0, Mathf.RoundToInt(gold));
        }
    }
}

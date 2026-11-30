// File: Assets/Scripts/Economy/Resurrection.cs
using System;
using System.Collections.Generic;
using Fighters;
using Game;
using UnityEngine;

namespace Economy
{
    /// <summary>
    /// The Scroll of Resurrection: brings a fallen hero back. The hero returns exactly as he died (level, XP, stats, talents, weapon training,
    /// record), because the grave keeps a copy of the whole fighter taken at the moment of death. Graves from before that copy existed are
    /// rebuilt from what they recorded (name, model, tier, level, wins ...) with stats rolled up to that level.
    /// The grave stays in the Book as part of the hero's history, marked as resurrected, and the hero carries a list of his deaths.
    /// </summary>
    public static class Resurrection
    {
        public static ShopItemDefinition Scroll { get { return ShopConfig.Current.FindByEffect(ItemEffectKind.ResurrectHero); } }

        /// <summary>How many Scrolls of Resurrection the player owns.</summary>
        public static int ScrollsOwned
        {
            get { var s = Scroll; return s != null ? Inventory.Count(s) : 0; }
        }

        public static bool HasCandidates(SaveData save)
        {
            if (save == null || save.fallen == null) return false;
            foreach (var g in save.fallen) if (g != null && !g.resurrected) return true;
            return false;
        }

        /// <summary>Graves of heroes who can still be brought back.</summary>
        public static List<FallenFighter> Candidates(SaveData save)
        {
            var list = new List<FallenFighter>();
            if (save == null || save.fallen == null) return list;
            foreach (var g in save.fallen) if (g != null && !g.resurrected) list.Add(g);
            return list;
        }

        /// <summary>
        /// Uses one scroll on this grave and returns the living hero (null if it did not work: no scroll, or this grave was already used).
        /// The caller makes him the player's fighter and saves the game.
        /// </summary>
        public static FighterData Perform(SaveData save, FallenFighter grave, FighterCatalog catalog, System.Random rng)
        {
            var scroll = Scroll;
            if (save == null || grave == null || grave.resurrected || scroll == null) return null;

            // the scroll can be of any quality the item has; use the first one the player owns
            ItemQuality owned = ItemQuality.Normal;
            bool found = false;
            for (int i = 0; i < 3; i++)
                if (Inventory.Count(scroll, (ItemQuality)i) > 0) { owned = (ItemQuality)i; found = true; break; }
            if (!found) return null;

            FighterData hero = Rebuild(grave, catalog, rng ?? new System.Random());
            if (hero == null) return null;

            if (!Inventory.TryRemove(scroll, owned)) return null;
            grave.resurrected = true;
            hero.resurrections++;
            hero.streak = 0;                                          // the winning streak did not survive the grave
            if (hero.deathHistory.Count > 0) hero.deathHistory[hero.deathHistory.Count - 1].resurrected = true;
            Debug.Log("[Shop] " + hero.displayName + " is back from the grave (level " + hero.level + ").");
            return hero;
        }

        static FighterData Rebuild(FallenFighter g, FighterCatalog catalog, System.Random rng)
        {
            FighterData d;
            if (g.hasSnapshot && g.snapshot != null)
            {
                d = JsonUtility.FromJson<FighterData>(JsonUtility.ToJson(g.snapshot));     // a copy: the grave keeps its own
                if (d.deathHistory == null) d.deathHistory = new List<DeathNote>();
                return d;
            }

            // an old grave: only the headline numbers were kept
            d = FighterGenerator.Generate(catalog, FighterSide.Player, rng, g.level);
            d.displayName = g.displayName;
            d.modelId = g.modelId;
            d.tier = g.tier;
            ProgressionRules.ScaleToLevel(d, g.level, rng);
            d.wins = g.wins;
            d.fights = g.fights;
            d.bossesDefeated = g.bossesDefeated;
            d.bestStreak = g.bestStreak;
            ProgressionRules.SyncTalentPoints(d);
            d.deathHistory = new List<DeathNote>();
            d.deathHistory.Add(new DeathNote
            {
                killerName = g.killerName, killerLevel = g.killerLevel, heroLevel = g.level, fights = g.fights, mode = g.mode
            });
            return d;
        }
    }
}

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
    /// The hero's memorial stays in the Book (marked Resurrected) and keeps every record of every death; the hero carries the same history with him.
    /// When he dies again the new death is added to that same memorial (see GraveLedger), so the history only ever grows.
    /// What comes back is the whole fighter: identity, quality, attributes, level, experience, talents, titles and weapon proficiencies.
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

            // the memorial keeps (and is the source of) the history: the latest death is now marked as undone
            grave.EnsureHistory();
            grave.resurrected = true;
            var latest = grave.Latest;
            if (latest != null) latest.resurrected = true;
            if (string.IsNullOrEmpty(grave.heroId)) grave.heroId = hero.id;
            hero.id = grave.heroId;                                   // the same hero: his next death finds this memorial
            hero.deathHistory = FallenFighter.CopyRecords(grave.deaths);
            hero.resurrections = grave.TimesResurrected;              // times resurrected, counted from the records
            hero.streak = 0;                                          // the winning streak did not survive the grave
            DeathLegacy.Award(hero, grave, LegacyTrigger.OnResurrection);   // "The Returned" and whatever rules are added later
            Debug.Log("[Shop] " + hero.displayName + " is back from the grave (level " + hero.level + "). Fallen " + grave.TimesFallen + ", resurrected " + hero.resurrections + ".");
            return hero;
        }

        static FighterData Rebuild(FallenFighter g, FighterCatalog catalog, System.Random rng)
        {
            FighterData d;
            if (g.hasSnapshot && g.snapshot != null)
            {
                d = JsonUtility.FromJson<FighterData>(JsonUtility.ToJson(g.snapshot));     // a copy: the grave keeps its own
                if (d.deathHistory == null) d.deathHistory = new List<DeathRecord>();
                if (d.titles == null) d.titles = new List<string>();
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
            d.deathHistory = new List<DeathRecord>();     // filled from the memorial by Perform
            return d;
        }
    }
}

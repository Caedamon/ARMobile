// File: Assets/Scripts/Economy/ExpansionLoot.cs
using System;
using System.Collections.Generic;
using System.Text;
using Fighters;
using UnityEngine;
using Weaponary;

namespace Economy
{
    /// <summary>How often the player has seen a weapon carried by an Expansion enemy (Loot1). Saved in shop.json.</summary>
    [Serializable]
    public sealed class WeaponSighting
    {
        public string weaponId = "";   // the WeaponDefinition asset name (as in the stash)
        public int count;
    }

    /// <summary>
    /// Loot1: drops and blueprints in the Expansion Arena. Nothing is hidden, the player simply learns weapons by seeing them:
    ///  - Sightings: every enemy that spawns adds one sighting to each stash piece (ExpansionSettings.armouryWeapons, IsStashItem) whose model it
    ///    carries. At blueprintSightings the weapon becomes a known blueprint (for the future smithy; nothing is crafted yet).
    ///  - Drops: a defeated boss or champion, gold (Elite) or blue (High quality) enemy may drop a random GENERIC piece (IsGenericItem) with a
    ///    rolled quality. Collected during the battle, added to the stash on victory or extraction (lost on defeat unless keepDropsOnDefeat).
    /// Test battles collect and show everything but save nothing. All numbers are on ExpansionSettings (Loot).
    /// </summary>
    public static class ExpansionLoot
    {
        /// <summary>The pieces dropped in the battle being fought (not in the stash yet).</summary>
        public static readonly List<StashItem> PendingDrops = new List<StashItem>();
        static readonly Dictionary<string, int> PendingSightings = new Dictionary<string, int>();
        static bool _active;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { PendingDrops.Clear(); PendingSightings.Clear(); _active = false; }

        static ExpansionSettings S { get { return ExpansionSettings.Current; } }

        static List<WeaponSighting> Saved
        {
            get
            {
                var d = ShopState.Data;
                if (d.expansionSightings == null) d.expansionSightings = new List<WeaponSighting>();
                return d.expansionSightings;
            }
        }

        static List<string> Blueprints
        {
            get
            {
                var d = ShopState.Data;
                if (d.expansionBlueprints == null) d.expansionBlueprints = new List<string>();
                return d.expansionBlueprints;
            }
        }

        // ------------------------------------------------------------------ reading
        public static int Sightings(string weaponId)
        {
            if (string.IsNullOrEmpty(weaponId)) return 0;
            foreach (var w in Saved) if (w != null && w.weaponId == weaponId) return w.count;
            return 0;
        }

        public static bool IsBlueprint(string weaponId) { return !string.IsNullOrEmpty(weaponId) && Blueprints.Contains(weaponId); }

        /// <summary>"  -  Blueprint" or "  -  Seen 4/10" for a list row (empty when never seen).</summary>
        public static string Tag(WeaponDefinition w)
        {
            if (w == null) return "";
            if (IsBlueprint(w.name)) return "  -  Blueprint";
            int n = Sightings(w.name);
            int need = S != null ? Mathf.Max(1, S.blueprintSightings) : 10;
            return n > 0 ? "  -  Seen " + Mathf.Min(n, need) + "/" + need : "";
        }

        // ------------------------------------------------------------------ during a battle
        public static void BeginBattle()
        {
            PendingDrops.Clear();
            PendingSightings.Clear();
            _active = true;
        }

        /// <summary>An enemy has spawned holding this loadout: one sighting for each stash piece whose model it carries (once per enemy).</summary>
        public static void OnEnemySpawned(WeaponDefinition held)
        {
            var s = S;
            if (!_active || held == null || s == null || s.armouryWeapons == null) return;
            foreach (var w in s.armouryWeapons)
            {
                if (w == null || !w.IsStashItem || w.visualPrefab == null) continue;
                if (w.visualPrefab != held.visualPrefab && w.visualPrefab != held.offhandVisualPrefab) continue;
                int n;
                PendingSightings.TryGetValue(w.name, out n);
                PendingSightings[w.name] = n + 1;
            }
        }

        /// <summary>A defeated enemy: rolls for a drop (bosses and champions, gold and blue enemies; numbers on ExpansionSettings).</summary>
        public static void OnEnemyDefeated(FighterTier tier, bool bossOrChampion, System.Random rng)
        {
            var s = S;
            if (!_active || s == null || rng == null) return;
            float chance = bossOrChampion ? s.bossDropChance
                         : tier == FighterTier.Elite ? s.goldDropChance
                         : tier == FighterTier.HighQuality ? s.blueDropChance
                         : s.otherDropChance;
            if (chance <= 0f || rng.NextDouble() >= chance) return;

            var pool = new List<WeaponDefinition>();
            if (s.armouryWeapons != null)
                foreach (var w in s.armouryWeapons) if (w != null && w.IsGenericItem && !pool.Contains(w)) pool.Add(w);
            if (pool.Count == 0) return;
            var pick = pool[rng.Next(pool.Count)];
            var q = RollQuality(s, rng);
            PendingDrops.Add(new StashItem { weaponId = pick.name, quality = (int)q });
            Debug.Log("[Loot] Drop: " + pick.displayName + " (" + q + ") from a " + (bossOrChampion ? "boss/champion" : FighterTiers.Label(tier)) + " enemy.");
        }

        static WeaponQuality RollQuality(ExpansionSettings s, System.Random rng)
        {
            float a = Mathf.Max(0f, s.dropLowWeight), b = Mathf.Max(0f, s.dropNormalWeight), c = Mathf.Max(0f, s.dropMagicalWeight), d = Mathf.Max(0f, s.dropLegendaryWeight);
            float total = a + b + c + d;
            if (total <= 0f) return WeaponQuality.Normal;
            float r = (float)rng.NextDouble() * total;
            if (r < a) return WeaponQuality.Low;
            if (r < a + b) return WeaponQuality.Normal;
            if (r < a + b + c) return WeaponQuality.Magical;
            return WeaponQuality.Legendary;
        }

        // ------------------------------------------------------------------ the end of a battle
        /// <summary>
        /// Ends the battle's loot. save = false (test battle): nothing is kept. keepDrops = false (defeat): the drops are lost. Sightings are
        /// kept either way in a real battle. Returns the lines for the result screen (each starts with a new line; empty when nothing happened).
        /// </summary>
        public static string EndBattle(bool save, bool keepDrops)
        {
            var sb = new StringBuilder();
            var s = S;
            int need = s != null ? Mathf.Max(1, s.blueprintSightings) : 10;

            if (PendingDrops.Count > 0)
            {
                sb.Append(keepDrops || !save ? "\nLoot: " : "\nLoot lost with the battle: ");
                int shown = 0;
                foreach (var it in PendingDrops)
                {
                    if (shown == 5) { sb.Append(", and ").Append(PendingDrops.Count - 5).Append(" more"); break; }
                    var w = it.Weapon;
                    sb.Append(shown > 0 ? ", " : "").Append(w != null ? w.displayName : it.weaponId).Append(" (").Append(it.Quality).Append(")");
                    shown++;
                }
                if (save && keepDrops) Items().AddRange(PendingDrops);
            }

            var learned = new List<string>();
            foreach (var kv in PendingSightings)
            {
                int before = Sightings(kv.Key);
                int after = before + kv.Value;
                if (save)
                {
                    WeaponSighting rec = null;
                    foreach (var w in Saved) if (w != null && w.weaponId == kv.Key) { rec = w; break; }
                    if (rec == null) { rec = new WeaponSighting { weaponId = kv.Key }; Saved.Add(rec); }
                    rec.count = after;
                }
                if (after >= need && !IsBlueprint(kv.Key))
                {
                    if (save) Blueprints.Add(kv.Key);
                    var w = s != null ? s.ArmouryWeaponAny(kv.Key) : null;
                    learned.Add(w != null ? w.displayName : kv.Key);
                }
            }
            if (learned.Count > 0) sb.Append("\nBlueprint learned: ").Append(string.Join(", ", learned.ToArray()));

            if (save && (PendingDrops.Count > 0 || PendingSightings.Count > 0)) ShopState.Commit();
            Debug.Log("[Loot] Battle ends: " + PendingDrops.Count + " drops (" + (save && keepDrops ? "kept" : save ? "lost" : "test, not saved") + "), "
                      + PendingSightings.Count + " weapons seen, " + learned.Count + " blueprints learned" + (save ? "." : " (test, not saved)."));
            PendingDrops.Clear();
            PendingSightings.Clear();
            _active = false;
            return sb.ToString();
        }

        static List<StashItem> Items() { return ExpansionStash.Items; }

        // ------------------------------------------------------------------ testing (Misc3)
        /// <summary>
        /// Dev only: every stash piece on the Armoury list becomes a known blueprint (its sightings are raised to Blueprint Sightings). Saves
        /// shop.json and logs each one. Called by the camp's dev button and Tools > Kaiju > Expansion > Learn All Blueprints. Returns how many were new.
        /// </summary>
        public static int LearnAllBlueprints()
        {
            var s = S;
            if (s == null || s.armouryWeapons == null) return 0;
            int need = Mathf.Max(1, s.blueprintSightings), learned = 0;
            var sb = new StringBuilder();
            foreach (var w in s.armouryWeapons)
            {
                if (w == null || !w.IsStashItem || IsBlueprint(w.name)) continue;
                Blueprints.Add(w.name);
                WeaponSighting rec = null;
                foreach (var x in Saved) if (x != null && x.weaponId == w.name) { rec = x; break; }
                if (rec == null) { rec = new WeaponSighting { weaponId = w.name }; Saved.Add(rec); }
                rec.count = Mathf.Max(rec.count, need);
                sb.Append(learned > 0 ? ", " : "").Append(w.displayName);
                learned++;
            }
            if (learned > 0) ShopState.Commit();
            Debug.Log("[Loot] Dev: learned " + learned + " blueprints" + (learned > 0 ? ": " + sb : " (all known already).") + " Saved in shop.json.");
            return learned;
        }
    }
}

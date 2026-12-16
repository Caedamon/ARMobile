// File: Assets/Scripts/Economy/ShopState.cs
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Economy
{
    [Serializable]
    public sealed class InventoryEntry
    {
        public string itemId;
        public int quality;      // ItemQuality
        public int count;
    }

    /// <summary>What is saved: the Gold, the Gems and the items owned. Its own file, so it belongs to the player, not to one hero or one run.</summary>
    [Serializable]
    public sealed class ShopSave
    {
        public int version = 1;
        public bool initialised;     // the starting Gold has been given
        public int gold;
        public long totalEarned;
        public long totalSpent;
        // Gems: earn-only (boss victories). Old shop.json files have none of these and load with 0.
        public int gems;
        public long gemsEarned;
        public long gemsSpent;
        public List<InventoryEntry> items = new List<InventoryEntry>();
        // Archetypes bought for good (account-wide, by archetype ID; see ArchetypeUnlocks). Old shop.json files have none and load empty.
        public List<string> unlockedArchetypes = new List<string>();
        // Expansion Arena gear (Armoury1): every piece the player owns there, one entry per piece. Old shop.json files load empty.
        public List<StashItem> expansionStash = new List<StashItem>();
        public bool expansionStarterGiven;   // the one-off starter set has been given
        // Loot1: how often each weapon was seen on Expansion enemies, and the blueprints learned (ExpansionLoot). Old files load empty.
        public List<WeaponSighting> expansionSightings = new List<WeaponSighting>();
        public List<string> expansionBlueprints = new List<string>();
    }

    /// <summary>shop.json in the persistent data folder (like codex.json), separate from the run save.</summary>
    public static class ShopStore
    {
        static string FilePath { get { return Path.Combine(Application.persistentDataPath, "shop.json"); } }

        public static ShopSave Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var s = JsonUtility.FromJson<ShopSave>(File.ReadAllText(FilePath));
                    if (s != null)
                    {
                        if (s.items == null) s.items = new List<InventoryEntry>();
                        if (s.expansionStash == null) s.expansionStash = new List<StashItem>();
                        if (s.expansionSightings == null) s.expansionSightings = new List<WeaponSighting>();
                        if (s.expansionBlueprints == null) s.expansionBlueprints = new List<string>();
                        if (s.gems < 0) s.gems = 0;
                        return s;
                    }
                }
            }
            catch (Exception e) { Debug.LogWarning("[Shop] Could not read the shop file: " + e.Message); }
            return new ShopSave();
        }

        public static void Save(ShopSave s)
        {
            try { File.WriteAllText(FilePath, JsonUtility.ToJson(s, true)); }
            catch (Exception e) { Debug.LogWarning("[Shop] Could not write the shop file: " + e.Message); }
        }

        public static void Delete()
        {
            try { if (File.Exists(FilePath)) File.Delete(FilePath); }
            catch (Exception e) { Debug.LogWarning("[Shop] Could not delete the shop file: " + e.Message); }
        }
    }

    /// <summary>The loaded shop save, shared by Wallet and Inventory. Anything that changes it calls Commit (saves and tells the screens).</summary>
    public static class ShopState
    {
        static ShopSave _data;

        /// <summary>Gold, Gems or items changed (the shop screens listen to update their numbers).</summary>
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _data = null; Changed = null; }

        public static ShopSave Data
        {
            get
            {
                if (_data == null)
                {
                    _data = ShopStore.Load();
                    if (!_data.initialised)
                    {
                        _data.initialised = true;
                        _data.gold = Mathf.Max(0, ShopConfig.Current.startingGold);
                        ShopStore.Save(_data);
                    }
                }
                return _data;
            }
        }

        public static void Commit()
        {
            ShopStore.Save(Data);
            if (Changed != null) Changed();
        }

        /// <summary>Forgets everything (new game with 'reset shop' on, or the testing menu).</summary>
        public static void ResetAll()
        {
            // Bought archetypes are permanent purchases: they survive a shop reset (Tools > Kaiju > Expansion > Reset Archetype Unlocks clears them).
            var keep = Data.unlockedArchetypes != null ? new List<string>(Data.unlockedArchetypes) : null;
            ShopStore.Delete();
            _data = null;
            var d = Data;      // reloads: empty, with the starting Gold
            if (keep != null && keep.Count > 0) { d.unlockedArchetypes = new List<string>(keep); ShopStore.Save(d); }
            if (Changed != null) Changed();
        }
    }

    /// <summary>The Gold balance.</summary>
    public static class Wallet
    {
        public static int Gold { get { return ShopState.Data.gold; } }

        public static bool CanAfford(int amount) { return amount <= 0 || ShopState.Data.gold >= amount; }

        public static void Add(int amount, string reason = null)
        {
            if (amount <= 0) return;
            var d = ShopState.Data;
            long sum = (long)d.gold + amount;
            d.gold = (int)Math.Min(sum, ShopConfig.Current.maxGold);
            d.totalEarned += amount;
            ShopState.Commit();
            if (!string.IsNullOrEmpty(reason)) Debug.Log("[Shop] +" + amount + " Gold (" + reason + "). Balance " + d.gold);
        }

        /// <summary>Takes the Gold if there is enough. Returns false (and changes nothing) otherwise.</summary>
        public static bool TrySpend(int amount)
        {
            if (amount < 0) return false;
            var d = ShopState.Data;
            if (d.gold < amount) return false;
            d.gold -= amount;
            d.totalSpent += amount;
            ShopState.Commit();
            return true;
        }
    }

    /// <summary>The items the player owns: how many of each item and quality.</summary>
    public static class Inventory
    {
        public struct Owned
        {
            public ShopItemDefinition item;
            public ItemQuality quality;
            public int count;
        }

        static InventoryEntry Find(string id, ItemQuality q, bool create)
        {
            var list = ShopState.Data.items;
            foreach (var e in list) if (e != null && e.itemId == id && e.quality == (int)q) return e;
            if (!create) return null;
            var made = new InventoryEntry { itemId = id, quality = (int)q, count = 0 };
            list.Add(made);
            return made;
        }

        public static int Count(ShopItemDefinition item, ItemQuality q)
        {
            if (item == null) return 0;
            var e = Find(item.Id, q, false);
            return e != null ? Mathf.Max(0, e.count) : 0;
        }

        /// <summary>All qualities together.</summary>
        public static int Count(ShopItemDefinition item)
        {
            int n = 0;
            for (int i = 0; i < 3; i++) n += Count(item, (ItemQuality)i);
            return n;
        }

        public static bool IsFull(ShopItemDefinition item, ItemQuality q)
        {
            return Count(item, q) >= ShopConfig.Current.maxStack;
        }

        /// <summary>Adds one (or more). Returns false when the stack is full. Does not save: the caller commits.</summary>
        public static bool AddNoCommit(ShopItemDefinition item, ItemQuality q, int amount = 1)
        {
            if (item == null || amount <= 0) return false;
            if (Count(item, q) + amount > ShopConfig.Current.maxStack) return false;
            Find(item.Id, q, true).count += amount;
            return true;
        }

        /// <summary>Takes one (or more) away. Returns false when the player does not own that many.</summary>
        public static bool TryRemove(ShopItemDefinition item, ItemQuality q, int amount = 1)
        {
            if (item == null || amount <= 0) return false;
            var e = Find(item.Id, q, false);
            if (e == null || e.count < amount) return false;
            e.count -= amount;
            if (e.count <= 0) ShopState.Data.items.Remove(e);
            ShopState.Commit();
            return true;
        }

        /// <summary>Everything owned, in catalog order. Items that are no longer in the catalog are skipped (but kept in the save).</summary>
        public static List<Owned> All(Func<ShopItemDefinition, bool> filter = null)
        {
            var result = new List<Owned>();
            var cfg = ShopConfig.Current;
            if (cfg.catalog == null) return result;
            foreach (var item in cfg.catalog)
            {
                if (item == null || (filter != null && !filter(item))) continue;
                for (int i = 0; i < 3; i++)
                {
                    int n = Count(item, (ItemQuality)i);
                    if (n > 0) result.Add(new Owned { item = item, quality = (ItemQuality)i, count = n });
                }
            }
            return result;
        }

        public static bool HasAny(ItemUse use)
        {
            return All(i => i.use == use).Count > 0;
        }
    }
}

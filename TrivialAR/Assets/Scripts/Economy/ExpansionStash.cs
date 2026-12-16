// File: Assets/Scripts/Economy/ExpansionStash.cs
using System;
using System.Collections.Generic;
using Fighters;
using UnityEngine;
using Weaponary;

namespace Economy
{
    /// <summary>One piece of Expansion Arena gear the player owns. Its own uid, so two pieces of the same weapon are two items.</summary>
    [Serializable]
    public sealed class StashItem
    {
        public string uid = Guid.NewGuid().ToString("N");
        public string weaponId = "";   // the WeaponDefinition asset name (ExpansionSettings.ArmouryWeapon)
        public int quality;            // WeaponQuality

        public WeaponQuality Quality { get { return (WeaponQuality)Mathf.Clamp(quality, 0, 3); } }
        public WeaponDefinition Weapon { get { return ExpansionSettings.Current.ArmouryWeapon(weaponId); } }
    }

    /// <summary>
    /// The Expansion Arena stash (Armoury1): every piece of gear the player owns there, saved in shop.json with the Gold (it belongs to the
    /// player, not to one hero or one run). Which hero holds which piece is saved on the heroes (FighterData.expansionMainItem /
    /// expansionOffItem), so a piece is free again as soon as its hero is no longer alive in the roster.
    /// </summary>
    public static class ExpansionStash
    {
        public static List<StashItem> Items
        {
            get
            {
                var d = ShopState.Data;
                if (d.expansionStash == null) d.expansionStash = new List<StashItem>();
                return d.expansionStash;
            }
        }

        public static StashItem Find(string uid)
        {
            if (string.IsNullOrEmpty(uid)) return null;
            foreach (var i in Items) if (i != null && i.uid == uid) return i;
            return null;
        }

        /// <summary>Adds one piece (not saved until ShopState.Commit).</summary>
        public static StashItem Add(WeaponDefinition weapon, WeaponQuality quality)
        {
            if (weapon == null) return null;
            if (!weapon.IsStashItem)
            {
                Debug.LogWarning("[Armoury] " + weapon.name + " is a character's own weapon or boss gear: it never goes into the stash.");
                return null;
            }
            var item = new StashItem { weaponId = weapon.name, quality = (int)quality };
            Items.Add(item);
            return item;
        }

        /// <summary>
        /// Removes every piece that can no longer be a stash item: a character's own weapon (the Space Ranger's rifle), boss gear, or
        /// a piece the Armoury list no longer knows (it could never be equipped). Logs each one; nothing replaces them. Returns how many went.
        /// Heroes who held one lose it from that hand when the Armoury tidies up (GameController.GearSanitize).
        /// </summary>
        public static int PurgeNonGeneric()
        {
            var list = Items;
            int removed = 0;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var it = list[i];
                if (it == null) { list.RemoveAt(i); continue; }
                var w = ExpansionSettings.Current.ArmouryWeaponAny(it.weaponId);
                if (w != null && w.IsStashItem) continue;
                Debug.Log("[Armoury] Removed '" + it.weaponId + "' (" + it.Quality + ") from the Expansion stash: " +
                          (w == null ? "not on the Armoury Weapons list." : "a character's own weapon, not a stash item."));
                list.RemoveAt(i);
                removed++;
            }
            if (removed > 0) ShopState.Commit();
            return removed;
        }

        /// <summary>
        /// The one-off starter set (ExpansionSettings.starterStash), the first time the Expansion Arena is opened. Returns how many pieces
        /// were given (0 when it was given before, or when the list is still empty: then it is tried again next time).
        /// </summary>
        public static int GiveStarterOnce(ExpansionSettings s)
        {
            var d = ShopState.Data;
            if (d.expansionStarterGiven || s == null || s.starterStash == null) return 0;
            int n = 0;
            foreach (var st in s.starterStash) if (st != null && st.weapon != null && Add(st.weapon, st.quality) != null) n++;
            if (n == 0) return 0;
            d.expansionStarterGiven = true;
            ShopState.Commit();
            return n;
        }
    }
}

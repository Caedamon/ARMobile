// File: Assets/Scripts/Economy/ShopItemDefinition.cs
using System;
using UnityEngine;
using Weaponary;

namespace Economy
{
    /// <summary>The quality of a consumable. Same three names and colours as the weapon qualities (WeaponQualityConfig).</summary>
    public enum ItemQuality { Normal = 0, Magical = 1, Legendary = 2 }

    /// <summary>What an item does. Only the first five are built; the rest are reserved names for later (nothing uses them yet).</summary>
    public enum ItemEffectKind
    {
        None = 0,
        ResurrectHero,       // brings a fallen hero back (used on the fighter selection screen)
        DamageReduction,     // takes less damage for one fight   (Scroll of Shielding)
        DamageBoost,         // deals more damage for one fight   (Scroll of Empowerment)
        HealthRegen,         // heals a share of max health per second for one fight   (Scroll of Regeneration)

        // reserved for later
        PermanentStat,
        TalentPoint,
        FighterQualityUpgrade,
        WeaponScroll,
        CodexFragment
    }

    /// <summary>When and how an item is used.</summary>
    public enum ItemUse
    {
        BeforeEncounter,     // selected before a fight, used up when the fight begins, gone when it ends
        OnFallenHero,        // used on a fallen hero (Resurrection)
        Instant              // used straight away (future: permanent stat points, talent points ...)
    }

    /// <summary>Which tab of the shop an item is listed under. Only Scrolls for now.</summary>
    public enum ShopCategory { Scrolls = 0 }

    /// <summary>The numbers of one quality of an item. All of them can be changed in the item asset.</summary>
    [Serializable]
    public sealed class ItemVariant
    {
        [Tooltip("Is this quality for sale? Untick the ones an item does not have.")]
        public bool offered = true;
        [Tooltip("Price in Gold.")]
        [Min(0)] public int price = 100;
        [Tooltip("How strong the effect is. A share: 0.25 = 25% less damage taken / 25% more damage / 25% of max health per second.")]
        public float strength = 0.25f;
        [Tooltip("Seconds the effect lasts. 0 = the whole fight.")]
        [Min(0f)] public float durationSeconds = 0f;
    }

    /// <summary>
    /// One thing that can be bought in the shop. A ScriptableObject, so every price and strength is edited in the asset
    /// (Assets/Data/Shop/Items). The shop lists the items of the ShopConfig catalog.
    /// </summary>
    [CreateAssetMenu(fileName = "ShopItem", menuName = "Kaiju/Shop Item")]
    public sealed class ShopItemDefinition : ScriptableObject
    {
        [Tooltip("Stable id used in the save file. Never change it after players own the item.")]
        public string itemId = "";
        public string displayName = "Scroll";
        [TextArea(2, 5)]
        [Tooltip("{0} is replaced by the strength in percent (25), {1} by the duration in seconds (empty when the effect lasts the whole fight).")]
        public string description = "";
        public Sprite icon;
        public ShopCategory category = ShopCategory.Scrolls;
        public int sortOrder = 0;

        [Header("What it does")]
        public ItemEffectKind effect = ItemEffectKind.None;
        public ItemUse use = ItemUse.BeforeEncounter;

        [Header("Qualities (Normal, Magical, Legendary)")]
        public ItemVariant[] variants = DefaultVariants();

        public string Id { get { return string.IsNullOrEmpty(itemId) ? name : itemId; } }

        public static ItemVariant[] DefaultVariants()
        {
            return new[]
            {
                new ItemVariant { offered = true,  price = 200,  strength = 0.25f },
                new ItemVariant { offered = true,  price = 600,  strength = 0.50f },
                new ItemVariant { offered = true,  price = 1800, strength = 0.75f }
            };
        }

        void EnsureVariants()
        {
            if (variants != null && variants.Length == 3) return;
            var fresh = DefaultVariants();
            if (variants != null) for (int i = 0; i < fresh.Length && i < variants.Length; i++) fresh[i] = variants[i];
            variants = fresh;
        }

        public ItemVariant Variant(ItemQuality q)
        {
            EnsureVariants();
            return variants[Mathf.Clamp((int)q, 0, 2)];
        }

        public bool Offers(ItemQuality q) { var v = Variant(q); return v != null && v.offered; }

        public int OfferedCount
        {
            get { int n = 0; for (int i = 0; i < 3; i++) if (Offers((ItemQuality)i)) n++; return n; }
        }

        /// <summary>The first quality that is for sale (Normal for most items).</summary>
        public ItemQuality FirstOffered
        {
            get { for (int i = 0; i < 3; i++) if (Offers((ItemQuality)i)) return (ItemQuality)i; return ItemQuality.Normal; }
        }

        public int Price(ItemQuality q) { return Mathf.Max(0, Variant(q).price); }

        /// <summary>The description with the numbers of this quality filled in.</summary>
        public string Describe(ItemQuality q)
        {
            if (string.IsNullOrEmpty(description)) return "";
            var v = Variant(q);
            string percent = Mathf.RoundToInt(v.strength * 100f).ToString();
            string secs = v.durationSeconds > 0.01f ? Mathf.RoundToInt(v.durationSeconds).ToString() : "";
            try { return string.Format(description, percent, secs); }
            catch (FormatException) { return description; }
        }

        /// <summary>"Scroll of Shielding" or "Scroll of Shielding (Magical)" for items that have qualities.</summary>
        public string FullName(ItemQuality q)
        {
            return OfferedCount > 1 ? displayName + " (" + ItemQualities.Label(q) + ")" : displayName;
        }
    }

    /// <summary>Names and colours of the item qualities. The colours are the weapon quality colours, so a Magical scroll is the same blue as a Magical sword.</summary>
    public static class ItemQualities
    {
        public static WeaponQuality AsWeaponQuality(ItemQuality q)
        {
            switch (q)
            {
                case ItemQuality.Magical:   return WeaponQuality.Magical;
                case ItemQuality.Legendary: return WeaponQuality.Legendary;
                default:                    return WeaponQuality.Normal;
            }
        }

        public static Color Colour(ItemQuality q) { return WeaponQualityConfig.Current.Get(AsWeaponQuality(q)).colour; }

        public static string Label(ItemQuality q)
        {
            var t = WeaponQualityConfig.Current.Get(AsWeaponQuality(q));
            return string.IsNullOrEmpty(t.shortLabel) ? t.label : t.shortLabel;
        }
    }
}

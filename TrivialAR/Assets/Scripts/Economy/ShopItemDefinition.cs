// File: Assets/Scripts/Economy/ShopItemDefinition.cs
using System;
using Fighters;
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
        FighterQualityUpgrade,   // hero ascension: one quality step, paid in Gems, applied at once (Economy.Ascension). Never in the inventory.
        WeaponScroll,
        CodexFragment,

        // names for the planned catalogue (see claude/shop-catalogue.md in the project). Nothing implements these yet: such items are made with Shop Availability OFF
        LifeSteal, SpeedBoost, DodgeBoost, DeathDefiance,
        RefundAttributePoints, RefundTalentPoints, ExperienceBoost, ProficiencyBoost, GoldBoost,
        RevealModifiers, WeaponSpawn
    }

    /// <summary>What the item is for (information, and how the shop can be sorted or filtered later).</summary>
    public enum ItemGroup { Combat, Attributes, Restoration, Experience, Knowledge, Weapons }

    /// <summary>How long the effect lasts.</summary>
    public enum ItemDuration { OneFight, ThreeFights, Permanent, Instant }

    /// <summary>What the item is used on.</summary>
    public enum ItemTarget { CurrentHero, FallenHero, Archetype, WeaponCategory, WeaponProficiency, Player }

    /// <summary>When and how an item is used.</summary>
    public enum ItemUse
    {
        BeforeEncounter,     // selected before a fight, used up when the fight begins, gone when it ends
        OnFallenHero,        // used on a fallen hero (Resurrection)
        Instant              // used straight away (future: permanent stat points, talent points ...)
    }

    /// <summary>Which of the four attributes a stat tome raises (only used by items whose effect is Permanent Stat).</summary>
    public enum TomeStat { Might = 0, Ego = 1, Education = 2, Insight = 3 }

    /// <summary>Which tab of the shop an item is listed under: Scrolls (single-use magic), Books (tomes: permanent improvements, read from the Owned tab or the AR sheet)
    /// or Ascension (hero quality steps, paid in Gems: see Economy.Ascension).</summary>
    public enum ShopCategory { Scrolls = 0, Books = 1, Ascension = 2 }

    /// <summary>What an item is paid with. Gems are earn-only and buy nothing but quality upgrades (ascension now, skill books later).</summary>
    public enum ShopCurrency { Gold = 0, Gems = 1 }

    /// <summary>The numbers of one quality of an item. All of them can be changed in the item asset.</summary>
    [Serializable]
    public sealed class ItemVariant
    {
        [Tooltip("Is this quality for sale? Untick the ones an item does not have.")]
        public bool offered = true;
        [Tooltip("Price, in the item's Currency (Gold for almost everything; Gems for ascension scrolls).")]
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
        [Tooltip("An existing skill icon (nothing is copied). Every quality of an item uses the same icon.")]
        public Sprite icon;
        [Tooltip("Scrolls: single-use magic. Books: consumable knowledge and permanent improvements.")]
        public ShopCategory category = ShopCategory.Scrolls;
        public int sortOrder = 0;

        [Header("Texts: lore, effect and Murray are kept apart on purpose")]
        [TextArea(2, 5)]
        [Tooltip("What it IS, in the universe: the factual description. Never sarcastic: the player must be able to understand what they buy.")]
        public string loreDescription = "";
        [TextArea(2, 5)]
        [Tooltip("What it DOES, in plain words, including how long it lasts. {0} is replaced by the strength in percent (25), {1} by the duration in seconds (empty when the effect lasts the whole fight).")]
        public string description = "";
        [TextArea(1, 3)]
        [Tooltip("Murray's completely unnecessary opinion. One is picked when the item is looked at (never the same twice in a row). Three or more per item is the plan.")]
        public string[] murrayComments = new string[0];

        [Header("Shop")]
        [Tooltip("How likely this item is to be the one a defeated opponent drops (relative to the others). -1 = the Shop Config's default; 0 = never drops. The Scroll of Resurrection always uses the (much lower) Shop Config value.")]
        public float dropWeight = -1f;
        [Tooltip("Off = the item exists as data but is not sold yet (its effect is not built). Items that are off are invisible in both shops.")]
        public bool forSale = true;
        public ItemGroup group = ItemGroup.Combat;
        [Tooltip("Optional: a model for the AR shelf (a scroll or book model). Empty = the stall's own scroll model, or its book models for items in the Books category.")]
        public GameObject arPrefab;

        [Header("Rules (information for now; the effect code and the shop service enforce what they enforce)")]
        public ItemDuration durationKind = ItemDuration.OneFight;
        public ItemTarget target = ItemTarget.CurrentHero;
        [Tooltip("Can several be owned? (Owning 20 Scrolls of Shielding is fine.)")]
        public bool stackable = true;
        [Tooltip("Can several of them be ACTIVE at once? (20 Shielding scrolls at the same time is not.)")]
        public bool effectStackable = false;
        [Tooltip("What must be true to use it, in words (for example: the archetype's lore must be fully discovered).")]
        public string usageRequirement = "";

        [Header("What it does")]
        public ItemEffectKind effect = ItemEffectKind.None;
        public ItemUse use = ItemUse.BeforeEncounter;
        [Tooltip("Stat tomes (Effect = Permanent Stat): the attribute that is raised by 1 when the tome is read. Ignored by every other item.")]
        public TomeStat stat = TomeStat.Might;

        [Header("Gems (ascension scrolls only)")]
        [Tooltip("Gold for every ordinary item. Gems: only quality upgrades. A Gem item is never sold for Gold, never drops, never goes in the inventory and is not on the AR shelf.")]
        public ShopCurrency currency = ShopCurrency.Gold;
        [Tooltip("Ascension scrolls (Effect = Fighter Quality Upgrade): the quality a hero must have to use this scroll. It raises them one step. Ignored by every other item.")]
        public FighterTier ascendFrom = FighterTier.Pathetic;

        [Header("Qualities (Normal, Magical, Legendary)")]
        public ItemVariant[] variants = DefaultVariants();

        public string Id { get { return string.IsNullOrEmpty(itemId) ? name : itemId; } }

        /// <summary>Paid in Gems (an ascension scroll). Such items are kept out of every Gold path: buying, drops, inventory, the AR shelf.</summary>
        public bool PaidInGems { get { return currency == ShopCurrency.Gems; } }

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

        /// <summary>Is this quality for sale? An item with Shop Availability off offers nothing, so both shops simply skip it.</summary>
        public bool Offers(ItemQuality q) { var v = Variant(q); return forSale && v != null && v.offered; }

        public string LoreText { get { return loreDescription ?? ""; } }

        /// <summary>One of Murray's own comments on this item (null if it has none). Never the one before, when there is a choice.</summary>
        public string PickComment(System.Random rng, ref int lastIndex)
        {
            if (murrayComments == null) return null;
            int n = 0;
            for (int i = 0; i < murrayComments.Length; i++) if (!string.IsNullOrWhiteSpace(murrayComments[i])) n++;
            if (n == 0) return null;
            int pick = rng.Next(n);
            if (n > 1 && pick == lastIndex) pick = (pick + 1 + rng.Next(n - 1)) % n;
            lastIndex = pick;
            for (int i = 0, seen = 0; i < murrayComments.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(murrayComments[i])) continue;
                if (seen == pick) return murrayComments[i];
                seen++;
            }
            return null;
        }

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

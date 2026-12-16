// File: Assets/Scripts/Editor/AscensionSetup.cs
using System.Collections.Generic;
using System.IO;
using System.Text;
using Economy;
using Fighters;
using UnityEditor;
using UnityEngine;

namespace KaijuTools
{
    /// <summary>
    /// Tools > Kaiju > Shop > Set Up Ascension Scrolls. Safe to run again.
    ///  1. makes the three ascension scrolls as shop items (Assets/Data/Shop/Items), paid in Gems, category Ascension, and adds them to the Shop Config catalog:
    ///     Scroll of Awakening (Pathetic > Normal, 1 Gem), Scroll of Refinement (Normal > High Quality, 3), Scroll of Ascension (High Quality > Elite, 5),
    ///  2. gives each an icon when it has none (the Scroll of Empowerment picture, else the Scroll of Resurrection's icon),
    ///  3. nothing that already exists is overwritten: prices, texts and the rules you changed stay. Currency, effect and category are always put back,
    ///     because a Gem item that slipped into the Gold paths would be sold for Gold.
    /// The Scroll of Transcendence (Elite > Legendary, 10 Gems) is not made: Legendary is expansion content and not in the game yet.
    /// </summary>
    public static class AscensionSetup
    {
        const string ItemDir = "Assets/Data/Shop/Items";
        const string ConfigPath = "Assets/Resources/ShopConfig.asset";
        const string IconPath = "Assets/Scripts/Art/Shop/Icons/ScrollOfEmpowerment.png";

        sealed class Step
        {
            public string file, id, name, lore;
            public FighterTier from;
            public int gems, sort;
            public string[] murray;
        }

        static readonly Step[] Steps =
        {
            new Step
            {
                file = "ScrollOfAwakening", id = "ascend_awakening", name = "Scroll of Awakening", from = FighterTier.Pathetic, gems = 1, sort = 500,
                lore = "A scroll that stirs what lies dormant in a warrior. It changes nothing they have earned; it only lets them become more than they were born as.",
                murray = new[]
                {
                    "Well, there's nowhere to go but up, is there?",
                    "One Gem to stop being Pathetic. I have seen worse bargains. I have sold most of them.",
                    "Everyone starts somewhere. Yours started rather low."
                }
            },
            new Step
            {
                file = "ScrollOfRefinement", id = "ascend_refinement", name = "Scroll of Refinement", from = FighterTier.Normal, gems = 3, sort = 510,
                lore = "Refines a capable fighter into an exceptional one. Everything the hero has learned and earned is kept.",
                murray = new[]
                {
                    "From painfully average to moderately impressive.",
                    "Normal is such a dreary word. Let us fix that.",
                    "Three Gems. Refinement was never cheap. Ask my tailor."
                }
            },
            new Step
            {
                file = "ScrollOfAscension", id = "ascend_ascension", name = "Scroll of Ascension", from = FighterTier.HighQuality, gems = 5, sort = 520,
                lore = "Raises an accomplished warrior to the ranks of the elite. Name, history and scars all remain; only the ceiling moves.",
                murray = new[]
                {
                    "You are beginning to resemble someone worthy of my company.",
                    "Elite. A word I use about myself rather often.",
                    "Five Gems for greatness. I would charge more, but I am feeling generous. Briefly."
                }
            },
        };

        [MenuItem("Tools/Kaiju/Shop/Set Up Ascension Scrolls")]
        static void Menu()
        {
            var log = new StringBuilder();
            Selection.activeObject = null;
            Run(log);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Shop] Ascension scrolls.\n" + log);
        }

        public static void Run(StringBuilder log)
        {
            Directory.CreateDirectory(ItemDir);
            AssetDatabase.Refresh();

            var cfg = AssetDatabase.LoadAssetAtPath<ShopConfig>(ConfigPath);
            if (cfg == null) { log.AppendLine("  No " + ConfigPath + ": run Tools > Kaiju > Shop > Set Up Shop first, then this again."); return; }
            if (cfg.catalog == null) cfg.catalog = new List<ShopItemDefinition>();

            var icon = AssetDatabase.LoadAssetAtPath<Sprite>(IconPath);
            if (icon == null)
            {
                var res = cfg.FindByEffect(ItemEffectKind.ResurrectHero);
                if (res != null) icon = res.icon;
            }

            foreach (var s in Steps)
            {
                string path = ItemDir + "/" + s.file + ".asset";
                var item = AssetDatabase.LoadAssetAtPath<ShopItemDefinition>(path);
                bool created = false;
                if (item == null)
                {
                    item = ScriptableObject.CreateInstance<ShopItemDefinition>();
                    AssetDatabase.CreateAsset(item, path);
                    created = true;

                    // only when new, so a price or rule you changed later is never put back
                    item.itemId = s.id;
                    item.sortOrder = s.sort;
                    item.use = ItemUse.Instant;
                    item.group = ItemGroup.Attributes;
                    item.durationKind = ItemDuration.Permanent;
                    item.target = ItemTarget.CurrentHero;
                    item.stackable = false;
                    item.effectStackable = false;
                    item.forSale = true;
                    item.variants = new[]
                    {
                        new ItemVariant { offered = true,  price = s.gems, strength = 0f, durationSeconds = 0f },
                        new ItemVariant { offered = false, price = s.gems, strength = 0f, durationSeconds = 0f },
                        new ItemVariant { offered = false, price = s.gems, strength = 0f, durationSeconds = 0f },
                    };
                }

                // always: what keeps it out of the Gold paths (buying, drops, inventory, AR shelf)
                item.currency = ShopCurrency.Gems;
                item.effect = ItemEffectKind.FighterQualityUpgrade;
                item.category = ShopCategory.Ascension;
                item.ascendFrom = s.from;
                item.dropWeight = 0f;

                // texts: only filled in when empty
                if (string.IsNullOrEmpty(item.displayName) || item.displayName == "Scroll") item.displayName = s.name;
                if (string.IsNullOrEmpty(item.loreDescription)) item.loreDescription = s.lore;
                if (string.IsNullOrEmpty(item.description)) item.description = "Raises your active hero from " + FighterTiers.Label(s.from) + " to the next quality. Nothing is rerolled.";
                if (item.murrayComments == null || item.murrayComments.Length == 0) item.murrayComments = s.murray;
                if (string.IsNullOrEmpty(item.usageRequirement)) item.usageRequirement = "The active hero is " + FighterTiers.Label(s.from) + ".";
                if (item.icon == null && icon != null) item.icon = icon;
                EditorUtility.SetDirty(item);

                bool added = false;
                if (!cfg.catalog.Contains(item)) { cfg.catalog.Add(item); added = true; }
                log.AppendLine("  " + s.name + ": " + (created ? "created" : "already there") + (added ? ", added to the shop" : "") +
                               " (" + item.Price(ItemQuality.Normal) + " Gems, " + FighterTiers.Label(s.from) + " and up one step).");
            }
            EditorUtility.SetDirty(cfg);
            AssetDatabase.SaveAssets();
            if (icon == null) log.AppendLine("  No icon found (" + IconPath + "): set one on the three assets by hand.");
        }
    }
}

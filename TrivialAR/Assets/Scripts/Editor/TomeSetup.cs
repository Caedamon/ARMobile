// File: Assets/Scripts/Editor/TomeSetup.cs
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
    /// Tools > Kaiju > Shop > Set Up Tomes. Safe to run again.
    ///  1. makes the five tomes as shop items (Assets/Data/Shop/Items) and adds them to the catalog of the Shop Config:
    ///     Tome of Might, Ego, Education, Insight (+1 of that attribute, 500 Gold each) and Tome of Enlightenment (+1 talent point, 1000 Gold),
    ///  2. gives them their skill icons (the same lookup Set Up Murray uses),
    ///  3. makes the Scroll of Resurrection Legendary (same 10,000 Gold; what Set Up Item Texts does),
    ///  4. nothing that already exists is overwritten: prices, texts and drop weights you changed stay.
    /// Tome of Mastery (+1 weapon proficiency of your choice) is not made: it needs a picker for the proficiency.
    /// </summary>
    public static class TomeSetup
    {
        const string ItemDir = "Assets/Data/Shop/Items";
        const string ConfigPath = "Assets/Resources/ShopConfig.asset";

        sealed class Tome
        {
            public string file, id, name;
            public ItemEffectKind effect;
            public TomeStat stat;
            public int price, sort;
            public float dropWeight;
            public string lore, effectText, requirement;
            public string[] murray;
        }

        static readonly Tome[] Tomes =
        {
            new Tome
            {
                file = "TomeOfMight", id = "tome_might", name = "Tome of Might", effect = ItemEffectKind.PermanentStat, stat = TomeStat.Might, price = 500, sort = 100, dropWeight = 4f,
                lore = "A treatise on physical cultivation: breathing, endurance, and the discipline to keep going when the body would rather stop.",
                effectText = "Permanently raises your hero's Might by 1 (up to the maximum of {cap}). The book is used up when read.",
                requirement = "The hero's Might is below the maximum.",
                murray = new[]
                {
                    "Muscles. A rather overrated invention, if you ask me.",
                    "Strength through reading! The irony is not lost on me. It is lost on most customers.",
                    "Lift the book. Then read it. Then lift something else."
                }
            },
            new Tome
            {
                file = "TomeOfEgo", id = "tome_ego", name = "Tome of Ego", effect = ItemEffectKind.PermanentStat, stat = TomeStat.Ego, price = 500, sort = 110, dropWeight = 4f,
                lore = "Essays on willpower, determination and conviction, written by thinkers who never once doubted themselves.",
                effectText = "Permanently raises your hero's Ego by 1 (up to the maximum of {cap}). The book is used up when read.",
                requirement = "The hero's Ego is below the maximum.",
                murray = new[]
                {
                    "I wrote several chapters of this myself. As the foremost authority on greatness, naturally.",
                    "Confidence is simply competence that has not been tested yet. Buy confidence.",
                    "The best chapters are the ones about me. That is all of them."
                }
            },
            new Tome
            {
                file = "TomeOfEducation", id = "tome_education", name = "Tome of Education", effect = ItemEffectKind.PermanentStat, stat = TomeStat.Education, price = 500, sort = 120, dropWeight = 4f,
                lore = "Teachings preserved from the academies of the Empire, bound for those who prefer to win through preparation.",
                effectText = "Permanently raises your hero's Education by 1 (up to the maximum of {cap}). The book is used up when read.",
                requirement = "The hero's Education is below the maximum.",
                murray = new[]
                {
                    "Knowledge is power! Unlike ignorance, however, knowledge costs money.",
                    "Reading: the art of paying for somebody else's mistakes in advance.",
                    "Please do not eat the pages. It voids the warranty."
                }
            },
            new Tome
            {
                file = "TomeOfInsight", id = "tome_insight", name = "Tome of Insight", effect = ItemEffectKind.PermanentStat, stat = TomeStat.Insight, price = 500, sort = 130, dropWeight = 4f,
                lore = "Meditative exercises that sharpen perception and teach the reader to notice what everybody else overlooks.",
                effectText = "Permanently raises your hero's Insight by 1 (up to the maximum of {cap}). The book is used up when read.",
                requirement = "The hero's Insight is below the maximum.",
                murray = new[]
                {
                    "Perhaps now you will finally recognise the magnificence standing before you.",
                    "Five hundred Gold for insight. Hindsight is free, and about as useful.",
                    "It lets you see through almost everything. My pricing remains a mystery."
                }
            },
            new Tome
            {
                file = "TomeOfEnlightenment", id = "tome_enlightenment", name = "Tome of Enlightenment", effect = ItemEffectKind.TalentPoint, stat = TomeStat.Might, price = 1000, sort = 140, dropWeight = 1.5f,
                lore = "A rare text said to reveal a hidden path of understanding. Those who finish it find the world makes a little more sense, and offers a little more room to grow.",
                effectText = "Gives your hero 1 extra talent point to spend in the Book. The book is used up when read.",
                requirement = "",
                murray = new[]
                {
                    "Enlightenment! I achieved it centuries ago. Nobody seems willing to acknowledge that.",
                    "A thousand Gold for a single point of wisdom. The mountain monks charge far more, and they make you climb.",
                    "Spiritual growth! Now with a receipt."
                }
            },
        };

        [MenuItem("Tools/Kaiju/Shop/Set Up Tomes")]
        static void Menu()
        {
            var log = new StringBuilder();
            Selection.activeObject = null;
            Run(log);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Shop] Tomes.\n" + log);
        }

        public static void Run(StringBuilder log)
        {
            Directory.CreateDirectory(ItemDir);
            AssetDatabase.Refresh();

            var cfg = AssetDatabase.LoadAssetAtPath<ShopConfig>(ConfigPath);
            if (cfg == null) { log.AppendLine("  No " + ConfigPath + ": run Tools > Kaiju > Shop > Set Up Shop first, then this again."); return; }
            if (cfg.catalog == null) cfg.catalog = new List<ShopItemDefinition>();

            foreach (var t in Tomes)
            {
                string path = ItemDir + "/" + t.file + ".asset";
                var item = AssetDatabase.LoadAssetAtPath<ShopItemDefinition>(path);
                bool created = false;
                if (item == null)
                {
                    item = ScriptableObject.CreateInstance<ShopItemDefinition>();
                    AssetDatabase.CreateAsset(item, path);
                    created = true;

                    // fields that are only set when the asset is new (so a price or a rule you changed later is never put back)
                    item.itemId = t.id;
                    item.category = ShopCategory.Books;
                    item.sortOrder = t.sort;
                    item.effect = t.effect;
                    item.use = ItemUse.Instant;
                    item.stat = t.stat;
                    item.group = t.effect == ItemEffectKind.TalentPoint ? ItemGroup.Knowledge : ItemGroup.Attributes;
                    item.durationKind = ItemDuration.Permanent;
                    item.target = ItemTarget.CurrentHero;
                    item.stackable = true;
                    item.effectStackable = true;
                    item.dropWeight = t.dropWeight;
                    item.forSale = true;
                    item.variants = new[]
                    {
                        new ItemVariant { offered = true,  price = t.price, strength = 0f, durationSeconds = 0f },
                        new ItemVariant { offered = false, price = t.price, strength = 0f, durationSeconds = 0f },
                        new ItemVariant { offered = false, price = t.price, strength = 0f, durationSeconds = 0f },
                    };
                }

                // texts: only filled in when empty
                if (string.IsNullOrEmpty(item.displayName) || item.displayName == "Scroll") item.displayName = t.name;
                if (string.IsNullOrEmpty(item.loreDescription)) item.loreDescription = t.lore;
                if (string.IsNullOrEmpty(item.description)) item.description = t.effectText.Replace("{cap}", ProgressionRules.StatCap.ToString());
                if (item.murrayComments == null || item.murrayComments.Length == 0) item.murrayComments = t.murray;
                if (string.IsNullOrEmpty(item.usageRequirement)) item.usageRequirement = t.requirement;
                EditorUtility.SetDirty(item);

                bool added = false;
                if (!cfg.catalog.Contains(item)) { cfg.catalog.Add(item); added = true; }
                log.AppendLine("  " + t.name + ": " + (created ? "created" : "already there") + (added ? ", added to the shop" : "") + " (" + t.price + " Gold).");
            }
            EditorUtility.SetDirty(cfg);
            AssetDatabase.SaveAssets();

            MurraySetup.FillIcons(log);                 // the tome icons (and any scroll icon that is still the placeholder)
            ShopItemTexts.Run(log);                     // the Scroll of Resurrection becomes Legendary
            log.AppendLine("  Remember: run Tools > Kaiju > Shop > Remake Murray Portrait once, so his picture is cut wider for the bigger frame.");
        }
    }
}

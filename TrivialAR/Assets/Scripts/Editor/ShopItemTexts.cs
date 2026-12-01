// File: Assets/Scripts/Editor/ShopItemTexts.cs
using System.Text;
using Economy;
using UnityEditor;
using UnityEngine;

namespace KaijuTools
{
    /// <summary>
    /// Tools > Kaiju > Shop > Set Up Item Texts. Gives the four scrolls that exist (and makes the Scroll of Resurrection Legendary) (Shielding, Empowerment, Regeneration, Resurrection) their lore text, their
    /// plain effect text, Murray's comments and the new rule fields. Safe to run again: a field you already filled in is never overwritten
    /// (the effect text is only replaced while it is still the old default of the first shop package). Prices, strengths and qualities are NOT touched.
    /// The rest of the planned catalogue is written down in the project (claude/shop-catalogue.md) and is not made here: those effects do not exist yet.
    /// </summary>
    public static class ShopItemTexts
    {
        const string ItemDir = "Assets/Data/Shop/Items";

        sealed class Texts
        {
            public string file, lore, effect, oldEffect, requirement;
            public string[] murray;
            public bool legendaryOnly;      // sold in one quality only: Legendary
            public ItemGroup group;
            public ItemDuration duration;
            public ItemTarget target;
        }

        static readonly Texts[] All =
        {
            new Texts
            {
                file = "ScrollOfShielding", group = ItemGroup.Combat, duration = ItemDuration.OneFight, target = ItemTarget.CurrentHero,
                lore = "An enchanted scroll that surrounds its bearer with a protective barrier of condensed Mana, weakening incoming attacks before they reach the body.",
                effect = "Reduces the damage you take by {0}% for one fight.",
                oldEffect = "A ward against harm: you take {0}% less damage for one fight.",
                murray = new[]
                {
                    "A magical shield! For those who have yet to discover the remarkable advantages of not having flesh.",
                    "I wore one of these once. Nobody could hit me. Nobody could find me either, but that is a separate matter.",
                    "The scroll protects you. Your dignity is extra, and not included."
                }
            },
            new Texts
            {
                file = "ScrollOfEmpowerment", group = ItemGroup.Combat, duration = ItemDuration.OneFight, target = ItemTarget.CurrentHero,
                lore = "Inscribed with techniques derived from martial cultivation, this scroll temporarily enhances the destructive power of its bearer's attacks.",
                effect = "Increases the damage you deal by {0}% for one fight.",
                oldEffect = "Your blows land harder: you deal {0}% more damage for one fight.",
                murray = new[]
                {
                    "Why spend decades cultivating when you can simply purchase competence?",
                    "More damage for less effort. A sound business model, if I say so myself.",
                    "Do try to aim it at the correct person."
                }
            },
            new Texts
            {
                file = "ScrollOfRegeneration", group = ItemGroup.Combat, duration = ItemDuration.OneFight, target = ItemTarget.CurrentHero,
                lore = "Releases a continuous flow of restorative energy, gradually repairing injuries sustained during combat.",
                effect = "Restores {0}% of your maximum health every second for one fight.",
                oldEffect = "You heal {0}% of your maximum health every second for one fight.",
                murray = new[]
                {
                    "Flesh maintenance. Such a tiresome biological necessity.",
                    "Healing while you fight! In my day we simply bled out with dignity.",
                    "Regrowing flesh is a deeply unsettling hobby. I admire it from a safe distance."
                }
            },
            new Texts
            {
                file = "ScrollOfResurrection", legendaryOnly = true, group = ItemGroup.Restoration, duration = ItemDuration.Instant, target = ItemTarget.FallenHero,
                requirement = "A fallen hero in Memento Mori.",
                lore = "A scroll containing an ancient ritual capable of recalling a departed soul and restoring its connection to the physical world. " +
                       "The knowledge required to produce such an artefact is possessed by remarkably few practitioners.",
                effect = "Resurrects one fallen hero, who keeps their previous progression. Use it when you choose a new fighter.",
                oldEffect = "Brings a fallen hero back to life with every level, stat, talent and memory he had earned. Use it when you choose a new fighter.",
                murray = new[]
                {
                    "Death is temporary. Business is eternal!",
                    "Death is a temporary inconvenience. Poverty, however, is considerably more difficult to cure!",
                    "Ten thousand Gold to cheat the grave. The grave itself is considerably cheaper, in case you are comparing."
                }
            },
        };

        [MenuItem("Tools/Kaiju/Shop/Set Up Item Texts")]
        static void Menu()
        {
            var log = new StringBuilder();
            Selection.activeObject = null;
            Run(log);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Shop] Item texts.\n" + log);
        }

        public static void Run(StringBuilder log)
        {
            foreach (var t in All)
            {
                string path = ItemDir + "/" + t.file + ".asset";
                var item = AssetDatabase.LoadAssetAtPath<ShopItemDefinition>(path);
                if (item == null) { log.AppendLine("  " + t.file + ": not found at " + path + " (run Tools > Kaiju > Shop > Set Up Shop first)."); continue; }

                var changed = new StringBuilder();
                if (string.IsNullOrEmpty(item.loreDescription)) { item.loreDescription = t.lore; changed.Append(" lore"); }
                if (string.IsNullOrEmpty(item.description) || item.description == t.oldEffect) { item.description = t.effect; changed.Append(" effect"); }
                if (item.murrayComments == null || item.murrayComments.Length == 0) { item.murrayComments = t.murray; changed.Append(" murray(" + t.murray.Length + ")"); }
                if (string.IsNullOrEmpty(item.usageRequirement) && !string.IsNullOrEmpty(t.requirement)) { item.usageRequirement = t.requirement; changed.Append(" requirement"); }

                // the rule fields are new: a freshly loaded old asset holds the defaults, so set them once
                if (item.group == ItemGroup.Combat && t.group != ItemGroup.Combat) { item.group = t.group; changed.Append(" group"); }
                if (item.durationKind == ItemDuration.OneFight && t.duration != ItemDuration.OneFight) { item.durationKind = t.duration; changed.Append(" duration"); }
                if (item.target == ItemTarget.CurrentHero && t.target != ItemTarget.CurrentHero) { item.target = t.target; changed.Append(" target"); }

                // the Scroll of Resurrection is a Legendary item: it was first made as a Normal one-quality scroll at 10,000 Gold, so move that to Legendary (same price)
                if (t.legendaryOnly)
                {
                    var normal = item.Variant(ItemQuality.Normal);
                    var legendary = item.Variant(ItemQuality.Legendary);
                    if (normal.offered && !legendary.offered)
                    {
                        legendary.offered = true;
                        legendary.price = normal.price;
                        legendary.strength = normal.strength;
                        legendary.durationSeconds = normal.durationSeconds;
                        normal.offered = false;
                        item.Variant(ItemQuality.Magical).offered = false;
                        changed.Append(" quality(Legendary, " + legendary.price + " Gold)");
                    }
                }

                EditorUtility.SetDirty(item);
                log.AppendLine("  " + t.file + ": " + (changed.Length > 0 ? "set" + changed : "already complete"));
            }
        }
    }
}

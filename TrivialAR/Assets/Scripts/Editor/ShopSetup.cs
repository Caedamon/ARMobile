// File: Assets/Scripts/Editor/ShopSetup.cs
using System.Collections.Generic;
using System.IO;
using System.Text;
using Economy;
using UnityEditor;
using UnityEngine;

namespace KaijuTools
{
    /// <summary>
    /// Tools > Kaiju > Shop > Set Up Shop:
    ///  1. turns the shop pictures of the Citadel RPG GUI folder (and the four scroll icons) into Sprites, with the borders the stretchable pieces need,
    ///  2. makes Assets/Resources/ShopSkin.asset (which picture is used where),
    ///  3. makes the four scroll items (Assets/Data/Shop/Items) with their starting prices and strengths,
    ///  4. makes Assets/Resources/ShopConfig.asset (the catalog, Gold per fight, shop rules).
    /// Things that already exist, or numbers you have changed, are left alone, so it is safe to run again.
    /// Also here: menu commands for testing (give Gold, give scrolls, reset the shop save).
    /// </summary>
    public static class ShopSetup
    {
        const string ArtRoot = "Assets/Art/UI/Citadel RPG GUI/";
        const string IconDir = "Assets/Art/Shop/Icons/";
        const string ItemDir = "Assets/Data/Shop/Items";
        const string SkinPath = "Assets/Resources/ShopSkin.asset";
        const string ConfigPath = "Assets/Resources/ShopConfig.asset";

        static readonly Vector4 NoBorder = Vector4.zero;
        static readonly Vector4 B8 = new Vector4(8, 8, 8, 8);
        static readonly Vector4 B6 = new Vector4(6, 6, 6, 6);
        static readonly Vector4 B20 = new Vector4(20, 20, 20, 20);
        static readonly Vector4 SliderBorder = new Vector4(16, 6, 16, 6);      // the pointed ends of the slider bar stay their size
        static readonly Vector4 FrameBorder = new Vector4(0, 22, 0, 112);       // left, bottom, right, top: only the top ornament and the bottom edge are fixed

        [MenuItem("Tools/Kaiju/Shop/Set Up Shop")]
        public static void Run()
        {
            var log = new StringBuilder();
            Directory.CreateDirectory("Assets/Resources");
            Directory.CreateDirectory(ItemDir);
            AssetDatabase.Refresh();

            // ---- pictures
            var skin = AssetDatabase.LoadAssetAtPath<ShopSkin>(SkinPath);
            if (skin == null)
            {
                skin = ScriptableObject.CreateInstance<ShopSkin>();
                AssetDatabase.CreateAsset(skin, SkinPath);
                log.AppendLine("  Created " + SkinPath);
            }
            int missing = 0;
            skin.frame           = Pic(skin.frame,           "Box - Merchant/merchant_box_merge2.png",     FrameBorder, log, ref missing);
            skin.closeNormal     = Pic(skin.closeNormal,     "Box - Merchant/close_n.png",                 NoBorder,    log, ref missing);
            skin.closePressed    = Pic(skin.closePressed,    "Box - Merchant/close_p.png",                 NoBorder,    log, ref missing);
            skin.row             = Pic(skin.row,             "Box - Merchant/item_carv_main.png",          B8,          log, ref missing);
            skin.slot            = Pic(skin.slot,            "Box - Merchant/slot_frame.png",              NoBorder,    log, ref missing);
            skin.buttonNormal    = Pic(skin.buttonNormal,    "Box - Are You Sure/standardbut_n.png",       B8,          log, ref missing);
            skin.buttonPressed   = Pic(skin.buttonPressed,   "Box - Are You Sure/standardbut_p.png",       B8,          log, ref missing);
            skin.buttonDisabled  = Pic(skin.buttonDisabled,  "Box - Are You Sure/standardbut_d.png",       B8,          log, ref missing);
            skin.buttonWideNormal   = Pic(skin.buttonWideNormal,   "Standalone Content Buttons/wider1_n.png", B8,       log, ref missing);
            skin.buttonWidePressed  = Pic(skin.buttonWidePressed,  "Standalone Content Buttons/wider1_p.png", B8,       log, ref missing);
            skin.buttonWideDisabled = Pic(skin.buttonWideDisabled, "Standalone Content Buttons/wider1_d.png", B8,       log, ref missing);
            skin.tabNormal       = Pic(skin.tabNormal,       "Box - Merchant/small_tab_n.png",             B6,          log, ref missing);
            skin.tabSelected     = Pic(skin.tabSelected,     "Box - Merchant/small_tab_s.png",             B6,          log, ref missing);
            skin.goldBar         = Pic(skin.goldBar,         "Box - Merchant/money_form.png",              B6,          log, ref missing);
            skin.coin            = Pic(skin.coin,            "Box - Merchant/coin_gold.png",               NoBorder,    log, ref missing);
            skin.dialog          = Pic(skin.dialog,          "Box - Are You Sure/ays_box.png",             B20,         log, ref missing);
            skin.iconSettings    = Pic(skin.iconSettings,    "Small Icons Links/settings_n.png",           NoBorder,    log, ref missing);
            skin.sliderTrack     = Pic(skin.sliderTrack,     "Loading Screen/loading_bar_empty_frame.png", SliderBorder, log, ref missing);
            skin.sliderFill      = Pic(skin.sliderFill,      "Loading Screen/loading_bar_fill.png",        NoBorder,    log, ref missing);
            EditorUtility.SetDirty(skin);
            if (missing > 0)
                log.AppendLine("  " + missing + " picture(s) were not found under " + ArtRoot + " (the shop draws a plain box for them). Check the folder name, then run this again.");

            // ---- items
            var resurrection = MakeItem("ScrollOfResurrection", "scroll_resurrection", "Scroll of Resurrection",
                "Brings a fallen hero back to life with every level, stat, talent and memory he had earned. Use it when you choose a new fighter.",
                ItemEffectKind.ResurrectHero, ItemUse.OnFallenHero, 40,
                new[] { V(true, 10000, 0f), V(false, 0, 0f), V(false, 0, 0f) }, log);
            var shielding = MakeItem("ScrollOfShielding", "scroll_shielding", "Scroll of Shielding",
                "A ward against harm: you take {0}% less damage for one fight.",
                ItemEffectKind.DamageReduction, ItemUse.BeforeEncounter, 10,
                new[] { V(true, 200, 0.25f), V(true, 600, 0.50f), V(true, 1800, 0.75f) }, log);
            var empowerment = MakeItem("ScrollOfEmpowerment", "scroll_empowerment", "Scroll of Empowerment",
                "Your blows land harder: you deal {0}% more damage for one fight.",
                ItemEffectKind.DamageBoost, ItemUse.BeforeEncounter, 20,
                new[] { V(true, 200, 0.15f), V(true, 600, 0.30f), V(true, 1800, 0.45f) }, log);
            var regeneration = MakeItem("ScrollOfRegeneration", "scroll_regeneration", "Scroll of Regeneration",
                "You heal {0}% of your maximum health every second for one fight.",
                ItemEffectKind.HealthRegen, ItemUse.BeforeEncounter, 30,
                new[] { V(true, 250, 0.05f), V(true, 750, 0.10f), V(true, 2200, 0.15f) }, log);

            // ---- config
            var cfg = AssetDatabase.LoadAssetAtPath<ShopConfig>(ConfigPath);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<ShopConfig>();
                AssetDatabase.CreateAsset(cfg, ConfigPath);
                log.AppendLine("  Created " + ConfigPath);
            }
            if (cfg.catalog == null) cfg.catalog = new List<ShopItemDefinition>();
            foreach (var item in new[] { shielding, empowerment, regeneration, resurrection })
                if (item != null && !cfg.catalog.Contains(item)) cfg.catalog.Add(item);
            if (cfg.skin == null) cfg.skin = skin;
            EditorUtility.SetDirty(cfg);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Shop] The shop is set up. Prices, strengths and Gold per fight are in " + ConfigPath + " and the item assets in " + ItemDir + ".\n" + log);
        }

        // ------------------------------------------------------------------ pictures
        static Sprite Pic(Sprite current, string rel, Vector4 border, StringBuilder log, ref int missing)
        {
            if (current != null) return current;                    // already assigned (maybe by you): keep it
            string path = ArtRoot + rel;
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(path) == null)
            {
                // the folder may have been moved: find the file by name and by its parent folder
                string file = Path.GetFileNameWithoutExtension(rel);
                string folder = Path.GetFileName(Path.GetDirectoryName(rel));
                path = null;
                foreach (var guid in AssetDatabase.FindAssets(file + " t:Texture2D"))
                {
                    string p = AssetDatabase.GUIDToAssetPath(guid);
                    if (Path.GetFileNameWithoutExtension(p) == file && p.Replace('\\', '/').Contains("/" + folder + "/")) { path = p; break; }
                }
                if (path == null) { missing++; return null; }
            }
            MakeSprite(path, border);
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static void MakeSprite(string path, Vector4 border)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return;
            var settings = new TextureImporterSettings();
            imp.ReadTextureSettings(settings);
            bool changed = imp.textureType != TextureImporterType.Sprite || imp.spriteImportMode != SpriteImportMode.Single
                           || imp.spriteBorder != border || settings.spriteMeshType != SpriteMeshType.FullRect
                           || imp.mipmapEnabled || !imp.alphaIsTransparency;
            if (!changed) return;

            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spriteBorder = border;
            imp.mipmapEnabled = false;
            imp.alphaIsTransparency = true;
            imp.filterMode = FilterMode.Bilinear;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;       // a stretchable (9-slice) picture needs the full rectangle
            imp.SetTextureSettings(settings);
            imp.SaveAndReimport();
        }

        // ------------------------------------------------------------------ items
        static ItemVariant V(bool offered, int price, float strength)
        {
            return new ItemVariant { offered = offered, price = price, strength = strength, durationSeconds = 0f };
        }

        static ShopItemDefinition MakeItem(string file, string id, string displayName, string description, ItemEffectKind effect, ItemUse use,
                                           int sort, ItemVariant[] variants, StringBuilder log)
        {
            string path = ItemDir + "/" + file + ".asset";
            var item = AssetDatabase.LoadAssetAtPath<ShopItemDefinition>(path);
            if (item == null)
            {
                item = ScriptableObject.CreateInstance<ShopItemDefinition>();
                item.itemId = id;
                item.displayName = displayName;
                item.description = description;
                item.effect = effect;
                item.use = use;
                item.sortOrder = sort;
                item.category = ShopCategory.Scrolls;
                item.variants = variants;
                AssetDatabase.CreateAsset(item, path);
                log.AppendLine("  Created " + path);
            }
            if (item.icon == null)
            {
                string iconPath = IconDir + file + ".png";
                if (AssetDatabase.LoadAssetAtPath<Texture2D>(iconPath) != null)
                {
                    MakeSprite(iconPath, NoBorder);
                    item.icon = AssetDatabase.LoadAssetAtPath<Sprite>(iconPath);
                }
                else log.AppendLine("  No icon found at " + iconPath + " (copy the Art/Shop folder of the package into Assets/Art).");
            }
            EditorUtility.SetDirty(item);
            return item;
        }

        // ------------------------------------------------------------------ testing helpers
        [MenuItem("Tools/Kaiju/Shop/Testing/Give 10,000 Gold")]
        static void GiveGold() { Wallet.Add(10000, "testing menu"); Debug.Log("[Shop] Balance: " + Wallet.Gold); }

        [MenuItem("Tools/Kaiju/Shop/Testing/Give One Of Every Scroll")]
        static void GiveScrolls()
        {
            var cfg = ShopConfig.Current;
            if (cfg.catalog == null) return;
            foreach (var item in cfg.catalog)
            {
                if (item == null || item.PaidInGems) continue;     // ascension scrolls are never owned
                for (int i = 0; i < 3; i++) if (item.Offers((ItemQuality)i)) Inventory.AddNoCommit(item, (ItemQuality)i);
            }
            ShopState.Commit();
            Debug.Log("[Shop] One of every scroll (and quality) added.");
        }

        [MenuItem("Tools/Kaiju/Shop/Testing/Reset Shop Save (Gold, scrolls and Gems)")]
        static void ResetShop()
        {
            if (!EditorUtility.DisplayDialog("Reset the shop save", "This empties your Gold, your Gems and all scrolls. Continue?", "Reset", "Cancel")) return;
            ShopState.ResetAll();
            Debug.Log("[Shop] Shop save reset. Balance: " + Wallet.Gold);
        }
    }
}

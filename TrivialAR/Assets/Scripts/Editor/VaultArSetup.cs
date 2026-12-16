// File: Assets/Scripts/Editor/VaultArSetup.cs
using System.Collections.Generic;
using System.IO;
using System.Text;
using Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KaijuTools
{
    /// <summary>
    /// Tools > Kaiju > Shop > Set Up AR Inventory. Safe to run again:
    ///  1. makes Assets/Prefabs/ArShop/ArInventory.prefab (only an ArVaultStage on its root: the table is laid out in code when it opens),
    ///     or, when it already exists, only fills the model fields that are still empty (models you picked yourself are kept),
    ///  2. gives the KayKit models it uses their textures (the same fix as the AR shop's),
    ///  3. puts the prefab on the GameController of the open scene (field "Ar Vault Prefab"), unless one is set already.
    /// Models it cannot find are left empty and the log says which; the game then makes those parts from simple shapes.
    /// </summary>
    public static class VaultArSetup
    {
        const string PrefabDir = "Assets/Prefabs/ArShop";
        const string PrefabPath = PrefabDir + "/ArInventory.prefab";
        const float TableScale = 0.1f;

        static readonly string[] ModelNames =
        {
            "table_long", "table_medium", "chest_gold", "chest", "coin_stack_small", "coin_stack_medium", "coin_stack_large",
            "Gem_Small", "Gem_Medium", "Gem_Large", "map_rolled", "book_brown", "book_grey", "book_tan", "candle_triple"
        };

        [MenuItem("Tools/Kaiju/Shop/Set Up AR Inventory")]
        public static void Run()
        {
            var log = new StringBuilder();
            Selection.activeObject = null;
            var missing = new List<string>();

            FixMaterials(log);
            var prefab = MakeOrFillPrefab(missing, log);
            Assign(prefab, log);

            AssetDatabase.SaveAssets();
            if (missing.Count > 0) log.AppendLine("  Not found (made from simple shapes instead): " + string.Join(", ", missing.ToArray()));
            log.AppendLine("  The Inventory opens as the treasure table when Settings > Shop is set to 'AR stall', and as the 2D window otherwise.");
            Debug.Log("[Inventory] AR Inventory set up.\n" + log);
        }

        static ArVaultStage MakeOrFillPrefab(List<string> missing, StringBuilder log)
        {
            Directory.CreateDirectory(PrefabDir);
            bool existed = File.Exists(PrefabPath);
            GameObject root = existed ? PrefabUtility.LoadPrefabContents(PrefabPath) : new GameObject("ArInventory");
            var stage = root.GetComponent<ArVaultStage>();
            if (stage == null) stage = root.AddComponent<ArVaultStage>();
            if (!existed) root.transform.localScale = Vector3.one * TableScale;

            int filled = 0;
            if (stage.tableModel == null) { stage.tableModel = First(missing, "table_long", "table_medium"); if (stage.tableModel != null) filled++; }
            if (stage.chestModel == null) { stage.chestModel = First(missing, "chest_gold", "chest"); if (stage.chestModel != null) filled++; }
            if (stage.scrollModel == null) { stage.scrollModel = First(missing, "map_rolled"); if (stage.scrollModel != null) filled++; }
            if (stage.candleModel == null) { stage.candleModel = First(missing, "candle_triple"); if (stage.candleModel != null) filled++; }
            if (Empty(stage.coinModels)) { stage.coinModels = All(missing, "coin_stack_small", "coin_stack_medium", "coin_stack_large"); if (stage.coinModels.Length > 0) filled++; }
            if (Empty(stage.gemModels)) { stage.gemModels = All(missing, "Gem_Small", "Gem_Medium", "Gem_Large"); if (stage.gemModels.Length > 0) filled++; }
            if (Empty(stage.bookModels)) { stage.bookModels = All(missing, "book_brown", "book_grey", "book_tan"); if (stage.bookModels.Length > 0) filled++; }

            var saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            if (existed) PrefabUtility.UnloadPrefabContents(root); else Object.DestroyImmediate(root);
            log.AppendLine(existed ? "  " + PrefabPath + " already existed: " + filled + " empty model field(s) filled, the rest kept."
                                   : "  Made " + PrefabPath + " (scale " + TableScale + ").");
            return saved != null ? saved.GetComponent<ArVaultStage>() : null;
        }

        static bool Empty(GameObject[] list)
        {
            if (list == null || list.Length == 0) return true;
            foreach (var g in list) if (g != null) return false;
            return true;
        }

        static GameObject First(List<string> missing, params string[] names)
        {
            foreach (var n in names) { var m = FindModel(n); if (m != null) return m; }
            missing.Add(names[0]);
            return null;
        }

        static GameObject[] All(List<string> missing, params string[] names)
        {
            var list = new List<GameObject>();
            foreach (var n in names) { var m = FindModel(n); if (m != null) list.Add(m); else missing.Add(n); }
            return list.ToArray();
        }

        // A model asset (FBX or prefab) by its exact file name, anywhere under Assets (the same search as the AR shop's setup).
        static GameObject FindModel(string name)
        {
            foreach (var guid in AssetDatabase.FindAssets(name + " t:GameObject"))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (p.Replace('\\', '/').StartsWith(PrefabDir + "/")) continue;
                string ext = Path.GetExtension(p).ToLowerInvariant();
                if (ext != ".fbx" && ext != ".prefab") continue;
                if (!string.Equals(Path.GetFileNameWithoutExtension(p), name, System.StringComparison.OrdinalIgnoreCase)) continue;
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (go != null) return go;
            }
            return null;
        }

        static void FixMaterials(StringBuilder log)
        {
            var paths = new List<string>();
            foreach (var n in ModelNames)
            {
                var m = FindModel(n);
                if (m != null) paths.Add(AssetDatabase.GetAssetPath(m));
            }
            ShopArSetup.FixMaterials(paths, log);
        }

        static void Assign(ArVaultStage prefab, StringBuilder log)
        {
            var controllers = Object.FindObjectsByType<GameController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (controllers.Length == 0) { log.AppendLine("  No GameController in the open scene: open the game scene and run this again (or drag the prefab onto 'Ar Vault Prefab')."); return; }
            foreach (var gc in controllers)
            {
                var so = new SerializedObject(gc);
                var prop = so.FindProperty("arVaultPrefab");
                if (prop == null) { log.AppendLine("  The GameController has no 'arVaultPrefab' field: is GameController.Vault.cs installed?"); continue; }
                if (prop.objectReferenceValue != null) { log.AppendLine("  Ar Vault Prefab already set on " + gc.name + ": kept."); continue; }
                if (prefab == null) continue;
                prop.objectReferenceValue = prefab;
                so.ApplyModifiedProperties();
                EditorSceneManager.MarkSceneDirty(gc.gameObject.scene);
                log.AppendLine("  Ar Vault Prefab set on " + gc.name + ". Save the scene.");
            }
        }
    }
}

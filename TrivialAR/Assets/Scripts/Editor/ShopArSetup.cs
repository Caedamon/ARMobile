// File: Assets/Scripts/Editor/ShopArSetup.cs
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Economy;
using Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KaijuTools
{
    /// <summary>
    /// Tools > Kaiju > Shop > Set Up AR Shop. Safe to run again, and safe to run before the models are imported:
    ///  1. turns the pixel icons of Interface/Options into Sprites (point filtered, so they stay crisp) and hands them to the ShopSkin,
    ///  2. sets up Murray the merchant (MurraySetup: Assets/Resources/MerchantDialogue.asset with all his lines, his portrait, the scroll icons),
    ///  3. builds the stall prefab (Assets/Prefabs/ArShop/ArShopStall.prefab) from the KayKit dungeon models, when they are imported:
    ///     counter, shelf of scrolls, wall, floor, barrels, banners, torches, the till (with a lid that opens) ...
    ///     Models it cannot find are skipped, and the log says which,
    ///  4. puts that prefab on the GameController of the open scene (field "Ar Shop Prefab").
    /// Without the models the game builds a stall from plain boxes by itself, so nothing is lost by waiting.
    /// </summary>
    public static class ShopArSetup
    {
        const string OptionsDir = "Assets/Art/UI/Interface/Options";
        const string PrefabDir = "Assets/Prefabs/ArShop";
        const string PrefabPath = PrefabDir + "/ArShopStall.prefab";
        const string FlipKey = "kaiju.arshop.flipFacing";

        const float StallScale = 0.12f;      // one model unit (a metre) becomes 12 cm on the table: twice the fighters' scale (it was 0.24, four times, which was too big)
        const float FighterLikeScale = 0.06f; // the scale at which a fighter (0.05) looks right next to a 1 m high counter; the shopkeeper grows by StallScale / this
        const float FloorTop = 0.05f;        // the top of the floor tiles, in model units

        [MenuItem("Tools/Kaiju/Shop/Set Up AR Shop")]
        public static void Run()
        {
            var log = new StringBuilder();
            Selection.activeObject = null;        // an Inspector showing something that gets re-imported or rebuilt here would throw errors
            Directory.CreateDirectory("Assets/Resources");
            AssetDatabase.Refresh();

            SetUpIcons(log);
            MurraySetup.RunInto(log, false);
            FixShopModelMaterials(log);
            var prefab = BuildStall(log);
            AssignToGameController(prefab, log);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Shop] AR shop set up.\n" + log);
        }

        // ------------------------------------------------------------------ 1. icons
        static void SetUpIcons(StringBuilder log)
        {
            var skin = AssetDatabase.LoadAssetAtPath<ShopSkin>("Assets/Resources/ShopSkin.asset");
            if (skin == null)
            {
                foreach (var guid in AssetDatabase.FindAssets("t:ShopSkin"))
                {
                    skin = AssetDatabase.LoadAssetAtPath<ShopSkin>(AssetDatabase.GUIDToAssetPath(guid));
                    if (skin != null) break;
                }
            }
            if (skin == null) { log.AppendLine("  No ShopSkin asset: run Tools > Kaiju > Shop > Set Up Shop first (the settings icons need it)."); return; }

            int missing = 0;
            skin.iconMusic      = Icon(skin.iconMusic,      "ingame_0023", log, ref missing);
            skin.iconMusicOff   = Icon(skin.iconMusicOff,   "ingame_0022", log, ref missing);
            skin.iconSound      = Icon(skin.iconSound,      "ingame_0027", log, ref missing);
            skin.iconSoundOff   = Icon(skin.iconSoundOff,   "ingame_0026", log, ref missing);
            skin.iconArrowLeft  = Icon(skin.iconArrowLeft,  "ingame_0033", log, ref missing);
            skin.iconArrowRight = Icon(skin.iconArrowRight, "ingame_0034", log, ref missing);
            EditorUtility.SetDirty(skin);
            if (missing > 0)
                log.AppendLine("  " + missing + " settings icon(s) not found under " + OptionsDir + " (the screen shows plain text arrows instead).");
            else
                log.AppendLine("  Settings icons assigned. If the two arrows point the wrong way, swap Icon Arrow Left / Right on Assets/Resources/ShopSkin.asset.");
        }

        static Sprite Icon(Sprite current, string prefix, StringBuilder log, ref int missing)
        {
            if (current != null) return current;
            string path = FindTexture(prefix);
            if (path == null) { missing++; return null; }

            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                bool changed = imp.textureType != TextureImporterType.Sprite || imp.spriteImportMode != SpriteImportMode.Single ||
                               imp.filterMode != FilterMode.Point || imp.mipmapEnabled || !imp.alphaIsTransparency ||
                               imp.textureCompression != TextureImporterCompression.Uncompressed;
                if (changed)
                {
                    imp.textureType = TextureImporterType.Sprite;
                    imp.spriteImportMode = SpriteImportMode.Single;
                    imp.filterMode = FilterMode.Point;              // 24 px pixel art: no blur
                    imp.mipmapEnabled = false;
                    imp.alphaIsTransparency = true;
                    imp.textureCompression = TextureImporterCompression.Uncompressed;
                    imp.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static string FindTexture(string namePrefix)
        {
            string found = null;
            foreach (var guid in AssetDatabase.FindAssets(namePrefix + " t:Texture2D"))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (!Path.GetFileNameWithoutExtension(p).StartsWith(namePrefix)) continue;
                string norm = p.Replace('\\', '/');
                if (norm.StartsWith(OptionsDir + "/")) return p;                  // the expected folder wins
                if (found == null && norm.Contains("/Options/")) found = p;       // the folder may have been moved
            }
            return found;
        }

        // ------------------------------------------------------------------ 3. the stall
        static ArShopStage BuildStall(StringBuilder log)
        {
            var counterA = FindModel("bar_straight_A");
            var counterB = FindModel("bar_straight_B") ?? counterA;
            var counterC = FindModel("bar_straight_C") ?? counterA;
            // the plain bookcase is best (the decorated ones have things standing on the boards, where the scrolls go)
            var rack = FindModel("bookcase_double") ?? FindModel("bookcase_single") ?? FindModel("bookcase_double_decoratedA");
            bool doubleRack = rack != null && rack.name.ToLowerInvariant().Contains("double");

            if (counterA == null || rack == null)
            {
                log.AppendLine("  Missing bar_straight_A and/or a bookcase (bookcase_double, bookcase_single or bookcase_double_decoratedA). Nothing was built:");
                log.AppendLine("  the AR shop will use its plain box stall until you run this again after importing the KayKit FBX files.");
                return null;
            }

            bool flip = EditorPrefs.GetBool(FlipKey, false);
            float face = flip ? 0f : 180f;         // the props' front is +Z; the customer is on the -Z side, so they are turned half a turn
            var missing = new List<string>();

            var root = new GameObject("ArShopStall");
            var stage = root.AddComponent<ArShopStage>();

            // floor
            var floor = FindModel("floor_wood_large");
            if (floor != null)
                foreach (var p in new[] { new Vector2(-2f, 0f), new Vector2(2f, 0f), new Vector2(-2f, 4f), new Vector2(2f, 4f) })
                {
                    var f = Put(root.transform, floor, "Floor", p.x, p.y, 0f, 0f);
                    SetTop(f, FloorTop);
                }
            else missing.Add("floor_wood_large");

            // back wall
            var wall = FindModel("wall");
            if (wall != null)
                foreach (float x in new[] { -2f, 2f }) Put(root.transform, wall, "Wall", x, 6.5f, FloorTop, 0f);
            else missing.Add("wall");

            // counter: three pieces side by side, the customer's side towards -Z
            float counterTop = FloorTop + 1f;
            var pieces = new[] { counterA, counterB, counterC };
            float[] px = { -2f, 0f, 2f };
            for (int i = 0; i < 3; i++)
            {
                var c = Put(root.transform, pieces[i], "Counter" + i, px[i], 0.4f, FloorTop, face);
                counterTop = Mathf.Max(counterTop, BoundsOf(c).max.y);
            }

            // the shelf of scrolls behind it
            float rackX = doubleRack ? -0.8f : -0.3f;
            var rackGo = Put(root.transform, rack, "ScrollRack", rackX, 3.3f, FloorTop, face);
            Bounds rb = BoundsOf(rackGo);
            float[] levels = { 2.25f, 1.60f, 0.95f, 0.30f };          // top of each shelf board above the floor, measured on the model
            var anchors = new Transform[levels.Length];
            for (int i = 0; i < levels.Length; i++)
            {
                var a = new GameObject("ShelfAnchor" + i).transform;
                a.SetParent(root.transform, false);
                a.position = new Vector3(rb.center.x, rb.min.y + levels[i], rb.center.z);
                anchors[i] = a;
            }
            stage.shelfAnchors = anchors;
            stage.shelfWidth = Mathf.Max(1f, rb.size.x - 0.5f);
            stage.compartments = doubleRack ? 2 : 1;                   // the double bookcase has a post in the middle: scrolls fill the left half first
            stage.perCompartment = doubleRack ? 2 : 3;

            // the shopkeeper
            var slot = new GameObject("KeeperSlot").transform;
            slot.SetParent(root.transform, false);
            slot.position = new Vector3(2.4f, FloorTop, 1.7f);
            slot.rotation = Quaternion.Euler(0f, 180f, 0f);              // he looks at the customer
            stage.keeperSlot = slot;

            // the till: a gem chest with its own lid, on the counter
            var chest = FindModel("Gems_Chest_Empty");
            bool lidFound = false;
            float chestScale = 0.5f;
            if (chest == null) { missing.Add("Gems_Chest_Empty"); chest = FindModel("chest_gold") ?? FindModel("chest"); chestScale = 0.45f; }
            if (chest != null)
            {
                var till = Put(root.transform, chest, "Till", -2.3f, 0.4f, counterTop, face, chestScale);
                foreach (var t in till.GetComponentsInChildren<Transform>())
                    if (t != till.transform && t.name.ToLowerInvariant().Contains("lid")) { stage.tillLid = t; lidFound = true; break; }
            }

            // the scrolls themselves
            var scroll = FindModel("map_rolled");
            if (scroll != null) stage.scrollModel = scroll; else missing.Add("map_rolled");

            // the books (tomes) stand on a shelf of their own, in these covers in turn
            var books = new List<GameObject>();
            foreach (var name in new[] { "book_brown", "book_grey", "book_tan" })
            {
                var b = FindModel(name);
                if (b != null) books.Add(b); else missing.Add(name);
            }
            stage.bookModels = books.ToArray();

            // on the counter
            PutOptional(root.transform, "journal_open", missing, 0.9f, 0.4f, counterTop, face);
            PutOptional(root.transform, "candle_triple", missing, -0.9f, 0.55f, counterTop, face);
            PutOptional(root.transform, "coin_stack_large", missing, -1.5f, 0.3f, counterTop, face);
            PutOptional(root.transform, "coin_stack_small", missing, -1.2f, 0.55f, counterTop, face);

            // around it
            PutOptional(root.transform, "barrel_large", missing, -3.3f, 2.6f, FloorTop, face);
            PutAny(root.transform, new[] { "barrel_small_stack", "barrel_small", "keg" }, missing, -3.1f, 4.6f, FloorTop, face);
            PutOptional(root.transform, "Potionstation", missing, 3.1f, 5.2f, FloorTop, face);
            PutOptional(root.transform, "Cauldron", missing, -3.4f, 0.9f, FloorTop, face);
            PutAny(root.transform, new[] { "Gem_Medium", "Gem_Small" }, missing, 0.2f, 0.3f, counterTop, face);
            PutAny(root.transform, new[] { "bottle_A_green", "bottle_B_brown", "bottle_C_green" }, missing, 1.6f, 0.45f, counterTop, face);
            PutOptional(root.transform, "crates_stacked", missing, 3.2f, 3.3f, FloorTop, face);
            PutAny(root.transform, new[] { "banner_red", "banner_shield_red", "banner_thin_red" }, missing, -3.0f, 5.85f, FloorTop + 0.5f, face);
            PutAny(root.transform, new[] { "banner_blue", "banner_shield_blue", "banner_thin_blue" }, missing, 3.0f, 5.85f, FloorTop + 0.5f, face);
            PutOptional(root.transform, "torch_mounted", missing, -1.9f, 5.8f, FloorTop + 2.0f, face);
            PutOptional(root.transform, "torch_mounted", missing, 1.9f, 5.8f, FloorTop + 2.0f, face);

            stage.keeperModelId = "Skeleton_Minion";
            stage.keeperScale = StallScale / FighterLikeScale;       // he grows with the stall, so he still fits behind his counter
            root.transform.localScale = Vector3.one * StallScale;

            Directory.CreateDirectory(PrefabDir);
            var saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Selection.activeObject = null;
            Object.DestroyImmediate(root);
            var result = saved != null ? saved.GetComponent<ArShopStage>() : null;

            log.AppendLine("  Built " + PrefabPath + (flip ? "  (props turned the other way)" : ""));
            if (missing.Count > 0) log.AppendLine("  Not found, skipped: " + string.Join(", ", missing.ToArray()));
            if (chest != null && !lidFound) log.AppendLine("  The till chest has no part with 'lid' in its name: it just stays closed.");
            log.AppendLine("  CHECK ON THE TABLE: counter and shelf must face you (if they show their backs: Tools > Kaiju > Shop > AR Shop > Turn Props Around), " +
                           "the till lid must open upwards (Lid Open Angle / Lid Axis on the prefab), the shopkeeper must stand behind the counter (Keeper Slot).");
            return result;
        }

        static void PutOptional(Transform parent, string model, List<string> missing, float x, float z, float baseY, float yaw)
        {
            var m = FindModel(model);
            if (m == null) { if (!missing.Contains(model)) missing.Add(model); return; }
            Put(parent, m, model, x, z, baseY, yaw);
        }

        // The first of these models that exists.
        static void PutAny(Transform parent, string[] models, List<string> missing, float x, float z, float baseY, float yaw)
        {
            foreach (var name in models)
            {
                var m = FindModel(name);
                if (m != null) { Put(parent, m, name, x, z, baseY, yaw); return; }
            }
            missing.Add(models[0]);
        }

        // Puts a model so that the middle of its box is at (x, z) and its underside at baseY (the models have different pivots).
        static GameObject Put(Transform parent, GameObject model, string label, float x, float z, float baseY, float yaw, float scale = 1f)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
            go.name = label;
            go.transform.localScale = Vector3.one * scale;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localPosition = Vector3.zero;
            Bounds b = BoundsOf(go);
            go.transform.position += new Vector3(x - b.center.x, baseY - b.min.y, z - b.center.z);
            return go;
        }

        static void SetTop(GameObject go, float topY)
        {
            go.transform.position += Vector3.up * (topY - BoundsOf(go).max.y);
        }

        static Bounds BoundsOf(GameObject go)
        {
            var rends = go.GetComponentsInChildren<Renderer>();
            if (rends.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            return b;
        }

        // A model asset (FBX or prefab) by its exact file name, anywhere under Assets.
        static GameObject FindModel(string name)
        {
            foreach (var guid in AssetDatabase.FindAssets(name + " t:GameObject"))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                string norm = p.Replace('\\', '/');
                if (norm.StartsWith(PrefabDir + "/")) continue;                    // not our own result
                string ext = Path.GetExtension(p).ToLowerInvariant();
                if (ext != ".fbx" && ext != ".prefab") continue;
                if (!string.Equals(Path.GetFileNameWithoutExtension(p), name, System.StringComparison.OrdinalIgnoreCase)) continue;
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (go != null) return go;
            }
            return null;
        }

        // ------------------------------------------------------------------ 4. the GameController
        static void AssignToGameController(ArShopStage prefab, StringBuilder log)
        {
            var controllers = Object.FindObjectsByType<GameController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (controllers.Length == 0)
            {
                log.AppendLine("  No GameController in the open scene: open your game scene and run this again (or drag the prefab onto 'Ar Shop Prefab' yourself).");
                return;
            }
            foreach (var gc in controllers)
            {
                var so = new SerializedObject(gc);
                var prop = so.FindProperty("arShopPrefab");
                if (prop == null) { log.AppendLine("  The GameController has no 'arShopPrefab' field: is GameController.Shop.cs of this package installed?"); continue; }
                if (prefab != null) prop.objectReferenceValue = prefab;
                so.ApplyModifiedProperties();
                EditorSceneManager.MarkSceneDirty(gc.gameObject.scene);
                log.AppendLine(prefab != null ? "  Ar Shop Prefab set on the GameController. Save the scene." :
                                                "  GameController found; no stall prefab yet (it builds a box stall).");
            }
        }

        // ------------------------------------------------------------------ models without their picture
        // Many KayKit models name a texture that lives in another folder (e.g. Potionstation wants witch_texture_A.png from ExtraTextures). Unity only
        // looks beside the model and in the folders above it, so those models come in grey or pink. This finds the texture by name, makes a URP material
        // for it (Assets/Materials/ArShop) and plugs it into the model's import settings. Models that already show a texture are left alone.
        static readonly string[] ShopModelNames =
        {
            "bar_straight_A", "bar_straight_B", "bar_straight_C", "bookcase_double", "bookcase_single", "bookcase_double_decoratedA",
            "floor_wood_large", "wall", "Gems_Chest_Empty", "chest_gold", "chest", "map_rolled", "book_brown", "book_grey", "book_tan", "journal_open", "candle_triple",
            "coin_stack_large", "coin_stack_small", "barrel_large", "barrel_small_stack", "barrel_small", "keg", "crates_stacked",
            "banner_red", "banner_blue", "banner_shield_red", "banner_shield_blue", "banner_thin_red", "banner_thin_blue", "torch_mounted",
            "Potionstation", "Cauldron", "Gem_Medium", "Gem_Small", "bottle_A_green", "bottle_B_brown", "bottle_C_green"
        };

        static void FixShopModelMaterials(StringBuilder log)
        {
            var paths = new List<string>();
            foreach (var name in ShopModelNames)
            {
                var m = FindModel(name);
                if (m == null) continue;
                string path = AssetDatabase.GetAssetPath(m);
                if (!string.IsNullOrEmpty(path) && !paths.Contains(path)) paths.Add(path);
            }
            int fixedCount = FixMaterials(paths, log);
            if (fixedCount > 0) log.AppendLine("  Gave textures to " + fixedCount + " model(s) that came in without (materials in Assets/Materials/ArShop).");
        }

        internal static int FixMaterials(List<string> modelPaths, StringBuilder log)   // also used by RosterCampSetup
        {
            int fixedCount = 0;
            foreach (var path in modelPaths)
            {
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) continue;

                var broken = new List<Material>();
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    var m = o as Material;
                    if (m != null && m.mainTexture == null) broken.Add(m);
                }
                if (broken.Count == 0) continue;

                string texPath = FindReferencedTexture(path);
                if (texPath == null)
                {
                    log.AppendLine("  " + Path.GetFileName(path) + " has no texture and the picture it names (" + (ReferencedTextureName(path) ?? "?") +
                                   ") is not in the project. Import that PNG anywhere under Assets (the Shop2 package has resource_bits_texture.png and tools_bits_texture.png in Art/ShopModelTextures), then run this again.");
                    continue;
                }
                var mat = GetOrMakeMaterial(texPath);
                if (mat == null) continue;

                foreach (var m in broken) importer.AddRemap(new AssetImporter.SourceAssetIdentifier(m), mat);
                importer.SaveAndReimport();
                log.AppendLine("  " + Path.GetFileName(path) + ": now uses " + Path.GetFileName(texPath));
                fixedCount++;
            }
            return fixedCount;
        }

        // the picture a model names inside its file (the FBX stores the path of the artist's computer, so only the file name is used)
        internal static string FindReferencedTexture(string modelPath)   // also used by RosterCampSetup
        {
            byte[] bytes;
            try { bytes = File.ReadAllBytes(modelPath); } catch { return null; }
            var sb = new StringBuilder(bytes.Length);
            foreach (byte b in bytes) sb.Append((char)b);
            var seen = new HashSet<string>();
            foreach (Match m in Regex.Matches(sb.ToString(), @"[\w\-\. /\\:()]+\.png", RegexOptions.IgnoreCase))
            {
                string token = m.Value.Replace('\\', '/');
                token = token.Substring(token.LastIndexOf('/') + 1);
                for (int skip = 0; skip < 4 && skip < token.Length; skip++)       // a length byte in front of the text can look like a letter
                {
                    string name = token.Substring(skip);
                    if (!seen.Add(name.ToLowerInvariant())) break;
                    string found = FindPng(name);
                    if (found != null) return found;
                }
            }
            return null;
        }

        // the first picture name a model mentions (for the message when that picture is not in the project)
        static string ReferencedTextureName(string modelPath)
        {
            try
            {
                var sb = new StringBuilder();
                foreach (byte b in File.ReadAllBytes(modelPath)) sb.Append((char)b);
                var m = Regex.Match(sb.ToString(), @"[\w\-\. /\\:()]+\.png", RegexOptions.IgnoreCase);
                if (!m.Success) return null;
                string token = m.Value.Replace('\\', '/');
                return token.Substring(token.LastIndexOf('/') + 1);
            }
            catch { return null; }
        }

        static string FindPng(string fileName)
        {
            string stem = Path.GetFileNameWithoutExtension(fileName);
            string best = null;
            foreach (var guid in AssetDatabase.FindAssets(stem + " t:Texture2D"))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (!string.Equals(Path.GetFileName(p), fileName, System.StringComparison.OrdinalIgnoreCase)) continue;
                if (p.Replace('\\', '/').StartsWith("Assets/Materials/ArShop/")) continue;
                if (best == null) best = p;
            }
            return best;
        }

        internal static Material GetOrMakeMaterial(string texturePath)   // also used by RosterCampSetup
        {
            const string dir = "Assets/Materials/ArShop";
            string matPath = dir + "/" + Path.GetFileNameWithoutExtension(texturePath) + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (existing != null) return existing;

            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (tex == null) return null;
            Directory.CreateDirectory(dir);
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0f);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            AssetDatabase.CreateAsset(mat, matPath);
            return mat;
        }

        [MenuItem("Tools/Kaiju/Shop/AR Shop/Fix Missing Model Materials (selected folder or models)")]
        static void FixSelectedMaterials()
        {
            var paths = new List<string>();
            foreach (var guid in Selection.assetGUIDs)
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetDatabase.IsValidFolder(p))
                {
                    foreach (var g in AssetDatabase.FindAssets("t:Model", new[] { p }))
                    {
                        string mp = AssetDatabase.GUIDToAssetPath(g);
                        if (mp.ToLowerInvariant().EndsWith(".fbx") && !paths.Contains(mp)) paths.Add(mp);
                    }
                }
                else if (p.ToLowerInvariant().EndsWith(".fbx") && !paths.Contains(p)) paths.Add(p);
            }
            if (paths.Count == 0)
            {
                // nothing selected: do the models of the AR shop
                var shopLog = new StringBuilder();
                Selection.activeObject = null;
                var shopPaths = new List<string>();
                foreach (var name in ShopModelNames)
                {
                    var m = FindModel(name);
                    if (m == null) continue;
                    string mp = AssetDatabase.GetAssetPath(m);
                    if (!string.IsNullOrEmpty(mp) && !shopPaths.Contains(mp)) shopPaths.Add(mp);
                }
                int done = FixMaterials(shopPaths, shopLog);
                AssetDatabase.SaveAssets();
                Debug.Log("[Shop] Nothing was selected, so the AR shop models were checked (" + shopPaths.Count + " found): " + done + " got a texture.\n" + shopLog);
                return;
            }

            var log = new StringBuilder();
            Selection.activeObject = null;
            int n = FixMaterials(paths, log);
            AssetDatabase.SaveAssets();
            Debug.Log("[Shop] Gave textures to " + n + " of " + paths.Count + " model(s).\n" + log);
        }

        // ------------------------------------------------------------------ small menu commands
        [MenuItem("Tools/Kaiju/Shop/AR Shop/Turn Props Around (rebuild)")]
        static void TurnPropsAround()
        {
            EditorPrefs.SetBool(FlipKey, !EditorPrefs.GetBool(FlipKey, false));
            var log = new StringBuilder();
            var prefab = BuildStall(log);
            AssignToGameController(prefab, log);
            AssetDatabase.SaveAssets();
            Debug.Log("[Shop] Props turned around and the stall rebuilt.\n" + log);
        }

        [MenuItem("Tools/Kaiju/Shop/AR Shop/Use The Box Stall (clear prefab)")]
        static void UseBoxStall()
        {
            var log = new StringBuilder();
            foreach (var gc in Object.FindObjectsByType<GameController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var so = new SerializedObject(gc);
                var prop = so.FindProperty("arShopPrefab");
                if (prop == null) continue;
                prop.objectReferenceValue = null;
                so.ApplyModifiedProperties();
                EditorSceneManager.MarkSceneDirty(gc.gameObject.scene);
                log.AppendLine("  Cleared on " + gc.name + ". Save the scene.");
            }
            Debug.Log("[Shop] The game builds the AR shop from boxes now.\n" + log);
        }

        [MenuItem("Tools/Kaiju/Shop/AR Shop/Look: AR Stall")]
        static void LookAr() { ShopSettings.Set(ShopLook.AR); Debug.Log("[Shop] The shop opens as the AR stall."); }

        [MenuItem("Tools/Kaiju/Shop/AR Shop/Look: 2D Menu")]
        static void LookFlat() { ShopSettings.Set(ShopLook.Flat); Debug.Log("[Shop] The shop opens as the 2D menu."); }
    }
}

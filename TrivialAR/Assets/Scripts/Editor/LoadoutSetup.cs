#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using Game;
using Items;
using UnityEditor;
using UnityEngine;
using Weaponary;

// Put this file in Assets/Scripts/Editor/
// Menu: Tools > Kaiju > Weapons > Create Random Loadouts
// Scans every prefab under Assets/Prefabs/Weapons, sorts it by folder / file name into main-hand weapons, two-hand weapons, shields,
// books and left-hand-only models, and puts them in one LoadoutPool asset (Assets/Data/Weapons/LoadoutPool.asset). The arena's weapon
// spawner then builds random loadouts from it. Safe to run again: parts that are already in the pool keep your numbers, new prefabs are added.
// The Console lists what went where. If something is in the wrong list, move it in the Inspector of the pool asset.
namespace KaijuTools
{
    public static class LoadoutSetup
    {
        const string WeaponsFolder = "Assets/Prefabs/Weapons";
        const string DataFolder = "Assets/Data/Weapons";
        const string PoolPath = DataFolder + "/LoadoutPool.asset";
        const string ArenaPrefab = "Assets/Prefabs/AR/KaijuArenaAR.prefab";
        const string ControllerPrefab = "Assets/Prefabs/AR/GameController.prefab";

        enum Kind { Skip, OneHand, TwoHand, Shield, Book, OffhandOnly }

        [MenuItem("Tools/Kaiju/Weapons/Create Random Loadouts")]
        public static void Run()
        {
            if (!AssetDatabase.IsValidFolder(WeaponsFolder))
            {
                Debug.LogError("[Loadouts] Folder not found: " + WeaponsFolder);
                return;
            }
            if (!AssetDatabase.IsValidFolder("Assets/Data")) AssetDatabase.CreateFolder("Assets", "Data");
            if (!AssetDatabase.IsValidFolder(DataFolder)) AssetDatabase.CreateFolder("Assets/Data", "Weapons");

            var pool = AssetDatabase.LoadAssetAtPath<LoadoutPool>(PoolPath);
            bool created = pool == null;
            if (created)
            {
                pool = ScriptableObject.CreateInstance<LoadoutPool>();
                AssetDatabase.CreateAsset(pool, PoolPath);
            }

            FindTemplates(pool);

            var log = new StringBuilder();
            Tidy(pool, log);

            // every one-hand weapon now has a hand-placed left-hand pose (WeaponPlacements), so any of them may be dual-wielded; done once, change it on the pool afterwards if you like
            if (!EditorPrefs.GetBool("ARena.Place1.LeftAny", false))
            {
                pool.anyWeaponInLeftHand = true;
                EditorPrefs.SetBool("ARena.Place1.LeftAny", true);
                EditorUtility.SetDirty(pool);
                log.AppendLine("  Any one-hand weapon may now be used in the left hand.");
            }

            var known = new HashSet<GameObject>();
            foreach (var list in new[] { pool.oneHand, pool.twoHand, pool.shields, pool.books, pool.offhandOnly })
                foreach (var p in list) if (p != null && p.prefab != null) known.Add(p.prefab);

            var skipped = new List<string>();
            var offhandModels = new List<KeyValuePair<string, GameObject>>();
            int added = 0;

            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { WeaponsFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null || known.Contains(prefab)) continue;

                Kind kind = Classify(path);
                if (kind == Kind.Skip) { skipped.Add(path); continue; }

                string file = Path.GetFileNameWithoutExtension(path);
                if (kind == Kind.OffhandOnly) { offhandModels.Add(new KeyValuePair<string, GameObject>(file, prefab)); continue; }

                var part = MakePart(path, file, prefab, kind);
                switch (kind)
                {
                    case Kind.OneHand: pool.oneHand.Add(part); break;
                    case Kind.TwoHand: pool.twoHand.Add(part); break;
                    case Kind.Shield: pool.shields.Add(part); break;
                    case Kind.Book: pool.books.Add(part); break;
                }
                known.Add(prefab);
                added++;
                log.AppendLine("  " + kind + ": " + part.name + "  (" + path + ")  damage " + part.damage + ", reach " + part.reach);
            }

            // left-hand-only models: pair with the weapon of the same name (Knife_Offhand -> Knife), else keep them in the common list
            foreach (var kv in offhandModels)
            {
                string baseName = StripOffhand(kv.Key);
                LoadoutPool.Part owner = null;
                foreach (var p in pool.oneHand)
                {
                    if (p.prefab == null) continue;
                    if (string.Equals(p.prefab.name, baseName, System.StringComparison.OrdinalIgnoreCase)
                        || string.Equals(p.prefab.name, baseName + "_right", System.StringComparison.OrdinalIgnoreCase)) { owner = p; break; }
                }
                if (owner != null)
                {
                    if (owner.ownOffhandPrefab == null) owner.ownOffhandPrefab = kv.Value;
                    log.AppendLine("  OffhandOnly: " + kv.Key + " -> goes with " + owner.name);
                }
                else
                {
                    log.AppendLine("  OffhandOnly: " + kv.Key + " (no matching main-hand weapon)");
                }
                // every left-hand model is also a general second weapon for ANY main-hand weapon (the left hand is mirrored, which is why these models exist)
                // (fists excepted: they only come as a pair)
                if (baseName.ToLowerInvariant().StartsWith("fist")) { added++; continue; }
                pool.offhandOnly.Add(new LoadoutPool.Part
                {
                    name = Pretty(baseName), prefab = kv.Value, damage = GuessDamage(baseName.ToLowerInvariant(), false), reach = 0.10f,
                });
                added++;
            }

            EditorUtility.SetDirty(pool);
            bool arena = AddToSpawner(pool);
            bool controller = AddToController(pool);
            AssetDatabase.SaveAssets();

            Debug.Log("[Loadouts] " + (created ? "Created" : "Updated") + " " + PoolPath + ". Added " + added + " parts. Now in the pool: "
                      + pool.oneHand.Count + " one-hand, " + pool.twoHand.Count + " two-hand, " + pool.shields.Count + " shields, "
                      + pool.books.Count + " books, " + pool.offhandOnly.Count + " left-hand-only. Arena spawner: " + (arena ? "OK" : "FAILED (see above)")
                      + ", selection screen: " + (controller ? "OK" : "FAILED (see above)") + "\n" + log
                      + (skipped.Count > 0 ? "Skipped (not recognised as a weapon part):\n  " + string.Join("\n  ", skipped) : ""));
        }

        // ---------------------------------------------------------------- sorting
        static Kind Classify(string path)
        {
            string p = path.ToLowerInvariant().Replace('\\', '/');
            string n = Path.GetFileNameWithoutExtension(p);

            // ranged and thrown weapons need a shooting system first; "_open" is the open-book variant of a book that is already in the list
            if (p.Contains("/range") || p.Contains("/throw")) return Kind.Skip;
            // "stacked" = the two fists of a fist weapon in one model; we build the pair from the single models instead (like every other dual set)
            foreach (var bad in new[] { "bow", "arrow", "quiver", "minigun", "shuriken", "throwable", "_open", "stacked" })
                if (n.Contains(bad)) return Kind.Skip;

            if (p.Contains("/shield") || n.Contains("shield")) return Kind.Shield;
            if (n.Contains("book") || p.Contains("/book") || n.Contains("tome") || n.Contains("grimoire")) return Kind.Book;
            if (n.Contains("offhand") || n.EndsWith("_l") || n.EndsWith("_left")) return Kind.OffhandOnly;
            if (ForceTwoHand.Contains(n)) return Kind.TwoHand;                          // sitting in a 1H folder, but really two-handed
            if (p.Contains("/fist") || n.StartsWith("fist")) return Kind.OneHand;     // _left was handled above; A, B and C_right are main-hand
            if (p.Contains("/2h") || n.Contains("staff") || n.StartsWith("2h")) return Kind.TwoHand;
            if (p.Contains("/1h") || n.Contains("wand") || p.Contains("/magic") || p.Contains("/mage") || n.StartsWith("1h")) return Kind.OneHand;
            return Kind.Skip;
        }

        // models that live in a one-hand folder or group but are two-handed weapons (lower case prefab names)
        static readonly HashSet<string> ForceTwoHand = new HashSet<string> { "axe_b", "caveman_club" };

        static string StripOffhand(string file)
        {
            string s = file;
            foreach (var tail in new[] { "_Offhand", "_offhand", "Offhand", "offhand", "_Left", "_left", "_L" })
                if (s.EndsWith(tail)) { s = s.Substring(0, s.Length - tail.Length); break; }
            return s.TrimEnd('_', ' ');
        }

        static LoadoutPool.Part MakePart(string path, string file, GameObject prefab, Kind kind)
        {
            string n = file.ToLowerInvariant();
            string p = path.ToLowerInvariant();
            bool two = kind == Kind.TwoHand;
            var part = new LoadoutPool.Part
            {
                name = Pretty(file),
                prefab = prefab,
                damage = GuessDamage(n, two),
                reach = two ? (IsSpear(n) ? 0.16f : 0.14f) : (n.Contains("knife") || n.Contains("dagger") || n.Contains("fist") ? 0.10f : 0.11f),
                isMagic = n.Contains("wand") || n.Contains("staff") || p.Contains("/magic") || p.Contains("/mage") || n.Contains("spell"),
            };
            if (IsSpear(n)) part.template = FindDefinition("Spear");
            if (n.StartsWith("fist")) { part.alwaysPaired = true; part.noOffhand = true; }       // worn on both hands, never combined with another weapon
            if (n.Contains("wand") && !n.Contains("book")) part.leftHandOnly = true;              // wands are off-hand weapons
            if (n.Contains("large")) part.bossOnly = true;                                         // the Large sword and Large shield are boss gear (large fighters only)
            if (kind == Kind.Shield) { part.damage = 0f; part.reach = 0.10f; }
            if (kind == Kind.Book) { part.damage = 10f; part.reach = 0.10f; }
            return part;
        }

        static bool IsSpear(string n) { return n.Contains("spear") || n.Contains("lance") || n.Contains("pike") || n.Contains("trident") || n.Contains("halberd"); }

        static float GuessDamage(string n, bool two)
        {
            if (IsSpear(n)) return 32f;
            if (n.Contains("staff")) return 30f;
            if (n.Contains("wand")) return 20f;
            if (n.Contains("dagger") || n.Contains("knife")) return 20f;
            if (n.Contains("fist")) return 24f;
            if (n.Contains("scythe")) return 38f;
            if (n.Contains("halberd")) return 36f;
            if (n.Contains("katana")) return 24f;
            if (n.Contains("stick") || n.Contains("wardrum")) return 22f;
            if (n.Contains("hammer") || n.Contains("mace") || n.Contains("club")) return two ? 46f : 29f;
            if (n.Contains("axe")) return two ? 45f : 28f;
            if (n.Contains("sword")) return two ? 40f : 25f;
            return two ? 40f : 26f;
        }

        static string Pretty(string file)
        {
            string s = file;
            if (s.StartsWith("1H_") || s.StartsWith("2H_") || s.StartsWith("1h_") || s.StartsWith("2h_")) s = s.Substring(3);
            var words = s.Replace('_', ' ').Replace('-', ' ').Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            var list = new List<string>();
            for (int i = 0; i < words.Length; i++)
            {
                string w = words[i];
                if (w.ToLowerInvariant() == "fistweapon") { list.Add("Fist"); list.Add("Weapon"); continue; }
                if (w.ToLowerInvariant() == "right" && i == words.Length - 1 && i > 0) continue;       // fistweapon_C_right is simply "Fist Weapon C"
                list.Add(char.ToUpperInvariant(w[0]) + w.Substring(1));
            }
            return list.Count == 0 ? file : string.Join(" ", list);
        }

        // Parts whose model no longer exists are removed (a moved or deleted prefab); parts get the name of their prefab again (a renamed prefab).
        static void Tidy(LoadoutPool pool, StringBuilder log)
        {
            var lists = new[] { pool.oneHand, pool.twoHand, pool.shields, pool.books, pool.offhandOnly };
            int removed = 0, renamed = 0;
            var toTwoHand = new List<LoadoutPool.Part>();
            for (int li = 0; li < lists.Length; li++)
            {
                var list = lists[li];
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    var part = list[i];
                    if (part == null || part.prefab == null) { list.RemoveAt(i); removed++; continue; }
                    string low = part.prefab.name.ToLowerInvariant();
                    if (low.StartsWith("fist") && list != pool.offhandOnly
                        && (part.mainEuler != Vector3.zero || part.offhandEuler != Vector3.zero || part.mainOffset != Vector3.zero || part.offhandOffset != Vector3.zero))
                    {
                        // the old hand-fitting guesses: WeaponPlacements (from the Barbarian prefab) decides now
                        part.mainEuler = Vector3.zero; part.offhandEuler = Vector3.zero;
                        part.mainOffset = Vector3.zero; part.offhandOffset = Vector3.zero;
                        EditorUtility.SetDirty(pool);
                    }
                    if (list == pool.oneHand && ForceTwoHand.Contains(low))
                    {
                        // was filed as a one-hand weapon by mistake: move it over to the two-hand list (and give it two-hand stats if it still has the one-hand guesses)
                        if (Mathf.Approximately(part.damage, GuessDamage(low, false))) part.damage = GuessDamage(low, true);
                        if (Mathf.Approximately(part.reach, 0.11f)) part.reach = 0.14f;
                        part.alwaysPaired = false; part.leftHandOnly = false; part.ownOffhandPrefab = null;
                        list.RemoveAt(i);
                        toTwoHand.Add(part);
                        log.AppendLine("  " + part.name + " moved from one-hand to two-hand.");
                        EditorUtility.SetDirty(pool);
                        continue;
                    }
                    if (low.Contains("large") && !part.bossOnly && list != pool.offhandOnly)
                    {
                        part.bossOnly = true;
                        log.AppendLine("  " + part.name + " is now boss gear (only a large Boss can use it).");
                        EditorUtility.SetDirty(pool);
                    }
                    if (low.Contains("wand") && !low.Contains("book") && list == pool.oneHand && !part.leftHandOnly)
                    {
                        part.leftHandOnly = true;
                        log.AppendLine("  " + part.name + " is now a left-hand (off-hand) weapon.");
                        EditorUtility.SetDirty(pool);
                    }
                    if (list == pool.offhandOnly) continue;
                    string fresh = Pretty(part.prefab.name);
                    if (!part.nameLocked && part.name != fresh)
                    {
                        log.AppendLine("  Renamed: " + part.name + " -> " + fresh);
                        part.name = fresh;
                        renamed++;
                    }
                }
            }
            foreach (var moved in toTwoHand) pool.twoHand.Add(moved);
            if (removed > 0) log.AppendLine("  Removed " + removed + " part(s) whose model is gone (they come back below if the prefab was only moved).");
            if (removed > 0 || renamed > 0) EditorUtility.SetDirty(pool);
        }

        // ---------------------------------------------------------------- templates (clips + moveset come from existing definitions)
        static void FindTemplates(LoadoutPool pool)
        {
            if (pool.oneHandTemplate == null) pool.oneHandTemplate = FindDefinition("Sword") ?? FindByClass(WeaponClass.OneHand);
            if (pool.twoHandTemplate == null) pool.twoHandTemplate = FindDefinition("Greatsword") ?? FindByClass(WeaponClass.TwoHand);
            if (pool.dualTemplate == null) pool.dualTemplate = FindDefinition("Dual Knives") ?? FindByClass(WeaponClass.DualOneHand);
            if (pool.shieldTemplate == null) pool.shieldTemplate = FindDefinition("Sword & Round Shield") ?? FindByClass(WeaponClass.OneHandAndShield);

            if (pool.oneHandTemplate == null || pool.twoHandTemplate == null || pool.dualTemplate == null || pool.shieldTemplate == null)
                Debug.LogWarning("[Loadouts] A template weapon is missing (" + (pool.oneHandTemplate == null ? "one-hand " : "") + (pool.twoHandTemplate == null ? "two-hand " : "")
                                 + (pool.dualTemplate == null ? "dual " : "") + (pool.shieldTemplate == null ? "shield " : "")
                                 + "). Run Tools > Kaiju > Weapons > Setup Weapon Scramble and Create Shield Loadouts first, then this again.");
        }

        static WeaponDefinition FindDefinition(string displayName)
        {
            var asset = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(DataFolder + "/" + displayName + ".asset");
            return asset;
        }

        static WeaponDefinition FindByClass(WeaponClass cls)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:WeaponDefinition"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.Contains("/Armoury/")) continue;       // the single-weapon entries of the Book are not templates
                var d = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(path);
                if (d != null && d.weaponClass == cls) return d;
            }
            return null;
        }

        // ---------------------------------------------------------------- selection screen / hub (GameController)
        static bool AddToController(LoadoutPool pool)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(ControllerPrefab) == null)
            {
                Debug.LogWarning("[Loadouts] GameController prefab not found at " + ControllerPrefab + ": drag the pool onto the 'Loadout Pool' field of the GameController yourself.");
                return false;
            }
            var root = PrefabUtility.LoadPrefabContents(ControllerPrefab);
            try
            {
                var gc = root.GetComponent<GameController>();
                if (gc == null) return false;
                var so = new SerializedObject(gc);
                var prop = so.FindProperty("loadoutPool");
                if (prop == null)
                {
                    Debug.LogWarning("[Loadouts] The GameController script is the old one (no 'loadoutPool' field). Copy Game/GameController.cs from this package into the project first.");
                    return false;
                }
                prop.objectReferenceValue = pool;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, ControllerPrefab);
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // ---------------------------------------------------------------- arena
        static bool AddToSpawner(LoadoutPool pool)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(ArenaPrefab) == null)
            {
                Debug.LogWarning("[Loadouts] Arena prefab not found at " + ArenaPrefab + ": drag the pool onto the Weapon Spawner's 'Pool' field yourself.");
                return false;
            }
            var root = PrefabUtility.LoadPrefabContents(ArenaPrefab);
            try
            {
                var spawner = root.GetComponent<WeaponSpawner>();
                if (spawner == null) return false;
                var so = new SerializedObject(spawner);
                var prop = so.FindProperty("pool");
                if (prop == null)
                {
                    Debug.LogWarning("[Loadouts] The WeaponSpawner script is the old one (no 'pool' field). Copy Items/WeaponSpawner.cs from this package into the project first.");
                    return false;
                }
                prop.objectReferenceValue = pool;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, ArenaPrefab);
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
#endif

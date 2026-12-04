#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using Game;
using UnityEditor;
using UnityEngine;
using Weaponary;

// Menu: Tools > Kaiju > Game > Set Up Roster Camp
//
// The fighter selection screen shows the waiting heroes of the roster doing mundane things around the edge (RosterStage).
// This fills the RosterStage prefab with what they need, and is safe to run again:
//  1. the training dummy (Trainingdummy_Base) gets the barbarian's material, if it still has no texture of its own,
//  2. the camp props that came in without their texture get one (the same fix as the AR shop models),
//  3. four CampSpot_0..3 markers are added to the prefab (move them to move the spots),
//  4. the camp activities are added (chopping wood, chopping food, training, resting by the fire, sleeping, fishing, picking a lock).
//     An activity that is already in the list (same label) keeps your tweaks; only a clip this tool put there itself and has since
//     replaced with a better one is swapped (Chopping food: Chop -> Working_A from Rig_Medium_Tools),
//  5. the relaxed standing poses for the circle are filled in, if that list is empty.
namespace KaijuTools
{
    public static class RosterCampSetup
    {
        const string DefaultRosterPrefab = "Assets/Prefabs/Game/RosterStage.prefab";
        const string ControllerPrefab = "Assets/Prefabs/AR/GameController.prefab";
        const string BarbarianMaterial = "Assets/Art/Characters/Humans/Materials/barbarian_texture.mat";

        [MenuItem("Tools/Kaiju/Game/Set Up Roster Camp")]
        public static void Run()
        {
            var log = new StringBuilder();
            _clips = null;

            var barbarian = AssetDatabase.LoadAssetAtPath<Material>(BarbarianMaterial);
            if (barbarian == null) log.AppendLine("  The barbarian's material was not found at " + BarbarianMaterial + ".");
            var dummy = FindModel("Trainingdummy_Base");
            bool dummyFixed = FixDummy(dummy, barbarian, log);

            var props = new List<string>();
            foreach (var n in new[] { "log_split", "Table_Small", "Campfire_Logs", "bed_floor", "bucket_water", "fishing_rod", "chest" })
            {
                var m = FindModel(n);
                if (m != null) props.Add(AssetDatabase.GetAssetPath(m));
            }
            int textured = ShopArSetup.FixMaterials(props, log);
            if (textured > 0) log.AppendLine("  Gave textures to " + textured + " camp prop(s).");

            string path = RosterPrefabPath();
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
            {
                Debug.LogError("[RosterCamp] No RosterStage prefab at " + path + ". Run Tools > Kaiju > Game > Create Game Prefabs first.");
                return;
            }

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var rs = root.GetComponent<RosterStage>();
                if (rs == null)
                {
                    Debug.LogError("[RosterCamp] " + path + " has no RosterStage on its root.");
                    return;
                }
                EnsureSpots(root, rs, log);
                AddActivities(rs, dummy, dummyFixed ? null : barbarian, log);
                FillAtEase(rs, log);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[RosterCamp] Done (" + path + ").\n" + log);
        }

        static string RosterPrefabPath()
        {
            var gc = AssetDatabase.LoadAssetAtPath<GameController>(ControllerPrefab);
            if (gc != null && gc.rosterStagePrefab != null)
            {
                string p = AssetDatabase.GetAssetPath(gc.rosterStagePrefab);
                if (!string.IsNullOrEmpty(p)) return p;
            }
            return DefaultRosterPrefab;
        }

        // ------------------------------------------------------------------ the training dummy
        // Remaps its materials that have no texture to the barbarian's. True if the model now shows a texture (fixed now or before).
        static bool FixDummy(GameObject dummy, Material barbarian, StringBuilder log)
        {
            if (dummy == null) { log.AppendLine("  Trainingdummy_Base was not found: the training activity is skipped."); return false; }
            string path = AssetDatabase.GetAssetPath(dummy);
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            var broken = new List<Material>();
            int materials = 0;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                var m = o as Material;
                if (m == null) continue;
                materials++;
                if (m.mainTexture == null) broken.Add(m);
            }

            bool external = false;
            foreach (var r in dummy.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                    if (m != null && AssetDatabase.GetAssetPath(m) != path && m.mainTexture != null) external = true;

            if (broken.Count == 0 && (materials > 0 || external)) { log.AppendLine("  Training dummy: already has a material with a texture, left alone."); return true; }
            if (barbarian == null || importer == null) return false;
            if (broken.Count == 0) { log.AppendLine("  Training dummy: no material slots to remap; the camp puts the barbarian's material on it instead."); return false; }

            foreach (var m in broken) importer.AddRemap(new AssetImporter.SourceAssetIdentifier(m), barbarian);
            importer.SaveAndReimport();
            log.AppendLine("  Training dummy: now uses the barbarian's material (" + broken.Count + " slot(s)).");
            return true;
        }

        // ------------------------------------------------------------------ spots
        static void EnsureSpots(GameObject root, RosterStage rs, StringBuilder log)
        {
            bool assigned = rs.campSpots != null && rs.campSpots.Length > 0;
            foreach (var t in rs.campSpots ?? new Transform[0]) if (t == null) assigned = false;
            if (assigned) return;

            var spots = new Transform[RosterStage.CampSpotCount];
            for (int i = 0; i < spots.Length; i++)
            {
                string name = "CampSpot_" + i;
                var t = root.transform.Find(name);
                if (t == null)
                {
                    t = new GameObject(name).transform;
                    t.SetParent(root.transform, false);
                    t.localPosition = RosterStage.DefaultCampSpots[i];
                    t.localRotation = Quaternion.Euler(0f, RosterStage.DefaultCampYaw[i], 0f);
                }
                spots[i] = t;
            }
            rs.campSpots = spots;
            log.AppendLine("  Added the camp spots CampSpot_0..3 (move them in the prefab; their Y rotation turns the hero).");
        }

        // ------------------------------------------------------------------ activities
        static void AddActivities(RosterStage rs, GameObject dummy, Material dummyMaterial, StringBuilder log)
        {
            if (rs.campActivities == null) rs.campActivities = new List<RosterStage.CampActivity>();
            var have = new HashSet<string>();
            foreach (var a in rs.campActivities) if (a != null && !string.IsNullOrEmpty(a.label)) have.Add(a.label);

            var wanted = new List<RosterStage.CampActivity>();

            var chopping = Clip("Chopping", "Chop");
            if (chopping != null)
                wanted.Add(new RosterStage.CampActivity
                {
                    label = "Chopping wood", clip = chopping, restSeconds = new Vector2(0.3f, 1.0f),
                    tool = Weapon("Woodcutters_Axe", "axe"), heroYaw = -30f,
                    prop = FindModel("log_split"), propOffset = new Vector3(0f, 0f, 0.75f), propYaw = 90f
                });

            var chop = Clip("Working_A", "Work_A", "Chop", "Melee_1H_Attack_Chop");   // Working_A: busy hands at a bench (Rig_Medium_Tools)
            if (chop != null)
                wanted.Add(new RosterStage.CampActivity
                {
                    label = "Chopping food", clip = chop, restSeconds = new Vector2(0.4f, 1.2f),
                    tool = Weapon("Knife", "dagger"), heroYaw = 70f,
                    prop = FindModel("Table_Small"), propOffset = new Vector3(0f, 0f, 0.6f)
                });

            if (dummy != null)
                wanted.Add(new RosterStage.CampActivity
                {
                    label = "Training dummy", ownWeapon = true, clip = Clip("Melee_1H_Attack_Chop", "Melee_Unarmed_Attack_Punch_A"),
                    restSeconds = new Vector2(0.6f, 1.6f), heroYaw = 90f,
                    prop = dummy, propOffset = new Vector3(0f, 0f, 1.1f), propYaw = 180f, propMaterial = dummyMaterial
                });

            var sit = Clip("Sit_Floor_Idle", "Sit_Chair_Idle");
            if (sit != null)
                wanted.Add(new RosterStage.CampActivity
                {
                    label = "Resting by the fire", clip = sit, heroYaw = 35f,
                    prop = FindModel("Campfire_Logs") ?? FindModel("Campfire_Base"), propOffset = new Vector3(0f, 0f, 0.9f)
                });

            var lieIdle = Clip("Lie_Idle");
            var lieDown = lieIdle == null ? Clip("Lie_Down") : null;
            if (lieIdle != null || lieDown != null)
                wanted.Add(new RosterStage.CampActivity
                {
                    label = "Sleeping", clip = lieIdle ?? lieDown, holdLastFrame = lieIdle == null, heroYaw = 90f,
                    heroOffset = new Vector3(0f, 0.05f, 0f),
                    prop = FindModel("bed_floor") ?? FindModel("bed_A_single"), propOffset = new Vector3(0f, 0f, -0.35f)
                });

            var fishing = Clip("Fishing_Idle", "Fishing_Reeling", "Fishing_Cast");
            var rod = FindModel("fishing_rod") ?? FindModelContaining("fishingrod", "fishing_rod", "fishing rod", "rod_fishing");
            if (fishing != null && rod != null)
                wanted.Add(new RosterStage.CampActivity
                {
                    label = "Fishing", clip = fishing, heroYaw = 20f, handProp = rod,
                    prop = FindModel("bucket_water") ?? FindModel("bucket_empty"), propOffset = new Vector3(0.6f, 0f, 0.3f)
                });

            var lockpick = Clip("Lockpicking", "Lockpick");
            var chest = FindModel("chest");
            if (lockpick != null && chest != null)
                wanted.Add(new RosterStage.CampActivity
                {
                    label = "Picking a lock", clip = lockpick, restSeconds = new Vector2(0.2f, 0.8f), heroYaw = 60f,
                    prop = chest, propOffset = new Vector3(0f, 0f, 0.55f), propYaw = 180f
                });
            else if (!have.Contains("Fishing"))
                log.AppendLine("  Fishing: skipped (" + (rod == null ? "no fishing rod model (a name with 'FishingRod' or 'fishing_rod')" : "") +
                               (rod == null && fishing == null ? " and " : "") + (fishing == null ? "no fishing animation (a clip called Fishing_Idle or Fishing)" : "") +
                               "). Add it and run this again.");

            // better clips for activities this tool added earlier, but only where the old default is still there (your own choice is kept)
            var upgrades = new[] { new[] { "Chopping food", "Chop", "Working_A" } };
            foreach (var u in upgrades)
                foreach (var a in rs.campActivities)
                {
                    if (a == null || a.label != u[0] || a.clip == null || a.clip.name != u[1]) continue;
                    var better = Clip(u[2]);
                    if (better == null) continue;
                    a.clip = better;
                    log.AppendLine("  " + a.label + ": now uses " + better.name + " (was " + u[1] + ").");
                }

            int added = 0;
            foreach (var a in wanted)
            {
                if (have.Contains(a.label)) continue;
                rs.campActivities.Add(a);
                added++;
                log.AppendLine("  Activity added: " + a.label + "  (clip " + (a.clip != null ? a.clip.name : "own weapon") +
                               (a.prop != null ? ", prop " + a.prop.name : ", no prop found") + (a.tool != null ? ", tool " + a.tool.displayName : "") + ")");
            }
            if (added == 0) log.AppendLine("  Activities: nothing new to add (" + rs.campActivities.Count + " in the list; existing ones are left as they are).");
        }

        static void FillAtEase(RosterStage rs, StringBuilder log)
        {
            if (rs.atEaseClips == null) rs.atEaseClips = new List<AnimationClip>();
            if (rs.atEaseClips.Count > 0) return;
            foreach (var n in new[] { "Idle_A", "Idle_B" })
            {
                var c = Clip(n);
                if (c != null) rs.atEaseClips.Add(c);
            }
            log.AppendLine("  Relaxed poses for the circle: " + rs.atEaseClips.Count + " clip(s).");
        }

        // ------------------------------------------------------------------ lookups
        static Dictionary<string, AnimationClip> _clips;

        // A clip by name from the animation FBX files (Rig_Medium first). The first name that exists wins.
        static AnimationClip Clip(params string[] names)
        {
            if (_clips == null)
            {
                _clips = new Dictionary<string, AnimationClip>();
                var paths = new List<string>();
                foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/Animations" })) paths.Add(AssetDatabase.GUIDToAssetPath(guid));
                paths.Sort((a, b) => (a.Contains("Rig_Medium") ? 0 : 1).CompareTo(b.Contains("Rig_Medium") ? 0 : 1));
                foreach (var p in paths)
                    foreach (var o in AssetDatabase.LoadAllAssetsAtPath(p))
                    {
                        var c = o as AnimationClip;
                        if (c == null || c.name.StartsWith("__preview__")) continue;
                        if (!_clips.ContainsKey(c.name)) _clips.Add(c.name, c);
                    }
            }
            foreach (var n in names)
            {
                AnimationClip c;
                if (_clips.TryGetValue(n, out c)) return c;
            }
            return null;
        }

        // A model (FBX or prefab) by exact file name, anywhere under Assets/Art first, then anywhere.
        static GameObject FindModel(string fileName)
        {
            foreach (var folder in new[] { "Assets/Art", "Assets" })
            {
                if (!AssetDatabase.IsValidFolder(folder)) continue;
                foreach (var guid in AssetDatabase.FindAssets(fileName, new[] { folder }))
                {
                    string p = AssetDatabase.GUIDToAssetPath(guid);
                    string ext = Path.GetExtension(p).ToLowerInvariant();
                    if (ext != ".fbx" && ext != ".prefab") continue;
                    if (!string.Equals(Path.GetFileNameWithoutExtension(p), fileName, System.StringComparison.OrdinalIgnoreCase)) continue;
                    var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                    if (go != null) return go;
                }
            }
            return null;
        }

        static GameObject FindModelContaining(params string[] parts)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:GameObject", new[] { "Assets" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                string ext = Path.GetExtension(p).ToLowerInvariant();
                if (ext != ".fbx" && ext != ".prefab") continue;
                string n = Path.GetFileNameWithoutExtension(p).ToLowerInvariant();
                foreach (var part in parts)
                    if (n.Contains(part))
                    {
                        var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                        if (go != null) return go;
                    }
            }
            return null;
        }

        // A weapon definition whose model name contains one of these (first match wins, in the order given).
        static WeaponDefinition Weapon(params string[] parts)
        {
            var defs = new List<WeaponDefinition>();
            foreach (var guid in AssetDatabase.FindAssets("t:WeaponDefinition"))
            {
                var d = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (d != null && d.visualPrefab != null && !d.bossOnly && d.weaponClass == WeaponClass.OneHand) defs.Add(d);
            }
            foreach (var part in parts)
                foreach (var d in defs)
                    if (d.visualPrefab.name.IndexOf(part, System.StringComparison.OrdinalIgnoreCase) >= 0) return d;
            return null;
        }
    }
}
#endif

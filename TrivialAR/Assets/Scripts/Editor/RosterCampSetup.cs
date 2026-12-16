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
//  1. the training dummy (Trainingdummy_Base) gets its own picture (avianswordsman_texture.png); the barbarian's material is only a
//     fallback when that picture is not in the project (and is swapped out again once it is),
//  2. the camp props that came in without their texture get one (the same fix as the AR shop models),
//  3. three CampSpot_0..2 markers are added to the prefab (move them to move the spots). Markers still standing where the
//     first version put them are moved to the new spots (left, behind the middle, right); a fourth such marker is removed.
//     A marker you moved yourself is left alone,
//  4. the camp activities are added (chopping wood, chopping food, training, resting by the fire, sleeping, fishing, picking a lock, sawing).
//     An activity that is already in the list (same label) keeps your tweaks; only a clip this tool put there itself and has since
//     replaced with a better one is swapped (Chopping food: Chop -> Working_A from Rig_Medium_Tools),
//  5. the relaxed standing poses for the circle are filled in, if that list is empty,
//  6. the ground: building_dirt in place of the floor disc and carpet_round_large under each camp hero (only where those fields are still empty),
//  7. log and table placements: the chopping log further off, the food table smaller and further off (only while still at the first values),
//  8. second props and hand placements: log_A to chop with a log pile behind, a jack-o'-lantern on the food table, the fishing rod as held in the
//     test scene, no pause between wood-chopping swings (only where those are still empty or at this tool's earlier values),
//  9. sawing (Sawing from Rig_Medium_Tools, the saw in hand turned 180 on Y, a log in front). The saw is a prop held in the hand, not a
//     weapon, and gets the tools_bits_texture material like the fishing rod. A "Digging" activity from an earlier run is removed.
namespace KaijuTools
{
    public static class RosterCampSetup
    {
        const string DefaultRosterPrefab = "Assets/Prefabs/Game/RosterStage.prefab";
        const string ControllerPrefab = "Assets/Prefabs/AR/GameController.prefab";
        const string BarbarianMaterial = "Assets/Art/Characters/Humans/Materials/barbarian_texture.mat";
        const float ChestDistance = 1.1f;   // "Picking a lock": chest in front of the hero, in the hero's own units
        static readonly Vector3 LogOffset = new Vector3(0f, 0f, 1.27f);     // "Chopping wood": the log where the axe lands (Carl's placement by hand)
        static readonly Vector3 TableOffset = new Vector3(0f, 0f, 0.8f);    // "Chopping food": a smaller table, a little further off
        const float TableScale = 0.6f;                                        // Carl: 0.06 on screen instead of 0.1
        // "Chopping wood": a log pile behind and to the right of the woodcutter (Carl's placement by hand in the test scene)
        static readonly Vector3 LogPileOffset = new Vector3(0.71f, 0f, -1.08f);
        const float LogPileYaw = 180f, LogPileScale = 0.625f;
        const float PumpkinScale = 0.3f;                                      // "Chopping food": a jack-o'-lantern on the table, being carved
        // "Fishing": the rod in the hand (Carl's placement by hand in the test scene)
        static readonly Vector3 RodOffset = new Vector3(-0.007f, 0.044f, -0.024f);
        static readonly Vector3 RodEuler = new Vector3(20f, -95f, -70f);
        // "Sawing": the saw came in backwards, turned around on Y (Carl)
        static readonly Vector3 SawEuler = new Vector3(0f, 180f, 0f);
        // "Fishing": the water bucket beside him, a good deal bigger (Carl's placement by hand in the test scene)
        static readonly Vector3 BucketOffset = new Vector3(0.75f, 0f, 0.30f);
        const float BucketScale = 3.5f;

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
            foreach (var n in new[] { "log_split", "log_A", "log_stacks", "pumpkin_yellow_jackolantern", "Table_Small", "Campfire_Logs", "bed_floor", "bucket_water", "fishing_rod", "saw", "log_B", "chest", "building_dirt", "carpet_round_large" })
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
                FillGround(rs, log);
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

            // its own picture (avianswordsman_texture.png) when it is in the project; an earlier run may have put the barbarian's material on it
            string ownTex = ShopArSetup.FindReferencedTexture(path);
            var own = ownTex != null ? ShopArSetup.GetOrMakeMaterial(ownTex) : null;
            if (own != null && importer != null)
            {
                bool swapped = false;
                foreach (var kv in new List<KeyValuePair<AssetImporter.SourceAssetIdentifier, Object>>(importer.GetExternalObjectMap()))
                    if (kv.Key.type == typeof(Material) && barbarian != null && kv.Value == barbarian) { importer.AddRemap(kv.Key, own); swapped = true; }
                if (swapped)
                {
                    importer.SaveAndReimport();
                    log.AppendLine("  Training dummy: now uses its own picture " + Path.GetFileName(ownTex) + " (was the barbarian's).");
                    return true;
                }
            }

            bool external = false;
            foreach (var r in dummy.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                    if (m != null && AssetDatabase.GetAssetPath(m) != path && m.mainTexture != null) external = true;

            if (broken.Count == 0 && (materials > 0 || external)) { log.AppendLine("  Training dummy: already has a material with a texture, left alone."); return true; }
            var target = own != null ? own : barbarian;
            if (target == null || importer == null) return false;
            if (broken.Count == 0) { log.AppendLine("  Training dummy: no material slots to remap; the camp puts the barbarian's material on it instead."); return false; }

            foreach (var m in broken) importer.AddRemap(new AssetImporter.SourceAssetIdentifier(m), target);
            importer.SaveAndReimport();
            log.AppendLine("  Training dummy: now uses " + (own != null ? "its own picture " + Path.GetFileName(ownTex) : "the barbarian's material (avianswordsman_texture.png is not in the project)") +
                           " (" + broken.Count + " slot(s)).");
            return true;
        }

        // ------------------------------------------------------------------ spots
        static void EnsureSpots(GameObject root, RosterStage rs, StringBuilder log)
        {
            MoveOldSpots(root, rs, log);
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

        // The first camp had four spots close to the floor. Markers still at those first positions go to the new three spots; a leftover fourth
        // is removed. Markers you moved are kept. Running it again changes nothing (the markers are no longer at the old positions).
        static void MoveOldSpots(GameObject root, RosterStage rs, StringBuilder log)
        {
            if (rs.campSpots == null || rs.campSpots.Length == 0) return;
            var keep = new List<Transform>();
            int moved = 0, removed = 0;
            for (int i = 0; i < rs.campSpots.Length; i++)
            {
                var t = rs.campSpots[i];
                if (t == null) continue;
                bool old = i < RosterStage.OldCampSpots.Length && (t.localPosition - RosterStage.OldCampSpots[i]).sqrMagnitude < 1e-6f;
                if (old && i >= RosterStage.CampSpotCount)
                {
                    Object.DestroyImmediate(t.gameObject);
                    removed++;
                    continue;
                }
                if (old)
                {
                    t.localPosition = RosterStage.DefaultCampSpots[i];
                    t.localRotation = Quaternion.Euler(0f, RosterStage.DefaultCampYaw[i], 0f);
                    moved++;
                }
                keep.Add(t);
            }
            if (moved == 0 && removed == 0) return;
            rs.campSpots = keep.ToArray();
            log.AppendLine("  Camp spots: moved " + moved + " to the new places (left, behind the middle, right)" + (removed > 0 ? ", removed " + removed + " spare one(s)" : "") + ".");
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
                    label = "Chopping wood", clip = chopping,
                    tool = Weapon("Woodcutters_Axe", "axe"), heroYaw = -30f,
                    prop = FindModel("log_A") ?? FindModel("log_split"), propOffset = LogOffset, propYaw = 90f,
                    extraProp = FindModel("log_stacks"), extraPropOffset = LogPileOffset, extraPropYaw = LogPileYaw, extraPropScale = LogPileScale
                });

            var chop = Clip("Working_A", "Work_A", "Chop", "Melee_1H_Attack_Chop");   // Working_A: busy hands at a bench (Rig_Medium_Tools)
            if (chop != null)
                wanted.Add(new RosterStage.CampActivity
                {
                    label = "Chopping food", clip = chop, restSeconds = new Vector2(0.4f, 1.2f),
                    tool = Weapon("Knife", "dagger"), heroYaw = 70f,
                    prop = FindModel("Table_Small"), propOffset = TableOffset, propScale = TableScale,
                    extraProp = FindModel("pumpkin_yellow_jackolantern"), extraOnTopOfProp = true, extraPropYaw = 180f, extraPropScale = PumpkinScale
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
                    label = "Fishing", clip = fishing, heroYaw = 20f, handProp = rod, handPropOffset = RodOffset, handPropEuler = RodEuler,
                    prop = FindModel("bucket_water") ?? FindModel("bucket_empty"), propOffset = BucketOffset, propScale = BucketScale
                });

            var lockpick = Clip("Lockpicking", "Lockpick");
            var chest = FindModel("chest");
            if (lockpick != null && chest != null)
                wanted.Add(new RosterStage.CampActivity
                {
                    label = "Picking a lock", clip = lockpick, restSeconds = new Vector2(0.2f, 0.8f), heroYaw = 60f,
                    prop = chest, propOffset = new Vector3(0f, 0f, ChestDistance), propYaw = 180f
                });
            else if (!have.Contains("Fishing"))
                log.AppendLine("  Fishing: skipped (" + (rod == null ? "no fishing rod model (a name with 'FishingRod' or 'fishing_rod')" : "") +
                               (rod == null && fishing == null ? " and " : "") + (fishing == null ? "no fishing animation (a clip called Fishing_Idle or Fishing)" : "") +
                               "). Add it and run this again.");

            var sawing = Clip("Sawing", "Saw");
            var saw = FindModel("saw");
            if (sawing != null && saw != null)
                wanted.Add(new RosterStage.CampActivity
                {
                    label = "Sawing", clip = sawing, heroYaw = -45f, handProp = saw, handPropEuler = SawEuler,
                    prop = FindModel("log_B") ?? FindModel("log_A"), propOffset = new Vector3(0f, 0f, 0.9f), propYaw = 90f
                });
            else if (!have.Contains("Sawing"))
                log.AppendLine("  Sawing: skipped (" + (saw == null ? "no model called saw" : "no Sawing animation") + ").");

            // Digging was taken out (the shovel did not work with the animation): remove it if an earlier run added it
            int dug = rs.campActivities.RemoveAll(a => a != null && a.label == "Digging");
            if (dug > 0) { have.Remove("Digging"); log.AppendLine("  Digging: removed."); }

            // the saw is held backwards at the first rotation: turned 180 on Y, but only while still at zero (your own rotation is kept)
            foreach (var a in rs.campActivities)
                if (a != null && a.label == "Sawing" && a.handPropEuler == Vector3.zero)
                {
                    a.handPropEuler = SawEuler;
                    log.AppendLine("  Sawing: the saw is turned around (180 on Y).");
                }

            // better clips for activities this tool added earlier, but only where the old default is still there (your own choice is kept)
            // the chest of "Picking a lock" stood inside the hero; moved back, but only if it is still at the first distance
            foreach (var a in rs.campActivities)
                if (a != null && a.label == "Picking a lock" && (a.propOffset - new Vector3(0f, 0f, 0.55f)).sqrMagnitude < 1e-6f)
                {
                    a.propOffset = new Vector3(0f, 0f, ChestDistance);
                    log.AppendLine("  Picking a lock: the chest now stands further from the hero.");
                }

            // the log stood too close (the axe went past it), the table was too big and too close: moved, but only if still at the first values
            foreach (var a in rs.campActivities)
            {
                if (a == null) continue;
                if (a.label == "Chopping wood" && (a.propOffset - new Vector3(0f, 0f, 0.75f)).sqrMagnitude < 1e-6f)
                {
                    a.propOffset = LogOffset;
                    log.AppendLine("  Chopping wood: the log now stands where the axe lands.");
                }
                if (a.label == "Chopping food" && (a.propOffset - new Vector3(0f, 0f, 0.6f)).sqrMagnitude < 1e-6f && Mathf.Abs(a.propScale - 1f) < 1e-4f)
                {
                    a.propOffset = TableOffset;
                    a.propScale = TableScale;
                    log.AppendLine("  Chopping food: the table is smaller and a little further off.");
                }
                if (a.label == "Chopping food" && Mathf.Abs(a.propScale - 0.75f) < 1e-4f)
                {
                    a.propScale = TableScale;
                    log.AppendLine("  Chopping food: the table is smaller again.");
                }

                // round three (each only while that value is still what this tool put there, or empty)
                if (a.label == "Chopping wood")
                {
                    if ((a.restSeconds - new Vector2(0.3f, 1.0f)).sqrMagnitude < 1e-6f)
                    {
                        a.restSeconds = Vector2.zero;
                        log.AppendLine("  Chopping wood: no pause between swings.");
                    }
                    var logA = FindModel("log_A");
                    if (logA != null && a.prop != null && a.prop.name == "log_split")
                    {
                        a.prop = logA;
                        log.AppendLine("  Chopping wood: log_A in place of log_split.");
                    }
                    if (a.extraProp == null && FindModel("log_stacks") != null)
                    {
                        a.extraProp = FindModel("log_stacks");
                        a.extraPropOffset = LogPileOffset;
                        a.extraPropYaw = LogPileYaw;
                        a.extraPropScale = LogPileScale;
                        a.extraOnTopOfProp = false;
                        log.AppendLine("  Chopping wood: a log pile behind the woodcutter.");
                    }
                }
                if (a.label == "Chopping food" && a.extraProp == null && FindModel("pumpkin_yellow_jackolantern") != null)
                {
                    a.extraProp = FindModel("pumpkin_yellow_jackolantern");
                    a.extraOnTopOfProp = true;
                    a.extraPropOffset = Vector3.zero;
                    a.extraPropYaw = 180f;
                    a.extraPropScale = PumpkinScale;
                    log.AppendLine("  Chopping food: a jack-o'-lantern on the table.");
                }
                if (a.label == "Fishing" && (a.propOffset - new Vector3(0.6f, 0f, 0.3f)).sqrMagnitude < 1e-6f && Mathf.Abs(a.propScale - 1f) < 1e-4f)
                {
                    a.propOffset = BucketOffset;
                    a.propScale = BucketScale;
                    log.AppendLine("  Fishing: the bucket is bigger and stands where it was placed in the test scene.");
                }
                if (a.label == "Fishing" && a.handPropEuler == Vector3.zero && a.handPropOffset == Vector3.zero)
                {
                    a.handPropOffset = RodOffset;
                    a.handPropEuler = RodEuler;
                    log.AppendLine("  Fishing: the rod is held as placed in the test scene.");
                }
            }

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

        // The dirt patch and the camp rugs. A model you chose yourself is kept.
        static void FillGround(RosterStage rs, StringBuilder log)
        {
            if (rs.groundModel == null)
            {
                rs.groundModel = FindModel("building_dirt");
                log.AppendLine(rs.groundModel != null ? "  Ground: building_dirt in place of the floor disc." : "  Ground: building_dirt was not found, the plain disc stays.");
            }
            if (rs.campRugModel == null)
            {
                rs.campRugModel = FindModel("carpet_round_large");
                log.AppendLine(rs.campRugModel != null ? "  Camp rugs: carpet_round_large under each waiting hero." : "  Camp rugs: carpet_round_large was not found, no rugs.");
            }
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

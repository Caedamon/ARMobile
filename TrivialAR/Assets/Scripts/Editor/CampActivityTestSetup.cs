#if UNITY_EDITOR
using System.Collections.Generic;
using Combat;
using Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Weaponary;

// Menu: Tools > Kaiju > Game > Build Camp Activity Test Scene
//
// Builds (or rebuilds) Assets/Scenes/Test/CampActivityTest.unity: a camera, a light and a CampActivityGallery that, in Play mode, shows one hero
// doing every camp activity of the RosterStage prefab side by side (the same code as the selection screen). Step through them with the arrow keys.
// Safe to run again: the scene is made afresh each time from the current prefabs. It is not added to the build.
namespace KaijuTools
{
    public static class CampActivityTestSetup
    {
        const string ScenePath = "Assets/Scenes/Test/CampActivityTest.unity";
        const string ControllerPrefab = "Assets/Prefabs/AR/GameController.prefab";
        const string DefaultRosterPrefab = "Assets/Prefabs/Game/RosterStage.prefab";

        [MenuItem("Tools/Kaiju/Game/Build Camp Activity Test Scene")]
        public static void Run()
        {
            var gc = AssetDatabase.LoadAssetAtPath<GameController>(ControllerPrefab);
            if (gc == null) { Debug.LogError("[CampTest] No GameController prefab at " + ControllerPrefab + "."); return; }
            var stage = gc.rosterStagePrefab != null ? gc.rosterStagePrefab : AssetDatabase.LoadAssetAtPath<RosterStage>(DefaultRosterPrefab);
            if (stage == null) { Debug.LogError("[CampTest] No RosterStage prefab (GameController has none, and nothing at " + DefaultRosterPrefab + ")."); return; }
            if (gc.catalog == null) { Debug.LogError("[CampTest] The GameController prefab has no fighter catalog."); return; }

            AnimationPack pack = null;
            foreach (var guid in AssetDatabase.FindAssets("t:AnimationPack"))
            {
                pack = AssetDatabase.LoadAssetAtPath<AnimationPack>(AssetDatabase.GUIDToAssetPath(guid));
                if (pack != null) break;
            }
            if (pack == null) Debug.LogWarning("[CampTest] No Animation Pack found: the heroes will keep their normal idle.");

            // read now: opening the new scene can unload the prefab asset these references point to
            string stageName = stage.name;
            int activityCount = stage.campActivities != null ? stage.campActivities.Count : 0;

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.62f, 0.70f);
            cam.nearClipPlane = 0.01f;
            camGo.transform.position = new Vector3(0f, 1f, -2f);

            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.6f);

            var galleryGo = new GameObject("CampActivityGallery");
            var g = galleryGo.AddComponent<CampActivityGallery>();
            g.stagePrefab = stage;
            g.catalog = gc.catalog;
            g.showcaseWeapons = new List<WeaponDefinition>(gc.showcaseWeapons);
            g.loadoutPool = gc.loadoutPool;
            g.animationPack = pack;
            g.viewCamera = cam;
            g.stageMaterial = gc.stageMaterial;

            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
            Debug.Log("[CampTest] Built " + ScenePath + " (" + activityCount + " activities on " + stageName +
                      "). Press Play; Left/Right step through them, Space shows all, N rolls another hero.");
        }
    }
}
#endif

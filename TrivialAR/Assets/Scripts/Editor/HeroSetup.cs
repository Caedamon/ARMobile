// File: Assets/Scripts/Editor/HeroSetup.cs
#if UNITY_EDITOR
using System.Linq;
using Game;
using UnityEditor;
using UnityEngine;

// Tools > Kaiju > Book > Set Up Hero Pages
// Plugs the combat balance asset (CombatTuning) into the BookStage prefab(s), so the numbers on the Hero pages (dodge, attack speed, poise)
// are worked out with the SAME values as the fights. Without this the pages use the built-in defaults, which are right only if you never
// changed the Combat Tuning asset. Safe to run again; it only fills an empty slot.
namespace KaijuTools
{
    public static class HeroSetup
    {
        [MenuItem("Tools/Kaiju/Book/Set Up Hero Pages")]
        static void Run()
        {
            var tunings = AssetDatabase.FindAssets("t:CombatTuning").Select(AssetDatabase.GUIDToAssetPath).ToList();
            Combat.CombatTuning tuning = tunings.Count > 0 ? AssetDatabase.LoadAssetAtPath<Combat.CombatTuning>(tunings[0]) : null;
            if (tunings.Count > 1)
                Debug.LogWarning("[Hero] More than one Combat Tuning asset found (" + string.Join(", ", tunings.ToArray()) + "). Using the first. Assign the right one on the BookStage prefab if that is not the one the arena uses.");

            int books = 0;
            foreach (var path in AssetDatabase.FindAssets("BookStage t:Prefab").Select(AssetDatabase.GUIDToAssetPath).ToList())
            {
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var stage = root.GetComponent<BookStage>();
                    if (stage == null) continue;
                    var so = new SerializedObject(stage);
                    var p = so.FindProperty("combatTuning");
                    if (p == null) { Debug.LogWarning("[Hero] The BookStage on " + path + " has no 'combatTuning' field (install Hero1 first)."); continue; }
                    if (p.objectReferenceValue == null && tuning != null) p.objectReferenceValue = tuning;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    books++;
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            AssetDatabase.SaveAssets();

            string msg = "Book prefabs set up: " + books + (books == 0 ? "  (none found: run Tools > Kaiju > Game > Create Book Prefabs first)" : "") + ".\n" +
                         (tuning != null ? "Combat Tuning: " + tunings[0] : "No Combat Tuning asset found: the pages use the built-in defaults (run Tools > Kaiju > Combat > Create Combat Tuning, then this again).");
            Debug.Log("[Hero] " + msg.Replace("\n", " "));
            EditorUtility.DisplayDialog("Set up Hero pages", msg, "OK");
        }
    }
}
#endif

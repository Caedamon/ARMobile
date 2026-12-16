// File: Assets/Scripts/Editor/ExpansionBlueprintTools.cs
using UnityEditor;
using UnityEngine;

namespace KaijuTools
{
    /// <summary>
    /// Misc3: Tools > Kaiju > Expansion > Learn All Blueprints. Testing only: every stash piece on the Armoury list becomes a known blueprint in
    /// the save on this machine (shop.json), so the "Blueprint obtained" lines can be seen without 10 sightings each. Works in Play mode and
    /// outside it; safe to run twice (the second run learns nothing new). Editor only, so never in a build.
    /// </summary>
    public static class ExpansionBlueprintTools
    {
        [MenuItem("Tools/Kaiju/Expansion/Learn All Blueprints")]
        public static void LearnAll()
        {
            int n = Economy.ExpansionLoot.LearnAllBlueprints();
            Debug.Log("[Loot] Learn All Blueprints: " + n + " new" + (Application.isPlaying ? "." : " (outside Play mode: written to shop.json; Play mode loads it)."));
        }
    }
}

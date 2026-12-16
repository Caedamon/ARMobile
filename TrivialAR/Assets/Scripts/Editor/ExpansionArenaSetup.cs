// File: Assets/Scripts/Editor/ExpansionArenaSetup.cs
using System.Collections.Generic;
using System.Text;
using Fighters;
using UnityEditor;
using UnityEngine;

namespace KaijuTools
{
    /// <summary>
    /// Tools > Kaiju > Expansion > Set Up Expansion Arena. Safe to run again and again; it never overwrites what you have changed:
    ///  1. Makes Assets/Resources/ExpansionSettings.asset if it is missing (every Expansion Arena number lives there).
    ///  2. Fills the Test Heroes list with Farmer (Tank, Close), Cleric (Healer, Mid) and Space Ranger (Dealer, Far), only if the list is empty.
    ///  3. Gives each archetype its DRAFT combat nature, only where it is still Unassigned. The final assignments are confirmed before
    ///     Phase G; change any of them on the archetype asset and this tool leaves it alone.
    /// </summary>
    public static class ExpansionArenaSetup
    {
        const string SettingsPath = "Assets/Resources/ExpansionSettings.asset";

        // Draft natures by catalog model id (Carl's draft table). Models not listed stay Unassigned.
        static readonly Dictionary<string, CombatNature> DraftNatures = new Dictionary<string, CombatNature>
        {
            { "Male_Farmer", CombatNature.Physical }, { "Female_Farmer", CombatNature.Physical }, { "Barbarian", CombatNature.Physical },
            { "Ninja", CombatNature.Physical }, { "RogueHooded", CombatNature.Physical }, { "OrcRaider", CombatNature.Physical },
            { "OrcBrute", CombatNature.Physical },
            { "Paladin_with_Helmet", CombatNature.Magical }, { "Cleric", CombatNature.Magical }, { "Lorekeeper", CombatNature.Magical },
            { "Tiefling", CombatNature.Magical },
            { "Robot_One", CombatNature.Mechanical }, { "4GTN", CombatNature.Mechanical }, { "Engineer", CombatNature.Mechanical },
            { "SpaceRanger", CombatNature.Mechanical },
            { "Skeleton_Warrior", CombatNature.Undead }, { "Vampire", CombatNature.Undead }, { "Necromancer", CombatNature.Undead },
            { "Monstrosity", CombatNature.Undead },
        };

        [MenuItem("Tools/Kaiju/Expansion/Set Up Expansion Arena")]
        public static void Run()
        {
            var log = new StringBuilder("[Expansion] Set Up Expansion Arena finished.\n");

            // 1. settings asset
            var settings = AssetDatabase.LoadAssetAtPath<ExpansionSettings>(SettingsPath);
            if (settings == null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
                settings = ScriptableObject.CreateInstance<ExpansionSettings>();
                AssetDatabase.CreateAsset(settings, SettingsPath);
                log.AppendLine("1. Made " + SettingsPath + " with the default numbers.");
            }
            else log.AppendLine("1. Kept " + SettingsPath + " (already there).");

            // 2. test heroes
            if (settings.testHeroes == null) settings.testHeroes = new List<ExpansionSettings.TestHero>();
            if (settings.testHeroes.Count == 0)
            {
                settings.testHeroes.Add(new ExpansionSettings.TestHero { modelId = "Male_Farmer", tier = FighterTier.Normal, level = 5, combatClass = CombatClass.Tank, zone = DeployZone.Close });
                settings.testHeroes.Add(new ExpansionSettings.TestHero { modelId = "Cleric", tier = FighterTier.Normal, level = 5, combatClass = CombatClass.Healer, zone = DeployZone.Mid });
                settings.testHeroes.Add(new ExpansionSettings.TestHero { modelId = "SpaceRanger", tier = FighterTier.Normal, level = 5, combatClass = CombatClass.Dealer, zone = DeployZone.Far });
                EditorUtility.SetDirty(settings);
                log.AppendLine("2. Test heroes: Male_Farmer (Tank, Close), Cleric (Healer, Mid), SpaceRanger (Dealer, Far).");
            }
            else log.AppendLine("2. Kept your " + settings.testHeroes.Count + " test heroes.");

            // 3. draft combat natures
            int set = 0, kept = 0;
            var unlisted = new List<string>();
            foreach (var g in AssetDatabase.FindAssets("t:ArchetypeDefinition"))
            {
                var a = AssetDatabase.LoadAssetAtPath<ArchetypeDefinition>(AssetDatabase.GUIDToAssetPath(g));
                if (a == null || a.isCharacter) continue;
                if (a.combatNature != CombatNature.Unassigned) { kept++; continue; }
                CombatNature n = CombatNature.Unassigned;
                if (a.modelIds != null)
                    foreach (var id in a.modelIds)
                        if (!string.IsNullOrEmpty(id) && DraftNatures.TryGetValue(id, out n)) break;
                if (n == CombatNature.Unassigned) { unlisted.Add(a.displayName); continue; }
                a.combatNature = n;
                EditorUtility.SetDirty(a);
                set++;
            }
            log.AppendLine("3. Combat natures (draft): " + set + " set, " + kept + " already set (kept).");
            if (unlisted.Count > 0) log.AppendLine("   Left Unassigned (not in the draft table): " + string.Join(", ", unlisted.ToArray()));

            AssetDatabase.SaveAssets();
            log.AppendLine("Open the Expansion Arena from the hub (Editor and Development Builds only while Production Enabled is off).");
            Debug.Log(log.ToString());
            Selection.activeObject = settings;
        }
    }
}

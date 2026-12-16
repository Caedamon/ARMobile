// File: Assets/Scripts/Editor/ExpansionArmourySetup.cs
using System.Collections.Generic;
using System.Text;
using Fighters;
using UnityEditor;
using UnityEngine;
using Weaponary;

namespace KaijuTools
{
    /// <summary>
    /// Tools > Kaiju > Expansion > Set Up Expansion Armoury (Armoury1). Safe to run again and again; it only fills lists that are still EMPTY:
    ///  1. ExpansionSettings > Armoury Weapons: every single piece in Assets/Data/Armoury (one- and two-handed weapons, shields, books; not the
    ///     bosses' gear, never a character's own weapon) plus the single-piece signature weapons in Assets/Data/Weapons/Expansion (Weapons2:
    ///     large gear is for large heroes only; others' own weapons may be used, without the owner bonus). The stash saves pieces by these asset names.
    ///  2. ExpansionSettings > Starter Stash: a Low quality 1H sword, round shield, 2H axe and Apprentice's Wand.
    ///  3. Every run: takes any character-only weapon (Character Exclusive, e.g. the Space Ranger's rifle) or boss gear out of Armoury Weapons,
    ///     and anything but generic pieces (no large gear, nobody's own weapon) out of Starter Stash.
    /// To redo a list, empty it in the Inspector and run this again.
    /// </summary>
    public static class ExpansionArmourySetup
    {
        const string SettingsPath = "Assets/Resources/ExpansionSettings.asset";
        const string ArmouryFolder = "Assets/Data/Armoury";
        const string SignatureFolder = "Assets/Data/Weapons/Expansion";
        static readonly string[] StarterPaths =
        {
            ArmouryFolder + "/1H_Sword.asset",
            ArmouryFolder + "/Round_Shield.asset",
            ArmouryFolder + "/2H_Axe.asset",
            ArmouryFolder + "/1H_Wand.asset",
        };

        [MenuItem("Tools/Kaiju/Expansion/Set Up Expansion Armoury")]
        public static void Run()
        {
            var settings = AssetDatabase.LoadAssetAtPath<ExpansionSettings>(SettingsPath);
            if (settings == null)
            {
                Debug.LogWarning("[Armoury] No " + SettingsPath + ". Run Tools > Kaiju > Expansion > Set Up Expansion Arena first, then this again.");
                return;
            }
            var log = new StringBuilder("[Armoury] Set Up Expansion Armoury finished.\n");
            Undo.RecordObject(settings, "Set Up Expansion Armoury");

            // 1. the pieces the stash can hold
            if (settings.armouryWeapons == null) settings.armouryWeapons = new List<WeaponDefinition>();
            if (settings.armouryWeapons.Count == 0)
            {
                foreach (var guid in AssetDatabase.FindAssets("t:WeaponDefinition", new[] { ArmouryFolder, SignatureFolder }))
                {
                    var w = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                    if (w == null || !w.IsStashItem || w.offhandVisualPrefab != null) continue;   // single stash pieces only
                    settings.armouryWeapons.Add(w);
                }
                log.AppendLine("1. Armoury Weapons: added " + settings.armouryWeapons.Count + " pieces.");
            }
            else log.AppendLine("1. Kept your " + settings.armouryWeapons.Count + " Armoury Weapons.");

            // 2. the one-off starter set
            if (settings.starterStash == null) settings.starterStash = new List<ExpansionSettings.StarterItem>();
            if (settings.starterStash.Count == 0)
            {
                foreach (var path in StarterPaths)
                {
                    var w = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(path);
                    if (w == null) { log.AppendLine("2. Not found, skipped: " + path); continue; }
                    if (!w.IsGenericItem) { log.AppendLine("2. Not a generic item, skipped: " + path); continue; }
                    settings.starterStash.Add(new ExpansionSettings.StarterItem { weapon = w, quality = WeaponQuality.Low });
                    log.AppendLine("2. Starter: " + w.displayName + " (Low).");
                    if (!settings.armouryWeapons.Contains(w)) settings.armouryWeapons.Add(w);
                }
            }
            else log.AppendLine("2. Kept your " + settings.starterStash.Count + " starter pieces.");

            // 3. never a character's own weapon (or boss/large gear) in either list, whoever put it there
            int a = settings.armouryWeapons.RemoveAll(x => x != null && !x.IsStashItem);
            int b = settings.starterStash.RemoveAll(st => st != null && st.weapon != null && !st.weapon.IsGenericItem);
            if (a + b > 0) log.AppendLine("3. Removed " + a + " from Armoury Weapons and " + b + " from Starter Stash (character-only or boss gear; starters must be generic).");

            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            Debug.Log(log.ToString(), settings);
        }

        // ------------------------------------------------------------------ Loot1: the combined signature loadouts as single pieces
        /// <summary>
        /// Tools > Kaiju > Expansion > Split Signature Loadouts. The Cleric's "Mace and Shield" and the Monstrosity's "Pitchfork and Barn Door"
        /// are one combined loadout each (still their signature loadouts, untouched). The Armoury works with single pieces, so this makes a
        /// main-hand piece and an off-hand piece from each, with the same models, owner and Large flag (attacks from the 1H sword, shield
        /// numbers from the round shield), and adds each NEW piece to Armoury Weapons. Safe to run again: a piece that exists is kept as it is.
        /// </summary>
        [MenuItem("Tools/Kaiju/Expansion/Split Signature Loadouts")]
        public static void SplitSignatures()
        {
            var settings = AssetDatabase.LoadAssetAtPath<ExpansionSettings>(SettingsPath);
            var oneHand = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(ArmouryFolder + "/1H_Sword.asset");
            var shield = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(ArmouryFolder + "/Round_Shield.asset");
            var log = new StringBuilder("[Armoury] Split Signature Loadouts finished.\n");
            if (settings != null)
            {
                Undo.RecordObject(settings, "Split Signature Loadouts");
                if (settings.armouryWeapons == null) settings.armouryWeapons = new List<WeaponDefinition>();
            }
            else log.AppendLine("No " + SettingsPath + ": the pieces are made but not added to Armoury Weapons.");

            SplitOne("Cleric", "Cleric's Mace", "Cleric's Shield", "Mace", "Shield", oneHand, shield, settings, log);
            SplitOne("Monstrosity", "Monstrosity's Pitchfork", "Monstrosity's Barn Door", "Pitchfork", "BarnDoor", oneHand, shield, settings, log);

            if (settings != null) EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            Debug.Log(log.ToString(), settings);
        }

        static void SplitOne(string archetypeId, string mainName, string offName, string mainSuffix, string offSuffix,
                             WeaponDefinition oneHandTpl, WeaponDefinition shieldTpl, ExpansionSettings settings, StringBuilder log)
        {
            var combo = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(SignatureFolder + "/Sig_" + archetypeId + ".asset");
            if (combo == null || combo.visualPrefab == null || combo.offhandVisualPrefab == null)
            {
                log.AppendLine("Sig_" + archetypeId + ": not found or not a two-piece loadout, skipped.");
                return;
            }
            MakePiece(SignatureFolder + "/Sig_" + archetypeId + "_" + mainSuffix + ".asset", combo, false, mainName, oneHandTpl, settings, log);
            MakePiece(SignatureFolder + "/Sig_" + archetypeId + "_" + offSuffix + ".asset", combo, true, offName, shieldTpl, settings, log);
        }

        static void MakePiece(string path, WeaponDefinition combo, bool offhand, string displayName, WeaponDefinition tpl,
                              ExpansionSettings settings, StringBuilder log)
        {
            if (AssetDatabase.LoadAssetAtPath<WeaponDefinition>(path) != null) { log.AppendLine("Kept " + path + "."); return; }
            var def = tpl != null ? Object.Instantiate(tpl) : ScriptableObject.CreateInstance<WeaponDefinition>();
            def.displayName = displayName;
            def.description = "";
            def.expansionOnly = true;
            def.characterExclusive = false;
            def.bossOnly = false;
            def.largeOnly = combo.largeOnly;
            def.ownerArchetype = combo.ownerArchetype;
            def.offhandVisualPrefab = null;
            def.offhandCategory = WeaponCategory.None;
            def.offhandDamagePart = 0f;
            if (!offhand)
            {
                def.visualPrefab = combo.visualPrefab;
                def.weaponClass = WeaponClass.OneHand;
                def.category = combo.category;
                def.baseDamage = combo.baseDamage;
                def.reach = combo.reach;
                def.mainEuler = combo.mainEuler;
                def.mainOffset = combo.mainOffset;
                def.armouryType = "";
                def.hideStats = false;
            }
            else
            {
                def.visualPrefab = combo.offhandVisualPrefab;
                def.weaponClass = tpl != null ? tpl.weaponClass : WeaponClass.ShieldOnly;
                def.category = WeaponCategory.Shield;
                def.offhandEuler = combo.offhandEuler;     // the grip the combined loadout used for this model
                def.offhandOffset = combo.offhandOffset;
            }
            AssetDatabase.CreateAsset(def, path);
            log.AppendLine("Made " + path + " (" + displayName + ", owner " + def.ownerArchetype + (def.largeOnly ? ", large heroes only" : "") +
                           "; attacks from '" + (tpl != null ? tpl.name : "defaults") + "'; check the grip in Unity).");
            if (settings != null && !settings.armouryWeapons.Contains(def))
            {
                settings.armouryWeapons.Add(def);
                log.AppendLine("  Added to Armoury Weapons.");
            }
        }
    }
}

// File: Assets/Scripts/Editor/RangedCombatSetup.cs
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Fighters;
using UnityEditor;
using UnityEngine;
using Weaponary;

namespace KaijuTools
{
    /// <summary>
    /// Tools > Kaiju > Expansion > Set Up Ranged Combat (Ranged1). Safe to run again and again; it never overwrites what you have changed:
    ///  1. ExpansionSettings: an empty Ranged Profiles list gets the defaults (Ranged = Physical projectile; Wand and Staff = Magical).
    ///  2. Each profile without a Shoot Clip gets one from Rig_Medium_CombatRanged (Ranged_2H_Shoot for guns and bows, Ranged_Magic_Shoot
    ///     for wands and staves).
    ///  3. Makes Assets/Data/Weapons/Expansion/Ranged_SpaceRangerRifle.asset (the Space Ranger's rifle, Expansion Arena only) if missing.
    ///  4. Test heroes: the Space Ranger gets the rifle and the Cleric the Apprentice's Wand (Data/Armoury/1H_Wand) as Starting Weapon,
    ///     only where Starting Weapon is still empty.
    /// </summary>
    public static class RangedCombatSetup
    {
        const string SettingsPath = "Assets/Resources/ExpansionSettings.asset";
        const string WeaponFolder = "Assets/Data/Weapons/Expansion";
        const string RiflePath = WeaponFolder + "/Ranged_SpaceRangerRifle.asset";
        const string RifleModel = "Assets/Art/Characters/New-Additions/Space Ranger/SpaceRanger_Rifle.fbx";
        const string WandPath = "Assets/Data/Armoury/1H_Wand.asset";
        const string RangedRigName = "Rig_Medium_CombatRanged";

        [MenuItem("Tools/Kaiju/Expansion/Set Up Ranged Combat")]
        public static void Run()
        {
            var log = new StringBuilder("[Ranged] Set Up Ranged Combat finished.\n");
            var settings = AssetDatabase.LoadAssetAtPath<ExpansionSettings>(SettingsPath);
            if (settings == null)
            {
                Debug.LogWarning("[Ranged] No " + SettingsPath + ". Run Tools > Kaiju > Expansion > Set Up Expansion Arena first, then this again.");
                return;
            }

            // 1. profiles
            if (settings.rangedProfiles == null || settings.rangedProfiles.Count == 0)
            {
                settings.rangedProfiles = ExpansionSettings.DefaultRangedProfiles();
                log.AppendLine("1. Ranged Profiles: added the defaults (Ranged, Wand, Staff).");
            }
            else log.AppendLine("1. Kept your " + settings.rangedProfiles.Count + " ranged profiles.");

            // 2. shoot clips
            var clips = RangedClips();
            if (clips.Count == 0) log.AppendLine("2. Could not find " + RangedRigName + ".fbx: profiles without a Shoot Clip use the weapon's own attack clip.");
            foreach (var p in settings.rangedProfiles)
            {
                if (p == null || p.shootClip != null) continue;
                string want = p.damageKind == DamageKind.Magical ? "Ranged_Magic_Shoot" : "Ranged_2H_Shoot";
                AnimationClip c;
                if (clips.TryGetValue(want, out c)) { p.shootClip = c; log.AppendLine("2. " + p.category + ": Shoot Clip = " + want + "."); }
            }

            // 3. the Space Ranger's rifle
            var rifle = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(RiflePath);
            if (rifle == null)
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(RifleModel);
                if (model == null) log.AppendLine("3. Rifle model missing (" + RifleModel + "): no rifle made.");
                else
                {
                    if (!AssetDatabase.IsValidFolder("Assets/Data/Weapons")) AssetDatabase.CreateFolder("Assets/Data", "Weapons");
                    if (!AssetDatabase.IsValidFolder(WeaponFolder)) AssetDatabase.CreateFolder("Assets/Data/Weapons", "Expansion");
                    var tpl = AllWeapons().FirstOrDefault(d => d.weaponClass == WeaponClass.TwoHand && !d.expansionOnly && !d.largeOnly && !d.bossOnly && d.moveset != null);
                    rifle = tpl != null ? Object.Instantiate(tpl) : ScriptableObject.CreateInstance<WeaponDefinition>();
                    rifle.displayName = "Ranger's Rifle";
                    rifle.description = "";
                    rifle.weaponClass = WeaponClass.TwoHand;
                    rifle.category = WeaponCategory.Ranged;
                    rifle.offhandCategory = WeaponCategory.None;
                    rifle.visualPrefab = model;
                    rifle.offhandVisualPrefab = null;
                    rifle.offhandDamagePart = 0f;
                    rifle.expansionOnly = true;
                    rifle.characterExclusive = true;                // the Space Ranger's own weapon: never a stash item, a drop or a shop piece
                    rifle.ownerArchetype = "SpaceRanger";
                    rifle.largeOnly = false;
                    rifle.bossOnly = false;
                    rifle.armouryType = "Ranged, two-handed";
                    rifle.mainEuler = new Vector3(0f, -90f, 90f);   // Carl's grip for the SpaceRanger_Rifle model
                    rifle.mainOffset = Vector3.zero;
                    rifle.shootGripTurn = new Vector3(0f, 0f, 180f);   // the shoot clip turns the hand: half a turn round the barrel (+z in the model)
                    AssetDatabase.CreateAsset(rifle, RiflePath);
                    log.AppendLine("3. Made " + RiflePath + " (numbers from '" + (tpl != null ? tpl.name : "defaults") + "'; check the grip in Unity).");
                }
            }
            else log.AppendLine("3. Kept " + RiflePath + ".");

            // 4. test heroes' starting weapons
            var wand = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(WandPath);
            if (settings.testHeroes != null)
            {
                foreach (var h in settings.testHeroes)
                {
                    if (h == null || h.startingWeapon != null) continue;
                    if (h.modelId == "SpaceRanger" && rifle != null) { h.startingWeapon = rifle; log.AppendLine("4. Test hero SpaceRanger starts with " + rifle.displayName + "."); }
                    else if (h.modelId == "Cleric" && wand != null) { h.startingWeapon = wand; log.AppendLine("4. Test hero Cleric starts with " + wand.displayName + "."); }
                }
            }

            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            log.AppendLine("Ranged and magic attacks work in the Expansion Arena only; the Standard Arena is unchanged.");
            Debug.Log(log.ToString());
            Selection.activeObject = settings;
        }

        static IEnumerable<WeaponDefinition> AllWeapons()
        {
            return AssetDatabase.FindAssets("t:WeaponDefinition")
                                .Select(g => AssetDatabase.LoadAssetAtPath<WeaponDefinition>(AssetDatabase.GUIDToAssetPath(g)))
                                .Where(d => d != null);
        }

        // Every clip in Rig_Medium_CombatRanged.fbx, by name.
        static Dictionary<string, AnimationClip> RangedClips()
        {
            var res = new Dictionary<string, AnimationClip>();
            foreach (var g in AssetDatabase.FindAssets(RangedRigName))
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                if (!path.EndsWith(RangedRigName + ".fbx", System.StringComparison.OrdinalIgnoreCase)) continue;
                foreach (var c in AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>())
                    if (c != null && !c.name.StartsWith("__preview__") && !res.ContainsKey(c.name)) res[c.name] = c;
                break;
            }
            return res;
        }
    }
}

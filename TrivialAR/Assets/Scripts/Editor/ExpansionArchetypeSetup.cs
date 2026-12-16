#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Combat;
using Fighters;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Weaponary;
using Object = UnityEngine.Object;

// Put in Assets/Scripts/Editor/
// Menus:  Tools > Kaiju > Expansion > Set Up Expansion Archetypes          (safe to run again: never overwrites a prefab, material or
//                                                                          archetype asset that already exists, never deletes anything)
//         Tools > Kaiju > Expansion > Rebuild Expansion Fighter Prefabs (Overwrites)   (DESTRUCTIVE: rebuilds the nine fighter prefabs)
//         Tools > Kaiju > Expansion > Testing: Unlock All Expansion Archetypes
//         Tools > Kaiju > Expansion > Testing: Reset Archetype Unlocks
//
// What Set Up does, in order (every step is logged in the Console under [Expansion]):
//  1. Imports the models as Humanoid where they are still Generic (Farmers, Space Ranger, Engineer), maps the Lorekeeper's Chest bone,
//     and checks every avatar (valid + humanoid). A model that is still referenced as Generic by another asset is NOT switched.
//  2. Lists what references the two identical Engineer FBX files (nothing is deleted).
//  3. Makes the materials (player + enemy variant, the enemy one uses the alternative texture where one was supplied).
//  4. Makes the fighter prefabs (Prefabs/Buyable Characters/Normal or /Large; the enemy copies in their Enemy sub-folder) from the existing fighter
//     prefabs (Ninja; Black Knight for the large ones): same components and settings, the model's own avatar, hand sockets added where
//     the model has none (4GTN), the Engineer's baked wrench and shotgun hidden, gender set. A fighter prefab without an animation
//     controller (left by an early version of this tool) is rebuilt in place as well; fighters that work are never touched.
//  5. Adds the models to the FighterCatalog and fills the ExpansionCharacters list (archetype ids, variant forms, one offer per archetype
//     at 10,000 Gold, NOT for sale). It never ticks 'available': each archetype is switched on by hand when its phase is done.
//  6. Makes the eight archetype assets (lore, creature tags, modifiers, models) and the expansion-only signature weapons. An archetype
//     is added to the ArchetypeLibrary (Codex) only once one of its models is available, so the Codex does not change before that.
//  7. Fills creature tags on the existing archetypes (only where nothing is ticked yet) and weapon categories on existing weapons and
//     loadout parts (only where still None, and never where it would change what counts as blunt).
//  8. Marks the armour-like skills (Thick Skin, Deathless Endurance, Heavy Armour, Reinforced Plating) as armour, for armour penetration.
namespace KaijuTools
{
    public static class ExpansionArchetypeSetup
    {
        const string NewArt = "Assets/Art/Characters/New-Additions";
        const string HumansEngineer = "Assets/Art/Characters/Humans/Engineer.fbx";
        const string CatalogPath = "Assets/Data/FighterCatalog.asset";
        const string ExpansionPath = "Assets/Data/ExpansionCharacters.asset";
        const string LibraryPath = "Assets/Data/ArchetypeLibrary.asset";
        const string ArchetypeFolder = "Assets/Data/Archetypes";
        const string PoolPath = "Assets/Data/Weapons/LoadoutPool.asset";
        const string SignatureFolder = "Assets/Data/Weapons/Expansion";
        const string PlayerTemplate = "Assets/Prefabs/Player/Ninja.prefab";
        const string EnemyTemplate = "Assets/Prefabs/Enemy/Ninja.prefab";
        const string LargeTemplate = "Assets/Prefabs/Enemy/Large/BlackKnight.prefab";

        // ------------------------------------------------------------------ the data
        sealed class ModelSpec
        {
            public string id, archetypeId, fbx, folder, playerTex, enemyTex;
            public bool large;
            public FighterGender gender;
            public string[] hide = new string[0];
            public string[] wear = new string[0];   // separate model files worn on the head bone (the Space Ranger's helmet)
        }

        static readonly ModelSpec[] Models =
        {
            new ModelSpec { id = "4GTN", archetypeId = "4GTN", fbx = NewArt + "/4GTN/4GTN_Pristine.fbx", folder = NewArt + "/4GTN", playerTex = "4GTN_texture", enemyTex = "4GTN_texture", large = true, gender = FighterGender.Robot },
            new ModelSpec { id = "OrcBrute", archetypeId = "OrcBrute", fbx = NewArt + "/Brute/OrcBrute.fbx", folder = NewArt + "/Brute", playerTex = "orcbrute_texture_A", enemyTex = "orcbrute_texture_B", large = true, gender = FighterGender.Either },
            new ModelSpec { id = "Monstrosity", archetypeId = "Monstrosity", fbx = NewArt + "/Monstrosity/Monstrosity.fbx", folder = NewArt + "/Monstrosity", playerTex = "monstrosity_texture_A", enemyTex = "monstrosity_texture_B", large = true, gender = FighterGender.Either },
            new ModelSpec { id = "Cleric", archetypeId = "Cleric", fbx = NewArt + "/Cleric/Cleric.fbx", folder = NewArt + "/Cleric", playerTex = "cleric_texture", enemyTex = "cleric_texture_B", gender = FighterGender.Either },
            new ModelSpec { id = "Lorekeeper", archetypeId = "Lorekeeper", fbx = NewArt + "/LoreKeeper/Lorekeeper.fbx", folder = NewArt + "/LoreKeeper", playerTex = "lorekeeper_texture", enemyTex = "lorekeeper_texture", gender = FighterGender.Either },
            new ModelSpec { id = "Engineer", archetypeId = "Engineer", fbx = NewArt + "/Engineer/Engineer.fbx", folder = NewArt + "/Engineer", playerTex = "engineer_texture", enemyTex = "engineer_texture_alt_A", gender = FighterGender.Either, hide = new[] { "Engineer_Wrench", "Engineer_Shotgun" } },
            new ModelSpec { id = "Male_Farmer", archetypeId = "Farmer", fbx = NewArt + "/Farmers/Male_Farmer.fbx", folder = NewArt + "/Farmers", playerTex = "farmer_texture_A", enemyTex = "farmer_texture_B", gender = FighterGender.Male },
            new ModelSpec { id = "Female_Farmer", archetypeId = "Farmer", fbx = NewArt + "/Farmers/Female_Farmer.fbx", folder = NewArt + "/Farmers", playerTex = "farmer_texture_A", enemyTex = "farmer_texture_B", gender = FighterGender.Female },
            new ModelSpec { id = "SpaceRanger", archetypeId = "SpaceRanger", fbx = NewArt + "/Space Ranger/SpaceRanger.fbx", folder = NewArt + "/Space Ranger", playerTex = "spaceranger_texture", enemyTex = "spaceranger_texture", gender = FighterGender.Either, wear = new[] { NewArt + "/Space Ranger/SpaceRanger_Helmet.fbx" } },
        };

        // Forms of a model: never fighters of their own (imported as Humanoid where needed so they can be swapped in later).
        static readonly string[][] Variants =
        {
            new[] { "4GTN_Forgotten", "4GTN", NewArt + "/4GTN/4GTN_Forgotten.fbx" },
            new[] { "SpaceRanger_FlightMode", "SpaceRanger", NewArt + "/Space Ranger/SpaceRanger_FlightMode.fbx" },
        };

        sealed class ArchSpec
        {
            public string id, name, lore;
            public string[] models, variants;
            public CreatureTag tags;
            public ArchetypeModifier[] mods;
        }

        static ArchetypeModifier M(ArchetypeModifierKind k, int p) { return new ArchetypeModifier(k, p); }

        // Lore: first drafts in the Codex's voice. Modifiers: first drafts from the class characteristics (change them in the assets).
        static readonly ArchSpec[] Archetypes =
        {
            new ArchSpec { id = "4GTN", name = "4GTN", models = new[] { "4GTN" }, variants = new[] { "4GTN_Forgotten" }, tags = CreatureTag.Construct,
                lore = "Designated 4GTN by the spirit engineers who built it, this automaton was made for a single purpose: the perfect duel. Its blade moves with a precision no living swordsman can match, and its core remembers every opponent it has ever studied. Somewhere beneath its polished plating lies an older, forgotten design, which surfaces only when it is pushed to the brink.",
                mods = new[] { M(ArchetypeModifierKind.Damage, 1), M(ArchetypeModifierKind.Movement, 1), M(ArchetypeModifierKind.Health, -1) } },
            new ArchSpec { id = "OrcBrute", name = "Orc Brute", models = new[] { "OrcBrute" }, variants = new string[0], tags = CreatureTag.Living,
                lore = "Larger and heavier than the raiders of their clans, Orc Brutes are raised for the front of the charge. Where a raider relies upon endurance, a Brute relies upon sheer mass and a hide so thick that ordinary blades struggle to find the flesh beneath. Clan banners follow them into battle, for wherever a Brute advances, the rest of the warband is certain to follow.",
                mods = new[] { M(ArchetypeModifierKind.Damage, 1), M(ArchetypeModifierKind.Health, 1), M(ArchetypeModifierKind.Movement, -1) } },
            new ArchSpec { id = "Cleric", name = "Cleric", models = new[] { "Cleric" }, variants = new string[0], tags = CreatureTag.Living,
                lore = "Where a Paladin is a warrior empowered by faith, a Cleric is a servant of faith who has learned to fight. Clerics cultivate their Aura as a gift to be shared, mending the wounds of their companions and shielding them from harm. Their devotion burns brightest against the undead and the demonic, whose very existence they regard as an offence against the natural order.",
                mods = new[] { M(ArchetypeModifierKind.Health, 1), M(ArchetypeModifierKind.Poise, 1), M(ArchetypeModifierKind.Damage, -1) } },
            new ArchSpec { id = "Engineer", name = "Engineer", models = new[] { "Engineer" }, variants = new string[0], tags = CreatureTag.Living,
                lore = "Graduates of the Imperial workshops rather than its martial academies, Engineers solve their problems with spanners, springs and a generous quantity of black powder. What they lack in refined technique they make up for in ingenuity, deploying contraptions that fight on their behalf. Imperial scholars dispute whether this constitutes cultivation at all; the Engineers rarely stop working long enough to care.",
                mods = new[] { M(ArchetypeModifierKind.AttackSpeed, 1), M(ArchetypeModifierKind.Poise, 1), M(ArchetypeModifierKind.Movement, -1) } },
            new ArchSpec { id = "Farmer", name = "Farmer", models = new[] { "Male_Farmer", "Female_Farmer" }, variants = new string[0], tags = CreatureTag.Living,
                lore = "Not every warrior is forged in an academy. Farmers have spent their lives coaxing crops from unforgiving soil, driving off wolves and enduring long harvests, and the work has made them remarkably difficult to put down. They fight with whatever lies to hand, most often a pitchfork, and show a stubborn disregard for the size of whatever happens to be standing on their land.",
                mods = new[] { M(ArchetypeModifierKind.Health, 2), M(ArchetypeModifierKind.Damage, -1) } },
            new ArchSpec { id = "Lorekeeper", name = "Lorekeeper", models = new[] { "Lorekeeper" }, variants = new string[0], tags = CreatureTag.Living,
                lore = "Lorekeepers are scholars who hold that every creature has a weakness and that knowledge is the surest path to victory. They preserve the records of countless battles, and each new discovery sharpens their understanding of the foes they face. Their cultivation favours preparation over raw strength: by the time a Lorekeeper strikes, the outcome has often already been written.",
                mods = new[] { M(ArchetypeModifierKind.Dodge, 1), M(ArchetypeModifierKind.Poise, 1), M(ArchetypeModifierKind.Health, -1) } },
            new ArchSpec { id = "Monstrosity", name = "Monstrosity", models = new[] { "Monstrosity" }, variants = new string[0], tags = CreatureTag.Living | CreatureTag.Aberration,
                lore = "Stitched together from mismatched flesh by a practitioner whose name has mercifully been lost, the Monstrosity is an abomination of enormous size and appetite. Its body mends with unnatural speed, and its temper is matched only by its strength. Though undeniably alive, it bears little resemblance to any creature recorded in the Imperial bestiaries.",
                mods = new[] { M(ArchetypeModifierKind.Health, 2), M(ArchetypeModifierKind.Damage, 1), M(ArchetypeModifierKind.Dodge, -1), M(ArchetypeModifierKind.Movement, -1) } },
            new ArchSpec { id = "SpaceRanger", name = "Space Ranger", models = new[] { "SpaceRanger" }, variants = new[] { "SpaceRanger_FlightMode" }, tags = CreatureTag.Living,
                lore = "Clad in equipment of a design no Imperial workshop can explain, Space Rangers claim to come from somewhere far beyond the known world. Their armour projects shields of pure energy, and their jetpacks carry them out of harm's way in an instant. Whatever their true origin, they adapt quickly to the arenas of the Empire, favouring ranged weapons while remaining capable at close quarters.",
                mods = new[] { M(ArchetypeModifierKind.Movement, 1), M(ArchetypeModifierKind.Dodge, 1), M(ArchetypeModifierKind.Health, -1) } },
        };

        // Existing archetypes (by their first model id), from Carl's list and the Codex lore.
        static readonly Dictionary<string, CreatureTag> ExistingTags = new Dictionary<string, CreatureTag>
        {
            { "Paladin_with_Helmet", CreatureTag.Living }, { "Barbarian", CreatureTag.Living }, { "Ninja", CreatureTag.Living },
            { "OrcRaider", CreatureTag.Living }, { "RogueHooded", CreatureTag.Living }, { "Robot_One", CreatureTag.Construct },
            { "Skeleton_Warrior", CreatureTag.Undead }, { "Tiefling", CreatureTag.Living | CreatureTag.Demonic }, { "Vampire", CreatureTag.Undead },
            { "Fallen_Paladin", CreatureTag.Living }, { "Caveman", CreatureTag.Living }, { "Necromancer", CreatureTag.Undead },
            { "Skeleton_Minion", CreatureTag.Undead }, { "Skeleton_Rogue", CreatureTag.Undead }, { "Werewolf_Wolf", CreatureTag.Living | CreatureTag.Beast },
            { "BlackKnight", CreatureTag.Living }, { "Clanker", CreatureTag.Construct }, { "FrostGolem", CreatureTag.Construct | CreatureTag.Elemental },
            { "Skeleton_Golem", CreatureTag.Undead | CreatureTag.Construct },
        };

        sealed class SigSpec
        {
            public string archetypeId, name, main, off;
            public WeaponCategory cat, offCat;
            public WeaponClass cls;
            public bool large;
        }

        // Signature loadouts (Expansion Arena only). Ranged weapons (Engineer shotgun, Space Ranger rifle) come in Phase 3.
        static readonly SigSpec[] Signatures =
        {
            new SigSpec { archetypeId = "Farmer", name = "Pitchfork", main = NewArt + "/Farmers/pitchfork.fbx", cat = WeaponCategory.Polearm, cls = WeaponClass.TwoHand },
            new SigSpec { archetypeId = "OrcBrute", name = "Brute's Axe", main = NewArt + "/Brute/Orc_Axe_Large.fbx", cat = WeaponCategory.Axe, cls = WeaponClass.TwoHand, large = true },
            new SigSpec { archetypeId = "4GTN", name = "4GTN Katana", main = NewArt + "/4GTN/4GTN_Katana.fbx", cat = WeaponCategory.Blade, cls = WeaponClass.TwoHand, large = true },
            new SigSpec { archetypeId = "Monstrosity", name = "Pitchfork and Barn Door", main = NewArt + "/Monstrosity/Monstrosity_Pitchfork_Large.fbx", off = NewArt + "/Monstrosity/Monstrosity_BarndoorShield_Large.fbx", cat = WeaponCategory.Polearm, offCat = WeaponCategory.Shield, cls = WeaponClass.OneHandAndShield, large = true },
            new SigSpec { archetypeId = "Cleric", name = "Cleric's Mace and Shield", main = NewArt + "/Cleric/Cleric_Mace.fbx", off = NewArt + "/Cleric/Cleric_Shield.fbx", cat = WeaponCategory.Blunt, offCat = WeaponCategory.Shield, cls = WeaponClass.OneHandAndShield },
            new SigSpec { archetypeId = "Lorekeeper", name = "Lorekeeper's Staff", main = NewArt + "/LoreKeeper/Lorekeeper_Staff.fbx", cat = WeaponCategory.Staff, cls = WeaponClass.TwoHand },
            new SigSpec { archetypeId = "Engineer", name = "Engineer's Wrench", main = NewArt + "/Engineer/engineer_Wrench.fbx", cat = WeaponCategory.Blunt, cls = WeaponClass.OneHand },
            new SigSpec { archetypeId = "SpaceRanger", name = "Ranger's Blade", main = NewArt + "/Space Ranger/SpaceRanger_Blade.fbx", cat = WeaponCategory.Blade, cls = WeaponClass.OneHand },
        };

        static readonly string[] NoClips = { NewArt + "/Space Ranger/SpaceRanger.fbx", NewArt + "/Space Ranger/SpaceRanger_FlightMode.fbx" };

        static readonly string[] ArmourSkills = { "Thick Skin", "Deathless Endurance", "Heavy Armour", "Reinforced Plating" };

        // ------------------------------------------------------------------ menus
        enum PrefabMode { FillPlain, OverwriteAll }

        // Set Up turns a Buyable Characters prefab that is only a model (no fighter parts) into a fighter, in place (same file, so every
        // reference stays). Prefabs that are already fighters are never touched.
        [MenuItem("Tools/Kaiju/Expansion/Set Up Expansion Archetypes")]
        public static void Run() { RunAll(PrefabMode.FillPlain); }

        [MenuItem("Tools/Kaiju/Expansion/Rebuild Expansion Fighter Prefabs (Overwrites)")]
        public static void Rebuild()
        {
            if (!EditorUtility.DisplayDialog("Rebuild expansion fighter prefabs",
                    "This OVERWRITES the expansion fighter prefabs in Prefabs/Buyable Characters, in place (same files, same folders): any change made to them by hand is lost. Continue?",
                    "Rebuild", "Cancel")) return;
            RunAll(PrefabMode.OverwriteAll);
        }

        [MenuItem("Tools/Kaiju/Expansion/Testing: Unlock All Expansion Archetypes")]
        public static void UnlockAll()
        {
            foreach (var a in Archetypes) Economy.ArchetypeUnlocks.UnlockFree(a.id);
            Debug.Log("[Expansion] Unlocked for testing: " + string.Join(", ", Archetypes.Select(a => a.id)) + ". (Recruitable only once their model is also 'available' in ExpansionCharacters.)");
        }

        [MenuItem("Tools/Kaiju/Expansion/Testing: Reset Archetype Unlocks")]
        public static void ResetUnlocks()
        {
            Economy.ArchetypeUnlocks.ResetAll();
            Debug.Log("[Expansion] All archetype unlocks forgotten.");
        }

        static void RunAll(PrefabMode prefabMode)
        {
            var log = new StringBuilder();
            var warn = new List<string>();
            try
            {
                AssetDatabase.StartAssetEditing();
                ImportModels(log, warn);
            }
            finally { AssetDatabase.StopAssetEditing(); }
            AssetDatabase.Refresh();

            ValidateAvatars(log, warn);
            ReportEngineerDuplicates(log);

            var built = new Dictionary<string, GameObject[]>();
            var skins = new Dictionary<string, GameObject>();   // forms a hero can switch to on the Hero page (FighterSkins): catalogued, never rolled
            foreach (var m in Models)
            {
                if (!CanUse(m, warn)) continue;
                var mats = MakeMaterials(m, log, warn);
                // Purchasable characters are player-only (Carl): no enemy copy is made, and the catalog's enemy slot is cleared.
                var p = BuildPrefab(m, FighterSide.Player, mats[0], prefabMode, log, warn);
                built[m.id] = new[] { p, null };
            }
            // The forms (4GTN Forgotten, Space Ranger in flight) get the same fighter parts as their model, in place, but stay out of the catalog.
            foreach (var v in Variants)
            {
                var parent = Models.FirstOrDefault(x => x.id == v[1]);
                if (parent == null) continue;
                var vm = new ModelSpec { id = v[0], archetypeId = parent.archetypeId, fbx = v[2], folder = parent.folder, playerTex = parent.playerTex,
                                         enemyTex = parent.enemyTex, large = parent.large, gender = parent.gender, hide = parent.hide, wear = parent.wear };
                if (!CanUse(vm, warn)) continue;
                var mats = MakeMaterials(vm, log, warn);
                var vp = BuildPrefab(vm, FighterSide.Player, mats[0], prefabMode, log, warn);
                if (vp != null && FighterSkins.IsSkin(vm.id)) skins[vm.id] = vp;
            }

            var catalog = AssetDatabase.LoadAssetAtPath<FighterCatalog>(CatalogPath);
            if (catalog == null) warn.Add("No FighterCatalog at " + CatalogPath + " (run Tools > Kaiju > Fighters > Setup Fighter Generation first).");
            else
            {
                FillCatalog(catalog, built, log);
                foreach (var kv in skins)
                {
                    var e = catalog.Find(kv.Key);
                    if (e == null) { e = new FighterCatalog.Model { id = kv.Key }; catalog.models.Add(e); }
                    e.playerPrefab = kv.Value;
                    e.enemyPrefab = null;
                    var parent = Variants.FirstOrDefault(v => v[0] == kv.Key);
                    var pm = parent != null ? Models.FirstOrDefault(x => x.id == parent[1]) : null;
                    e.large = pm != null && pm.large;
                    log.AppendLine("5. FighterCatalog: " + kv.Key + " listed as a look heroes can switch to (variant only: never rolled).");
                }
                EditorUtility.SetDirty(catalog);
            }

            var expansion = FillExpansion(catalog, log, warn);
            var sigs = MakeSignatures(log, warn);
            FillArchetypes(catalog, expansion, sigs, log, warn);
            FillWeaponCategories(log, warn);
            KeepUniqueWeaponsOutOfStandard(log);
            MarkArmourSkills(log);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Expansion] Set up finished.\n" + log + (warn.Count > 0 ? "\nWARNINGS:\n  " + string.Join("\n  ", warn) : ""));
            foreach (var w in warn) Debug.LogWarning("[Expansion] " + w);
        }

        // ------------------------------------------------------------------ 1. imports and avatars
        static string FbxOf(ModelSpec m)
        {
            // Carl: use the existing Humans/Engineer.fbx when the new one is the same file.
            if (m.id == "Engineer" && File.Exists(HumansEngineer) && File.Exists(m.fbx) && SameBytes(HumansEngineer, m.fbx)) return HumansEngineer;
            return m.fbx;
        }

        static bool SameBytes(string a, string b)
        {
            var fa = new FileInfo(a); var fb = new FileInfo(b);
            if (fa.Length != fb.Length) return false;
            using (var sa = fa.OpenRead()) using (var sb = fb.OpenRead())
            {
                var ba = new byte[65536]; var bb = new byte[65536];
                int na;
                while ((na = sa.Read(ba, 0, ba.Length)) > 0)
                {
                    int nb = sb.Read(bb, 0, na);
                    if (nb != na) return false;
                    for (int i = 0; i < na; i++) if (ba[i] != bb[i]) return false;
                }
            }
            return true;
        }

        static IEnumerable<string> AllModelFbx()
        {
            foreach (var m in Models) yield return FbxOf(m);
            foreach (var v in Variants) yield return v[2];
        }

        static void ImportModels(StringBuilder log, List<string> warn)
        {
            log.AppendLine("1. Model imports");
            HashSet<string> referenced = null;
            foreach (var path in AllModelFbx().Distinct())
            {
                var mi = AssetImporter.GetAtPath(path) as ModelImporter;
                if (mi == null) { warn.Add("Model not found: " + path); continue; }
                bool changed = false;
                if (mi.animationType != ModelImporterAnimationType.Human)
                {
                    if (referenced == null) referenced = ReferencedModels();
                    if (referenced.Contains(path))
                    {
                        warn.Add(path + " is Generic and other assets use it: NOT switched to Humanoid. Check what uses it (see the references below) before switching it by hand.");
                        continue;
                    }
                    mi.animationType = ModelImporterAnimationType.Human;
                    mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    changed = true;
                    log.AppendLine("  " + path + ": Generic -> Humanoid (automatic bone mapping).");
                }
                // The Lorekeeper's mapping misses the Chest although the rig has a 'chest' bone.
                var hd = mi.humanDescription;
                if (hd.human != null && hd.human.Length > 0 && !hd.human.Any(h => h.humanName == "Chest") && hd.skeleton != null)
                {
                    var chest = hd.skeleton.FirstOrDefault(s => string.Equals(s.name, "chest", StringComparison.OrdinalIgnoreCase));
                    if (!string.IsNullOrEmpty(chest.name))
                    {
                        var list = hd.human.ToList();
                        list.Add(new HumanBone { humanName = "Chest", boneName = chest.name, limit = new HumanLimit { useDefaultValues = true } });
                        hd.human = list.ToArray();
                        mi.humanDescription = hd;
                        changed = true;
                        log.AppendLine("  " + path + ": mapped Chest -> '" + chest.name + "'.");
                    }
                }
                // The Space Ranger files carry their own animation clips that break when converted to Humanoid (Console: 'IsFinite(curve...)',
                // 'Key count: 0 on curve'). Fighters never use a model's own clips (BaseMelee + the animation pack), so they are not imported.
                if (NoClips.Contains(path) && mi.animationType == ModelImporterAnimationType.Human && mi.importAnimation)
                {
                    mi.importAnimation = false;
                    changed = true;
                    log.AppendLine("  " + path + ": its own animation clips are no longer imported (they failed to convert; fighters do not use them).");
                }
                if (changed) mi.SaveAndReimport();
            }
        }

        static void ValidateAvatars(StringBuilder log, List<string> warn)
        {
            log.AppendLine("   Avatar check:");
            foreach (var path in AllModelFbx().Distinct())
            {
                var av = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
                string state = av == null ? "NO AVATAR" : !av.isValid ? "INVALID" : !av.isHuman ? "not humanoid" : "valid humanoid";
                log.AppendLine("     " + path + ": " + state);
                if (av == null || !av.isValid || !av.isHuman) warn.Add("Avatar of " + path + " is " + state + ": open it (Rig > Configure) and fix the mapping.");
            }
        }

        // Model files used by anything in the project (prefabs, scenes, controllers, assets ...).
        static HashSet<string> ReferencedModels()
        {
            var targets = new HashSet<string>(AllModelFbx().Concat(new[] { HumansEngineer, NewArt + "/Engineer/Engineer.fbx" }));
            var hits = new HashSet<string>();
            foreach (var kv in ReferrersOf(targets))
            {
                // The plain model prefabs in Buyable Characters and this tool's own fighter prefabs do not mind a Humanoid import.
                var others = kv.Value.Where(r => !r.StartsWith("Assets/Prefabs/Buyable Characters/") && !Models.Any(m => r == PrefabPathNoCreate(m, FighterSide.Player) || r == PrefabPathNoCreate(m, FighterSide.Enemy))).ToList();
                if (others.Count > 0) { hits.Add(kv.Key); Debug.Log("[Expansion] " + kv.Key + " is used by: " + string.Join(", ", others)); }
            }
            return hits;
        }

        static Dictionary<string, List<string>> ReferrersOf(HashSet<string> targets)
        {
            var result = new Dictionary<string, List<string>>();
            string[] kinds = { ".prefab", ".unity", ".asset", ".mat", ".controller", ".overrideController", ".anim", ".playable" };
            foreach (var p in AssetDatabase.GetAllAssetPaths())
            {
                if (!p.StartsWith("Assets/") || !kinds.Any(k => p.EndsWith(k, StringComparison.OrdinalIgnoreCase))) continue;
                foreach (var d in AssetDatabase.GetDependencies(p, false))
                {
                    if (!targets.Contains(d) || d == p) continue;
                    if (!result.TryGetValue(d, out var list)) result[d] = list = new List<string>();
                    list.Add(p);
                }
            }
            return result;
        }

        // ------------------------------------------------------------------ 2. the two Engineer files
        static void ReportEngineerDuplicates(StringBuilder log)
        {
            string dup = NewArt + "/Engineer/Engineer.fbx";
            log.AppendLine("2. Engineer model files");
            if (!File.Exists(HumansEngineer) || !File.Exists(dup)) { log.AppendLine("   Only one Engineer.fbx exists: nothing to compare."); return; }
            bool same = SameBytes(HumansEngineer, dup);
            log.AppendLine("   " + HumansEngineer + " and " + dup + (same ? " are identical: the fighter prefabs use the Humans one." : " DIFFER: the New-Additions one is used."));
            var refs = ReferrersOf(new HashSet<string> { HumansEngineer, dup });
            foreach (var f in new[] { HumansEngineer, dup })
            {
                List<string> list;
                refs.TryGetValue(f, out list);
                log.AppendLine("   Used by (" + f + "): " + (list == null || list.Count == 0 ? "nothing" : string.Join(", ", list)));
            }
            log.AppendLine("   Nothing was deleted. Delete the unused copy by hand only if its list above is empty (or only lists Buyable Characters prefabs you no longer need).");
        }

        static bool CanUse(ModelSpec m, List<string> warn)
        {
            var path = FbxOf(m);
            var av = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) { warn.Add(m.id + ": model " + path + " not found; no prefabs made."); return false; }
            if (av == null || !av.isValid || !av.isHuman) { warn.Add(m.id + ": no valid humanoid avatar; no prefabs made (fix the avatar and run again)."); return false; }
            return true;
        }

        // ------------------------------------------------------------------ 3. materials
        static Material[] MakeMaterials(ModelSpec m, StringBuilder log, List<string> warn)
        {
            var res = new Material[2];
            var template = TemplateMaterial();
            string folder = m.folder + "/Materials";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(m.folder, "Materials");
            for (int i = 0; i < 2; i++)
            {
                string texName = i == 0 ? m.playerTex : m.enemyTex;
                string path = folder + "/" + m.id + (i == 0 ? "_Player" : "_Enemy") + ".mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    var tex = FindTexture(m.folder, texName);
                    if (tex == null) { warn.Add(m.id + ": texture '" + texName + "' not found in " + m.folder + "; material not made (the model keeps its own)."); continue; }
                    mat = template != null ? new Material(template) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    mat.name = Path.GetFileNameWithoutExtension(path);
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                    if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
                    AssetDatabase.CreateAsset(mat, path);
                    log.AppendLine("3. Made " + path + " (" + texName + ")");
                }
                res[i] = mat;
            }
            if (res[0] != null && m.playerTex == m.enemyTex) log.AppendLine("   " + m.id + ": no alternative texture supplied: the enemy material uses the same texture.");
            return res;
        }

        static Material TemplateMaterial()
        {
            var t = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerTemplate);
            var r = t != null ? t.GetComponentInChildren<Renderer>(true) : null;
            return r != null ? r.sharedMaterial : null;
        }

        static Texture2D FindTexture(string folder, string name)
        {
            foreach (var g in AssetDatabase.FindAssets(name + " t:Texture2D", new[] { folder }))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (Path.GetFileNameWithoutExtension(p) == name) return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            }
            return null;
        }

        // ------------------------------------------------------------------ 4. fighter prefabs
        // Carl: the purchasable characters live in Prefabs/Buyable Characters/Normal and /Large, never in Prefabs/Player or Prefabs/Enemy.
        const string BuyableRoot = "Assets/Prefabs/Buyable Characters";

        static string PrefabPathNoCreate(ModelSpec m, FighterSide side)
        {
            return BuyableRoot + (m.large ? "/Large" : "/Normal") + (side == FighterSide.Enemy ? "/Enemy/" : "/") + m.id + ".prefab";
        }

        static string PrefabPath(ModelSpec m, FighterSide side)
        {
            if (!AssetDatabase.IsValidFolder(BuyableRoot)) AssetDatabase.CreateFolder("Assets/Prefabs", "Buyable Characters");
            string size = m.large ? "Large" : "Normal";
            string root = BuyableRoot + "/" + size;
            if (!AssetDatabase.IsValidFolder(root)) AssetDatabase.CreateFolder(BuyableRoot, size);
            if (side == FighterSide.Enemy)
            {
                if (!AssetDatabase.IsValidFolder(root + "/Enemy")) AssetDatabase.CreateFolder(root, "Enemy");
                root += "/Enemy";
            }
            return root + "/" + m.id + ".prefab";
        }

        static GameObject BuildPrefab(ModelSpec m, FighterSide side, Material mat, PrefabMode mode, StringBuilder log, List<string> warn)
        {
            string path = PrefabPath(m, side);
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            bool plain = existing != null && existing.GetComponent<MeleeAI>() == null;
            string broken = existing != null && !plain ? WhyBroken(existing) : null;
            if (broken != null && mode == PrefabMode.FillPlain)
                warn.Add(path + " was an unfinished fighter (" + broken + "), so it was rebuilt in place. Hand changes to it are lost.");
            if (existing != null && mode != PrefabMode.OverwriteAll && !(plain && mode == PrefabMode.FillPlain) && broken == null)
            {
                if (plain)
                {
                    // a plain model prefab (no fighter parts): left exactly as it is, and not listed as a fighter
                    warn.Add(path + " is a plain model, not a fighter, so it was left as it is and not used as one.");
                    return null;
                }
                log.AppendLine("4. Kept " + path + " (already there).");
                return existing;
            }

            string sidePath = side == FighterSide.Player ? PlayerTemplate : EnemyTemplate;
            string compPath = m.large ? LargeTemplate : sidePath;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(compPath) == null || AssetDatabase.LoadAssetAtPath<GameObject>(sidePath) == null)
            { warn.Add("Template prefab missing (" + compPath + " / " + sidePath + "): " + path + " not made."); return null; }

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(FbxOf(m));
            var avatar = AssetDatabase.LoadAllAssetsAtPath(FbxOf(m)).OfType<Avatar>().FirstOrDefault();
            var tpl = PrefabUtility.LoadPrefabContents(compPath);
            var sideTpl = PrefabUtility.LoadPrefabContents(sidePath);
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(model, scene);
                go.name = m.id;
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = tpl.transform.localScale;
                go.layer = sideTpl.layer;
                go.tag = sideTpl.tag;

                CopyAddedChildren(tpl, go, sideTpl.layer);
                CopyComponents(tpl, go);
                foreach (var c in go.GetComponents<Component>()) Remap(c, tpl, go);

                var anim = go.GetComponent<Animator>();
                if (anim != null) { anim.avatar = avatar; anim.applyRootMotion = false; }

                // Side: team from the side's own template (Ninja), so a large player fighter is on the player's team.
                var ai = go.GetComponent<MeleeAI>();
                var sideAi = sideTpl.GetComponent<MeleeAI>();
                if (ai != null && sideAi != null) { ai.team = sideAi.team; ai.freeForAll = false; }

                AddHandSockets(go, tpl, anim, log, m.id);
                foreach (var n in m.hide)
                {
                    var t = FindDeep(go.transform, n);
                    if (t != null) { t.gameObject.SetActive(false); log.AppendLine("   " + m.id + ": hid the baked '" + n + "'."); }
                    else warn.Add(m.id + ": '" + n + "' not found in the model, nothing hidden.");
                }
                foreach (var w in m.wear) Wear(go, anim, w, log, warn, m.id);
                // a gender already chosen on the prefab (by hand) survives a rebuild; the list above is only for new or unset ones
                var oldTag = existing != null ? existing.GetComponent<FighterGenderTag>() : null;
                SetGender(go, oldTag != null && oldTag.Gender != FighterGender.NotSet ? oldTag.Gender : m.gender);
                if (mat != null)
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                        r.sharedMaterials = Enumerable.Repeat(mat, Mathf.Max(1, r.sharedMaterials.Length)).ToArray();

                var saved = PrefabUtility.SaveAsPrefabAsset(go, path);
                log.AppendLine("4. " + (existing != null ? "Rebuilt " : "Made ") + path + (m.large ? " (from the Black Knight's set-up)" : ""));
                return saved;
            }
            catch (Exception ex)
            {
                warn.Add(path + " failed: " + ex.Message);
                return null;
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
                PrefabUtility.UnloadPrefabContents(tpl);
                PrefabUtility.UnloadPrefabContents(sideTpl);
            }
        }

        // A fighter prefab made by an early version of this tool (4GTN, Orc Brute, Monstrosity, Cleric, Lorekeeper): it has the fighter
        // scripts but no animation controller, so in a fight it T-poses, cannot attack and drops through the floor. Null = fine.
        static string WhyBroken(GameObject prefab)
        {
            var anim = prefab.GetComponent<Animator>();
            if (anim == null) return "no Animator";
            if (anim.runtimeAnimatorController == null) return "no animation controller";
            if (anim.avatar == null || !anim.avatar.isHuman) return "no humanoid avatar on the Animator";
            return null;
        }

        // Children the template added on top of its model (HeadAnchor), placed at the same share of the new model's height.
        static void CopyAddedChildren(GameObject tpl, GameObject go, int layer)
        {
            float tplTop = TopOf(tpl), newTop = TopOf(go);
            foreach (Transform child in tpl.transform)
            {
                if (!PrefabUtility.IsAddedGameObjectOverride(child.gameObject)) continue;
                if (go.transform.Find(child.name) != null) continue;
                var copy = Object.Instantiate(child.gameObject, go.transform);
                copy.name = child.name;
                copy.layer = layer;
                var lp = child.localPosition;
                if (tplTop > 1e-4f && newTop > 1e-4f) lp.y = lp.y / tplTop * newTop;
                copy.transform.localPosition = lp;
                copy.transform.localRotation = child.localRotation;
                copy.transform.localScale = child.localScale;
            }
        }

        static float TopOf(GameObject root)
        {
            float top = 0f;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var b = r.bounds;
                top = Mathf.Max(top, root.transform.InverseTransformPoint(new Vector3(b.center.x, b.max.y, b.center.z)).y);
            }
            return top;
        }

        static void CopyComponents(GameObject tpl, GameObject go)
        {
            var counts = new Dictionary<Type, int>();
            foreach (var src in tpl.GetComponents<Component>())
            {
                if (src == null || src is Transform) continue;
                var type = src.GetType();
                int idx; counts.TryGetValue(type, out idx); counts[type] = idx + 1;
                var have = go.GetComponents(type);
                var dst = idx < have.Length ? have[idx] : go.AddComponent(type);
                if (dst == null) continue;
                EditorUtility.CopySerialized(src, dst);
            }
        }

        // References that pointed into the template (sourceCollider, binder, HeadAnchor ...) now point to the same thing in the new prefab.
        static void Remap(Component c, GameObject tpl, GameObject go)
        {
            if (c == null || c is Transform) return;
            var so = new SerializedObject(c);
            var it = so.GetIterator();
            bool changed = false;
            while (it.NextVisible(true))
            {
                if (it.propertyType != SerializedPropertyType.ObjectReference || it.name == "m_Script") continue;
                var o = it.objectReferenceValue;
                if (o == null) continue;
                Transform t = o is Component oc ? oc.transform : o is GameObject og ? og.transform : null;
                if (t == null || !t.IsChildOf(tpl.transform)) continue;
                string rel = RelPath(tpl.transform, t);
                var nt = rel.Length == 0 ? go.transform : go.transform.Find(rel);
                Object nv = null;
                if (nt != null)
                {
                    if (o is GameObject) nv = nt.gameObject;
                    else
                    {
                        var comps = t.GetComponents(o.GetType());
                        int i = Array.IndexOf(comps, o);
                        var ncomps = nt.GetComponents(o.GetType());
                        if (i >= 0 && i < ncomps.Length) nv = ncomps[i];
                    }
                }
                it.objectReferenceValue = nv;
                changed = true;
            }
            if (changed) so.ApplyModifiedPropertiesWithoutUndo();
        }

        static string RelPath(Transform root, Transform t)
        {
            var parts = new List<string>();
            while (t != null && t != root) { parts.Insert(0, t.name); t = t.parent; }
            return string.Join("/", parts);
        }

        // A separate model worn on the head bone, at the bone's own origin (KayKit accessories are made for that).
        static void Wear(GameObject go, Animator anim, string path, StringBuilder log, List<string> warn, string id)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (model == null) { warn.Add(id + ": " + path + " not found, nothing worn."); return; }
            var head = FindDeep(go.transform, "head");
            if (head == null && anim != null && anim.isHuman) head = anim.GetBoneTransform(HumanBodyBones.Head);
            if (head == null) { warn.Add(id + ": no head bone, " + model.name + " not worn."); return; }
            if (head.Find(model.name) != null) return;
            var w = (GameObject)PrefabUtility.InstantiatePrefab(model, head);
            w.name = model.name;
            w.transform.localPosition = Vector3.zero;
            w.transform.localRotation = Quaternion.identity;
            w.layer = go.layer;
            log.AppendLine("   " + id + ": wears " + model.name + " on the head bone.");
        }

        static Transform FindDeep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        // WeaponHolder looks for 'handslot.r' / 'handslot.l'. Models without them (4GTN) get two empty sockets on the hand bones,
        // placed like the template's sockets relative to its hands.
        static void AddHandSockets(GameObject go, GameObject tpl, Animator anim, StringBuilder log, string id)
        {
            var holder = go.GetComponent<WeaponHolder>();
            string rName = "handslot.r", lName = "handslot.l";
            if (holder != null)
            {
                var hso = new SerializedObject(holder);
                var rp = hso.FindProperty("rightSocketName"); var lp = hso.FindProperty("leftSocketName");
                if (rp != null && !string.IsNullOrEmpty(rp.stringValue)) rName = rp.stringValue;
                if (lp != null && !string.IsNullOrEmpty(lp.stringValue)) lName = lp.stringValue;
            }
            AddSocket(go, tpl, anim, rName, HumanBodyBones.RightHand, log, id);
            AddSocket(go, tpl, anim, lName, HumanBodyBones.LeftHand, log, id);
        }

        static void AddSocket(GameObject go, GameObject tpl, Animator anim, string socket, HumanBodyBones bone, StringBuilder log, string id)
        {
            if (FindDeep(go.transform, socket) != null) return;
            Transform hand = null;
            if (anim != null && anim.avatar != null && anim.avatar.isHuman)
            {
                try { anim.Rebind(); hand = anim.GetBoneTransform(bone); } catch { hand = null; }
            }
            if (hand == null)
            {
                string side = bone == HumanBodyBones.RightHand ? ".r" : ".l";
                hand = FindDeep(go.transform, "hand" + side) ?? FindDeep(go.transform, "wrist" + side);
            }
            if (hand == null) { Debug.LogWarning("[Expansion] " + id + ": no hand bone for " + socket + "; weapons will not attach."); return; }
            var s = new GameObject(socket).transform;
            s.SetParent(hand, false);
            var ts = FindDeep(tpl.transform, socket);
            if (ts != null) { s.localPosition = ts.localPosition; s.localRotation = ts.localRotation; }
            log.AppendLine("   " + id + ": added the '" + socket + "' socket on '" + hand.name + "' (check the grip in Unity).");
        }

        static void SetGender(GameObject go, FighterGender g)
        {
            var tag = go.GetComponent<FighterGenderTag>();
            if (tag == null) tag = go.AddComponent<FighterGenderTag>();
            var so = new SerializedObject(tag);
            var p = so.FindProperty("gender");
            if (p == null) return;
            p.enumValueIndex = (int)g;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------ 5. catalog and expansion list
        static void FillCatalog(FighterCatalog catalog, Dictionary<string, GameObject[]> built, StringBuilder log)
        {
            foreach (var m in Models)
            {
                GameObject[] pe;
                if (!built.TryGetValue(m.id, out pe)) continue;
                var e = catalog.Find(m.id);
                if (e == null) { e = new FighterCatalog.Model { id = m.id }; catalog.models.Add(e); }
                if (pe[0] != null) e.playerPrefab = pe[0];
                e.enemyPrefab = null;   // player-only: never rolled as an enemy
                e.large = m.large;
            }
            EditorUtility.SetDirty(catalog);
            log.AppendLine("5. FighterCatalog: " + built.Count + " expansion models listed (blocked from every roll while unavailable).");
        }

        static ExpansionCharacters FillExpansion(FighterCatalog catalog, StringBuilder log, List<string> warn)
        {
            var list = AssetDatabase.LoadAssetAtPath<ExpansionCharacters>(ExpansionPath);
            if (list == null)
            {
                list = ScriptableObject.CreateInstance<ExpansionCharacters>();
                AssetDatabase.CreateAsset(list, ExpansionPath);
            }
            foreach (var m in Models)
            {
                var e = list.Find(m.id);
                if (e == null)
                {
                    var c = catalog != null ? catalog.Find(m.id) : null;
                    e = new ExpansionCharacters.Entry { id = m.id, prefab = c != null ? c.playerPrefab : null, large = m.large, available = false, store = ExpansionStore.InGameGold };
                    list.characters.Add(e);
                    log.AppendLine("5. ExpansionCharacters: added " + m.id + " (unavailable).");
                }
                if (string.IsNullOrEmpty(e.archetypeId)) e.archetypeId = m.archetypeId;
                if (e.prefab == null && catalog != null)
                {
                    // its prefab was deleted or moved: point it at the fighter in Buyable Characters (an empty or missing field only)
                    var c = catalog.Find(m.id);
                    if (c != null && c.playerPrefab != null) { e.prefab = c.playerPrefab; log.AppendLine("5. ExpansionCharacters: " + m.id + " now uses " + AssetDatabase.GetAssetPath(c.playerPrefab) + "."); }
                }
                e.variantOnly = false;
            }
            foreach (var v in Variants)
            {
                var e = list.Find(v[0]);
                if (e == null) { e = new ExpansionCharacters.Entry { id = v[0], available = false }; list.characters.Add(e); }
                if (string.IsNullOrEmpty(e.archetypeId)) e.archetypeId = v[1];
                e.variantOnly = true;
            }
            if (list.offers == null) list.offers = new List<ExpansionCharacters.Offer>();
            foreach (var a in Archetypes)
                if (list.FindOffer(a.id) == null) list.offers.Add(new ExpansionCharacters.Offer { archetypeId = a.id, price = 10000, forSale = false });
            EditorUtility.SetDirty(list);
            if (catalog != null && catalog.expansion == null) { catalog.expansion = list; EditorUtility.SetDirty(catalog); }
            var on = list.characters.Where(c => c != null && c.available).Select(c => c.id).ToList();
            log.AppendLine("5. ExpansionCharacters: offers for " + list.offers.Count + " archetypes (not for sale). Available now: " + (on.Count == 0 ? "none" : string.Join(", ", on)));
            return list;
        }

        // ------------------------------------------------------------------ 6. archetypes and signature weapons
        static Dictionary<string, WeaponDefinition> MakeSignatures(StringBuilder log, List<string> warn)
        {
            var res = new Dictionary<string, WeaponDefinition>();
            if (!AssetDatabase.IsValidFolder("Assets/Data")) AssetDatabase.CreateFolder("Assets", "Data");
            if (!AssetDatabase.IsValidFolder("Assets/Data/Weapons")) AssetDatabase.CreateFolder("Assets/Data", "Weapons");
            if (!AssetDatabase.IsValidFolder(SignatureFolder)) AssetDatabase.CreateFolder("Assets/Data/Weapons", "Expansion");
            var defs = AssetDatabase.FindAssets("t:WeaponDefinition").Select(g => AssetDatabase.LoadAssetAtPath<WeaponDefinition>(AssetDatabase.GUIDToAssetPath(g)))
                                    .Where(d => d != null && !d.expansionOnly && !AssetDatabase.GetAssetPath(d).StartsWith(SignatureFolder)).ToList();
            foreach (var s in Signatures)
            {
                string path = SignatureFolder + "/Sig_" + s.archetypeId + ".asset";
                var def = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(path);
                if (def == null)
                {
                    var main = AssetDatabase.LoadAssetAtPath<GameObject>(s.main);
                    if (main == null) { warn.Add("Signature weapon model missing: " + s.main); continue; }
                    var tpl = defs.FirstOrDefault(d => d.weaponClass == s.cls && Guess(d.displayName + " " + d.name) == s.cat)
                              ?? defs.FirstOrDefault(d => d.weaponClass == s.cls) ?? defs.FirstOrDefault();
                    def = tpl != null ? Object.Instantiate(tpl) : ScriptableObject.CreateInstance<WeaponDefinition>();
                    def.displayName = s.name;
                    def.description = "";
                    def.weaponClass = s.cls;
                    def.visualPrefab = main;
                    def.offhandVisualPrefab = string.IsNullOrEmpty(s.off) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(s.off);
                    def.category = s.cat;
                    def.offhandCategory = s.offCat;
                    def.expansionOnly = true;
                    def.largeOnly = s.large;
                    def.bossOnly = false;
                    def.ownerArchetype = s.archetypeId;   // Weapons2: the owner fights better with it
                    def.armouryType = "";
                    AssetDatabase.CreateAsset(def, path);
                    log.AppendLine("6. Made " + path + " (numbers and animations from '" + (tpl != null ? tpl.name : "defaults") + "'; check the grip in Unity).");
                }
                if (string.IsNullOrEmpty(def.ownerArchetype))
                {
                    def.ownerArchetype = s.archetypeId;   // Weapons2: only filled when empty, never overwritten
                    EditorUtility.SetDirty(def);
                    log.AppendLine("6. " + def.displayName + ": owner archetype set to " + s.archetypeId + ".");
                }
                if (!def.expansionOnly)
                {
                    // Carl: the characters' own weapons never spawn in the Standard Arena
                    def.expansionOnly = true;
                    EditorUtility.SetDirty(def);
                    log.AppendLine("6. " + def.displayName + ": Expansion Arena only again.");
                }
                res[s.archetypeId] = def;
            }
            return res;
        }

        static void FillArchetypes(FighterCatalog catalog, ExpansionCharacters expansion, Dictionary<string, WeaponDefinition> sigs, StringBuilder log, List<string> warn)
        {
            if (!AssetDatabase.IsValidFolder(ArchetypeFolder)) AssetDatabase.CreateFolder("Assets/Data", "Archetypes");
            var lib = AssetDatabase.LoadAssetAtPath<ArchetypeLibrary>(LibraryPath);
            if (lib == null) warn.Add("No ArchetypeLibrary at " + LibraryPath + " (run Tools > Kaiju > Book > Set Up Codex first).");

            foreach (var a in Archetypes)
            {
                string path = ArchetypeFolder + "/" + a.id + ".asset";
                var asset = AssetDatabase.LoadAssetAtPath<ArchetypeDefinition>(path);
                if (asset == null)
                {
                    asset = ScriptableObject.CreateInstance<ArchetypeDefinition>();
                    asset.archetypeId = a.id;
                    asset.displayName = a.name;
                    asset.classification = ArchetypeClass.Playable;
                    asset.modelIds = new List<string>(a.models);
                    asset.description = a.lore;
                    asset.modifiers = new List<ArchetypeModifier>(a.mods);
                    AssetDatabase.CreateAsset(asset, path);
                    log.AppendLine("6. Made " + path + ".");
                }
                if (string.IsNullOrEmpty(asset.archetypeId)) asset.archetypeId = a.id;
                if (asset.creatureTags == CreatureTag.None) asset.creatureTags = a.tags;
                if (asset.variantModelIds == null || asset.variantModelIds.Count == 0) asset.variantModelIds = new List<string>(a.variants);
                WeaponDefinition sig;
                if (asset.signatureLoadout == null && sigs.TryGetValue(a.id, out sig)) asset.signatureLoadout = sig;
                EditorUtility.SetDirty(asset);

                // Into the Codex only once one of its models is available.
                bool available = expansion != null && a.models.Any(id => { var e = expansion.Find(id); return e != null && e.available; });
                if (lib != null && available && !lib.entries.Contains(asset)) { lib.entries.Add(asset); log.AppendLine("6. Added " + a.name + " to the ArchetypeLibrary (Codex)."); }
                else if (!available) log.AppendLine("   " + a.name + ": not in the Codex yet (no model available).");
                // Fighters of this archetype need it for their skills, talent page and modifiers even while it is not in the Codex.
                if (lib != null)
                {
                    if (lib.outsideCodex == null) lib.outsideCodex = new List<ArchetypeDefinition>();
                    bool inCodex = lib.entries.Contains(asset);
                    if (!inCodex && !lib.outsideCodex.Contains(asset)) { lib.outsideCodex.Add(asset); log.AppendLine("6. " + a.name + ": usable by fighters (skills, talent page) while not in the Codex."); }
                    else if (inCodex) lib.outsideCodex.Remove(asset);
                }
            }

            // Existing archetypes: creature tags where nothing is ticked yet.
            if (lib != null)
            {
                foreach (var e in lib.entries)
                {
                    if (e == null || e.modelIds == null || e.modelIds.Count == 0 || e.creatureTags != CreatureTag.None) continue;
                    CreatureTag t;
                    if (!ExistingTags.TryGetValue(e.modelIds[0], out t)) { if (!e.isCharacter) warn.Add("No creature tags known for archetype '" + e.displayName + "': left empty (old name rules apply)."); continue; }
                    e.creatureTags = t;
                    EditorUtility.SetDirty(e);
                    log.AppendLine("7. " + e.displayName + ": creature tags " + t + ".");
                }
                EditorUtility.SetDirty(lib);
            }
        }

        // ------------------------------------------------------------------ 7. weapon categories
        static readonly string[] BluntMarks = { "hammer", "club", "mace", "staff", "flail", "fist", "morningstar" };   // SkillTags' old list

        static WeaponCategory Guess(string name)
        {
            string n = (name ?? "").ToLowerInvariant();
            if (n.Contains("shield")) return WeaponCategory.Shield;
            if (n.Contains("book") || n.Contains("tome")) return WeaponCategory.Book;
            if (System.Text.RegularExpressions.Regex.IsMatch(n, @"\bwands?(\b|_)")) return WeaponCategory.Wand;   // a wand, not Wandering
            if (n.Contains("staff")) return WeaponCategory.Staff;
            if (n.Contains("crossbow") || n.Contains("bow") || n.Contains("rifle") || n.Contains("shotgun") || n.Contains("pistol") || n.Contains("gun")) return WeaponCategory.Ranged;
            if (n.Contains("dagger") || n.Contains("knife")) return WeaponCategory.Dagger;
            if (n.Contains("fist") || n.Contains("claw") || n.Contains("knuckle")) return WeaponCategory.Fist;
            if (n.Contains("spear") || n.Contains("halberd") || n.Contains("pike") || n.Contains("scythe") || n.Contains("pitchfork") || n.Contains("trident") || n.Contains("lance") || n.Contains("glaive") || n.Contains("polearm")) return WeaponCategory.Polearm;
            if (n.Contains("axe")) return WeaponCategory.Axe;
            if (n.Contains("hammer") || n.Contains("mace") || n.Contains("club") || n.Contains("flail") || n.Contains("morningstar") || n.Contains("wrench")) return WeaponCategory.Blunt;
            if (n.Contains("sword") || n.Contains("katana") || n.Contains("blade") || n.Contains("sabre") || n.Contains("saber") || n.Contains("scimitar") || n.Contains("cutlass") || n.Contains("rapier")) return WeaponCategory.Blade;
            return WeaponCategory.None;
        }

        // A category that would change what the old name rule calls blunt is not set (keeps Purifying Strike and the like as they are).
        static WeaponCategory SafeGuess(string name, out bool conflict) { return SafeGuess(name, name, out conflict); }

        // guessFrom: the name the category is read from. oldRuleName: the names the old blunt rule looks at (SkillTags.IsBlunt).
        static WeaponCategory SafeGuess(string guessFrom, string oldRuleName, out bool conflict)
        {
            conflict = false;
            var c = Guess(guessFrom);
            if (c == WeaponCategory.None) return c;
            string n = (oldRuleName ?? "").ToLowerInvariant();
            bool oldBlunt = BluntMarks.Any(n.Contains);
            bool newBlunt = c == WeaponCategory.Blunt || c == WeaponCategory.Fist || c == WeaponCategory.Staff;
            if (oldBlunt != newBlunt) { conflict = true; return WeaponCategory.None; }
            return c;
        }

        // The main-hand part of a weapon: its model, else the name before '&' ('Club & Spike Shield' -> 'Club').
        static string MainName(WeaponDefinition d)
        {
            if (d.visualPrefab != null && Guess(d.visualPrefab.name) != WeaponCategory.None) return d.visualPrefab.name;
            foreach (var n in new[] { d.displayName, d.name })
            {
                if (string.IsNullOrEmpty(n)) continue;
                int amp = n.IndexOf('&');
                string main = amp > 0 ? n.Substring(0, amp) : n;
                if (Guess(main) != WeaponCategory.None) return main;
            }
            return d.displayName + " " + d.name;
        }

        static void FillWeaponCategories(StringBuilder log, List<string> warn)
        {
            int set = 0, fixedShields = 0;
            var none = new List<string>();
            foreach (var g in AssetDatabase.FindAssets("t:WeaponDefinition"))
            {
                var d = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(AssetDatabase.GUIDToAssetPath(g));
                if (d == null) continue;
                bool dirty = false, conflict;
                // The first version of this tool read 'Axe & Barbarian Shield' as a shield: a main-hand weapon held with a shield is re-read from its main part.
                bool misreadShield = d.category == WeaponCategory.Shield && d.weaponClass != WeaponClass.ShieldOnly;
                if (d.category == WeaponCategory.None || misreadShield)
                {
                    var c = SafeGuess(MainName(d), d.displayName + " " + d.name, out conflict);
                    if (conflict) warn.Add("Weapon '" + d.name + "': category left " + d.category + " (a guess would change whether it counts as blunt).");
                    if (c != WeaponCategory.None && c != d.category) { d.category = c; dirty = true; set++; if (misreadShield) fixedShields++; }
                    else if (c == WeaponCategory.None && !conflict && !misreadShield) none.Add(d.name);
                }
                if (d.offhandCategory == WeaponCategory.None && d.offhandVisualPrefab != null)
                {
                    var c = Guess(d.offhandVisualPrefab.name);
                    if (c != WeaponCategory.None) { d.offhandCategory = c; dirty = true; }
                }
                if (dirty) EditorUtility.SetDirty(d);
            }

            var pool = AssetDatabase.LoadAssetAtPath<ScriptableObject>(PoolPath);
            int parts = 0;
            if (pool != null)
            {
                var so = new SerializedObject(pool);
                var it = so.GetIterator();
                var paths = new List<string>();
                while (it.NextVisible(true)) if (it.name == "category" && it.propertyType == SerializedPropertyType.Enum) paths.Add(it.propertyPath);
                foreach (var p in paths)
                {
                    var cat = so.FindProperty(p);
                    if (cat == null || cat.enumValueIndex != 0) continue;
                    string parent = p.Substring(0, p.Length - ".category".Length);
                    var nm = so.FindProperty(parent + ".name");
                    var pf = so.FindProperty(parent + ".prefab");
                    string n = (nm != null ? nm.stringValue : "") + " " + (pf != null && pf.objectReferenceValue != null ? pf.objectReferenceValue.name : "");
                    bool conflict;
                    var c = SafeGuess(n, out conflict);
                    if (conflict) warn.Add("Loadout part '" + n.Trim() + "': category left None (a guess would change whether it counts as blunt).");
                    if (c == WeaponCategory.None) continue;
                    cat.enumValueIndex = (int)c;
                    parts++;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(pool);
            }
            else warn.Add("No LoadoutPool at " + PoolPath + ": loadout parts not categorised.");
            log.AppendLine("7. Weapon categories: " + set + " weapon definitions (" + fixedShields + " corrected from Shield to their main weapon) and " + parts + " loadout parts set." + (none.Count > 0 ? " Not recognised (left None): " + string.Join(", ", none) : ""));
        }

        // Loadout parts made from the expansion characters' own weapon models (anything under New-Additions, or the signature models by name)
        // are ticked 'expansion only', so the Standard Arena never puts them on the floor. Everything else stays free for every fighter.
        static void KeepUniqueWeaponsOutOfStandard(StringBuilder log)
        {
            var pool = AssetDatabase.LoadAssetAtPath<LoadoutPool>(PoolPath);
            if (pool == null) return;
            var sigNames = new HashSet<string>();
            foreach (var s in Signatures)
            {
                sigNames.Add(Path.GetFileNameWithoutExtension(s.main));
                if (!string.IsNullOrEmpty(s.off)) sigNames.Add(Path.GetFileNameWithoutExtension(s.off));
            }
            int n = 0;
            foreach (var list in new[] { pool.oneHand, pool.twoHand, pool.shields, pool.books, pool.offhandOnly })
                foreach (var part in list)
                {
                    if (part == null || part.prefab == null || part.expansionOnly) continue;
                    string path = AssetDatabase.GetAssetPath(part.prefab);
                    if (!path.StartsWith(NewArt + "/") && !sigNames.Contains(part.prefab.name)) continue;
                    part.expansionOnly = true;
                    n++;
                    log.AppendLine("8. Loadout part '" + part.name + "': Expansion Arena only (a character's own weapon).");
                }
            if (n > 0) EditorUtility.SetDirty(pool);
        }

        // ------------------------------------------------------------------ 8. armour skills
        static void MarkArmourSkills(StringBuilder log)
        {
            int n = 0;
            foreach (var g in AssetDatabase.FindAssets("t:SkillDefinition"))
            {
                var d = AssetDatabase.LoadAssetAtPath<SkillDefinition>(AssetDatabase.GUIDToAssetPath(g));
                if (d == null || d.damageTakenIsArmour) continue;
                if (!ArmourSkills.Contains(d.Id) && !ArmourSkills.Contains(d.displayName)) continue;
                d.damageTakenIsArmour = true;
                EditorUtility.SetDirty(d);
                n++;
            }
            log.AppendLine("8. Armour skills marked for armour penetration: " + n + ".");
        }
    }
}
#endif

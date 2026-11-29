#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Fighters.EditorTools
{
    /// <summary>
    /// Tools > Kaiju > Skills > Fill Skill Icon Library
    /// Finds the skill icon packs in the project, picks the icons by pack and number (the numbers on the contact sheets), and puts them
    /// in one SkillIconLibrary asset (Assets/Data/Skills/SkillIcons.asset). Nothing is copied: the library points at the original sprites.
    /// Only EMPTY entries are filled, so an icon you changed by hand is never overwritten. "Rebuild everything" overwrites all.
    /// The numbers come from the end of each file name ("... 14.png" is number 14); that is only used here, the library stores the sprites.
    /// </summary>
    public static class SkillIconLibraryBuilder
    {
        const string AssetPath = "Assets/Data/Skills/SkillIcons.asset";
        const int MaxIconSize = 256;   // the book draws icons small; 512 x ~80 icons would waste memory on the phone

        struct Row
        {
            public string skill, pack; public int number;
            public Row(string s, string p, int n) { skill = s; pack = p; number = n; }
        }

        static readonly Row[] Rows =
        {
            new Row("Sacred Conviction", "Paladin", 25),   // Paladin
            new Row("Divine Protection", "Paladin", 29),   // Paladin
            new Row("Last Stand", "Paladin", 43),   // Paladin
            new Row("Guardian's Oath", "Paladin", 22),   // Paladin
            new Row("Purifying Strike", "Paladin", 9),   // Paladin
            new Row("Holy Retribution", "Paladin", 47),   // Paladin
            new Row("Blood Rage", "Berserker", 32),   // Barbarian
            new Row("Frenzy", "Berserker", 47),   // Barbarian
            new Row("Unyielding", "Berserker", 23),   // Barbarian
            new Row("Brutal Strike", "Berserker", 33),   // Barbarian
            new Row("Battle Hunger", "Berserker", 34),   // Barbarian
            new Row("Shadow Step", "Illusionist", 43),   // Ninja
            new Row("Counterstrike", "Swordsman", 14),   // Ninja
            new Row("First Blood", "Pirate", 34),   // Ninja
            new Row("Elusive Presence", "Illusionist", 40),   // Ninja
            new Row("Fatal Precision", "Pirate", 15),   // Ninja
            new Row("Orcish Constitution", "Berserker", 27),   // Orc Raider
            new Row("Warrior's Momentum", "Berserker", 39),   // Orc Raider
            new Row("Thick Skin", "Summoner", 30),   // Orc Raider
            new Row("War Cry", "Pirate", 41),   // Orc Raider
            new Row("Relentless Assault", "Berserker", 5),   // Orc Raider
            new Row("Mechanical Body", "Buff", 34),   // Robot One, Clanker
            new Row("Emergency Repairs", "Buff", 19),   // Robot One
            new Row("Combat Analysis", "Buff", 43),   // Robot One
            new Row("Overclock", "Buff", 24),   // Robot One
            new Row("Reinforced Chassis", "Buff", 13),   // Robot One
            new Row("Opportunist", "Pirate", 29),   // Rogue Hooded
            new Row("Dirty Fighting", "Pirate", 38),   // Rogue Hooded
            new Row("Backstab", "Swordsman", 11),   // Rogue Hooded
            new Row("Resourceful", "Pirate", 24),   // Rogue Hooded
            new Row("Cheap Shot", "Pirate", 37),   // Rogue Hooded
            new Row("Fleshless", "Buff", 32),   // Skeleton Warrior, Skeleton Minion, Skeleton Rogue, Skeleton Golem
            new Row("Deathless Endurance", "DeBuff", 37),   // Skeleton Warrior
            new Row("Forgotten Technique", "Swordsman", 42),   // Skeleton Warrior
            new Row("Reassemble", "Blood mage", 39),   // Skeleton Warrior
            new Row("Tireless", "Buff", 12),   // Skeleton Warrior
            new Row("Demonic Heritage", "Pyromancer", 25),   // Tiefling
            new Row("Infernal Touch", "Pyromancer", 1),   // Tiefling
            new Row("Hellish Retaliation", "Pyromancer", 39),   // Tiefling
            new Row("Inner Flame", "Pyromancer", 32),   // Tiefling
            new Row("Soul Resonance", "Pyromancer", 33),   // Tiefling
            new Row("Blood Thirst", "Blood mage", 3),   // Vampire
            new Row("Blood Frenzy", "Blood mage", 8),   // Vampire
            new Row("Sanguine Feast", "Blood mage", 28),   // Vampire
            new Row("Ancient Blood", "Blood mage", 4),   // Vampire
            new Row("Predatory Instinct", "Blood mage", 17),   // Vampire
            new Row("Profaned Conviction", "Blood mage", 17),   // Fallen Paladin
            new Row("Corrupted Protection", "Blood mage", 27),   // Fallen Paladin
            new Row("Blackened Blade", "Blood mage", 9),   // Fallen Paladin
            new Row("Oathbreaker", "DeBuff", 36),   // Fallen Paladin
            new Row("Defiance of Death", "Blood mage", 39),   // Fallen Paladin
            new Row("Primal Strength", "Berserker", 1),   // Caveman
            new Row("Wild Swing", "Berserker", 4),   // Caveman
            new Row("Survival Instinct", "Monk", 27),   // Caveman
            new Row("Primitive Fury", "Buff", 41),   // Caveman
            new Row("Natural Toughness", "Buff", 18),   // Caveman
            new Row("Death Affinity", "DeBuff", 41),   // Necromancer
            new Row("Withering Touch", "DeBuff", 21),   // Necromancer
            new Row("Soul Harvest", "Blood mage", 38),   // Necromancer
            new Row("Undead Communion", "Summoner", 42),   // Necromancer
            new Row("Curse of Mortality", "DeBuff", 17),   // Necromancer
            new Row("Strength in Numbers", "Buff", 44),   // Skeleton Minion
            new Row("Mindless Obedience", "Buff", 15),   // Skeleton Minion
            new Row("Lingering Death", "Blood mage", 39),   // Skeleton Minion
            new Row("Brittle Bones", "DeBuff", 36),   // Skeleton Minion
            new Row("Silent Death", "Pirate", 34),   // Skeleton Rogue
            new Row("Grave Ambush", "DeBuff", 41),   // Skeleton Rogue
            new Row("Unnatural Reflexes", "Buff", 27),   // Skeleton Rogue
            new Row("Bone Counter", "Swordsman", 14),   // Skeleton Rogue
            new Row("Beast Regeneration", "Summoner", 41),   // Werewolf
            new Row("Savage Claws", "Summoner", 36),   // Werewolf
            new Row("Blood Scent", "Summoner", 38),   // Werewolf
            new Row("Feral Rage", "Summoner", 45),   // Werewolf
            new Row("Predator's Feast", "Summoner", 3),   // Werewolf
            new Row("Heavy Armour", "Buff", 34),   // Black Knight
            new Row("Crushing Blow", "Berserker", 49),   // Black Knight
            new Row("Unstoppable", "Buff", 21),   // Black Knight
            new Row("Martial Supremacy", "Swordsman", 28),   // Black Knight
            new Row("Unbroken Resolve", "Buff", 13),   // Black Knight
            new Row("Reinforced Plating", "Buff", 13),   // Clanker
            new Row("Hydraulic Strike", "Berserker", 16),   // Clanker
            new Row("Overheating", "Pyromancer", 50),   // Clanker
            new Row("Emergency Protocol", "Buff", 50),   // Clanker
            new Row("Frozen Core", "Cryomancer", 41),   // Frost Golem
            new Row("Chilling Presence", "Cryomancer", 3),   // Frost Golem
            new Row("Freezing Strike", "Cryomancer", 24),   // Frost Golem
            new Row("Ice Armour", "Cryomancer", 17),   // Frost Golem
            new Row("Shattering Body", "Cryomancer", 40),   // Frost Golem
            new Row("Bone Fortress", "Buff", 34),   // Skeleton Golem
            new Row("Bone Reconstruction", "Blood mage", 39),   // Skeleton Golem
            new Row("Harvest Remains", "Blood mage", 38),   // Skeleton Golem
            new Row("Deathly Presence", "DeBuff", 41),   // Skeleton Golem
        };

        [MenuItem("Tools/Kaiju/Skills/Fill Skill Icon Library")]
        static void Fill() { Run(false); }

        [MenuItem("Tools/Kaiju/Skills/Rebuild Skill Icon Library (overwrites all)")]
        static void Rebuild()
        {
            if (!EditorUtility.DisplayDialog("Rebuild skill icons", "This replaces EVERY icon in the library, including ones you changed by hand. Continue?", "Rebuild", "Cancel")) return;
            Run(true);
        }

        static void Run(bool overwrite)
        {
            string abs = EditorUtility.OpenFolderPanel("Select the folder that contains the skill icon packs (Class and Magic folders)", Application.dataPath, "");
            if (string.IsNullOrEmpty(abs)) return;
            abs = abs.Replace('\\', '/');
            string dataPath = Application.dataPath.Replace('\\', '/');
            if (!abs.StartsWith(dataPath))
            {
                EditorUtility.DisplayDialog("Skill icons", "The folder must be inside this project's Assets folder. Import the icon packs into Assets first.", "OK");
                return;
            }
            string root = "Assets" + abs.Substring(dataPath.Length);

            // pack folders under root, by cleaned-up name ("RPG Blood mage skill icons" -> "blood mage")
            var folders = new Dictionary<string, string>();
            CollectFolders(root, folders);

            var lib = AssetDatabase.LoadAssetAtPath<SkillIconLibrary>(AssetPath);
            if (lib == null)
            {
                EnsureFolder("Assets/Data");
                EnsureFolder("Assets/Data/Skills");
                lib = ScriptableObject.CreateInstance<SkillIconLibrary>();
                AssetDatabase.CreateAsset(lib, AssetPath);
            }

            var cache = new Dictionary<string, Dictionary<int, string>>();   // pack -> number -> texture path
            var problems = new List<string>();
            int filled = 0, kept = 0;

            foreach (var row in Rows)
            {
                var entry = lib.entries.Find(e => e != null && string.Equals(e.skillId, row.skill, System.StringComparison.OrdinalIgnoreCase));
                if (entry == null)
                {
                    entry = new SkillIconLibrary.Entry { skillId = row.skill };
                    lib.entries.Add(entry);
                }
                if (entry.icon != null && !overwrite) { kept++; continue; }

                string folder = FindPack(folders, row.pack);
                if (folder == null) { problems.Add(row.skill + ": no folder for pack '" + row.pack + "'"); continue; }

                Dictionary<int, string> index;
                if (!cache.TryGetValue(folder, out index)) { index = IndexPack(folder); cache[folder] = index; }

                string path;
                if (!index.TryGetValue(row.number, out path)) { problems.Add(row.skill + ": " + row.pack + " " + row.number + " not found in " + folder); continue; }

                var sprite = LoadAsSprite(path);
                if (sprite == null) { problems.Add(row.skill + ": " + path + " could not be used as a sprite"); continue; }

                entry.icon = sprite;
                entry.source = row.pack + " " + row.number;
                filled++;
            }

            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = lib;

            Debug.Log("[SkillIcons] " + Rows.Length + " skills: " + filled + " filled, " + kept + " already had an icon (left alone), " + problems.Count + " problems.\nLibrary: " + AssetPath, lib);
            foreach (var p in problems) Debug.LogWarning("[SkillIcons] " + p);
        }

        static void CollectFolders(string folder, Dictionary<string, string> into)
        {
            foreach (var sub in AssetDatabase.GetSubFolders(folder))
            {
                string key = Clean(Path.GetFileName(sub));
                if (!into.ContainsKey(key)) into[key] = sub;
                CollectFolders(sub, into);
            }
        }

        static string Clean(string folderName)
        {
            string s = folderName.ToLowerInvariant();
            s = Regex.Replace(s, @"^\s*\d+\s*", "");          // "50 Swordsman Skill Icons"
            s = s.Replace("rpg", "").Replace("skill icons", "").Replace("skill icon", "").Replace("icons", "");
            return s.Trim();
        }

        static string FindPack(Dictionary<string, string> folders, string pack)
        {
            string key = pack.ToLowerInvariant();
            string hit;
            if (folders.TryGetValue(key, out hit)) return hit;
            foreach (var kv in folders)   // fall back to "contains"; Buff must not pick DeBuff
            {
                if (key == "buff" && kv.Key.Contains("debuff")) continue;
                if (kv.Key.Contains(key)) return kv.Value;
            }
            return null;
        }

        static Dictionary<int, string> IndexPack(string folder)
        {
            var map = new Dictionary<int, string>();
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var m = Regex.Match(Path.GetFileNameWithoutExtension(path), @"(\d+)\s*$");
                if (!m.Success) continue;
                int n;
                if (int.TryParse(m.Groups[1].Value, out n) && !map.ContainsKey(n)) map[n] = path;
            }
            return map;
        }

        static Sprite LoadAsSprite(string path)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                bool changed = false;
                if (imp.textureType != TextureImporterType.Sprite) { imp.textureType = TextureImporterType.Sprite; changed = true; }
                if (imp.spriteImportMode != SpriteImportMode.Single) { imp.spriteImportMode = SpriteImportMode.Single; changed = true; }
                if (imp.mipmapEnabled) { imp.mipmapEnabled = false; changed = true; }
                if (imp.maxTextureSize > MaxIconSize) { imp.maxTextureSize = MaxIconSize; changed = true; }
                if (changed) imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
#endif

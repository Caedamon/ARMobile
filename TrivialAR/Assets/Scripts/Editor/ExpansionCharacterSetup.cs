#if UNITY_EDITOR
using System.IO;
using System.Text;
using Fighters;
using UnityEditor;
using UnityEngine;

// Menu: Tools > Kaiju > Fighters > Register Expansion Characters
//
// Lists the buyable characters in Assets/Prefabs/Buyable Characters (Normal and Large) in Assets/Data/ExpansionCharacters.asset,
// all of them unavailable (expansion-only: not for sale, never among the random recruits), and plugs that list into the FighterCatalog.
// Safe to run again: new prefabs are added, entries already in the list are never changed.
namespace KaijuTools
{
    public static class ExpansionCharacterSetup
    {
        const string Folder = "Assets/Prefabs/Buyable Characters";
        const string AssetPath = "Assets/Data/ExpansionCharacters.asset";
        const string CatalogPath = "Assets/Data/FighterCatalog.asset";

        [MenuItem("Tools/Kaiju/Fighters/Register Expansion Characters")]
        public static void Run()
        {
            var log = new StringBuilder();
            if (!AssetDatabase.IsValidFolder("Assets/Data")) AssetDatabase.CreateFolder("Assets", "Data");

            var list = AssetDatabase.LoadAssetAtPath<ExpansionCharacters>(AssetPath);
            if (list == null)
            {
                list = ScriptableObject.CreateInstance<ExpansionCharacters>();
                AssetDatabase.CreateAsset(list, AssetPath);
                log.AppendLine("  Made " + AssetPath + ".");
            }

            int added = 0;
            if (AssetDatabase.IsValidFolder(Folder))
            {
                foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { Folder }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    string id = Path.GetFileNameWithoutExtension(path);
                    if (list.Find(id) != null) continue;
                    list.characters.Add(new ExpansionCharacters.Entry
                    {
                        id = id,
                        prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path),
                        large = path.Replace('\\', '/').Contains("/Large/"),
                        available = false,
                        store = ExpansionStore.Undecided
                    });
                    added++;
                    log.AppendLine("  Added " + id + " (unavailable).");
                }
            }
            else log.AppendLine("  " + Folder + " not found.");
            EditorUtility.SetDirty(list);

            var catalog = AssetDatabase.LoadAssetAtPath<FighterCatalog>(CatalogPath);
            if (catalog != null && catalog.expansion == null)
            {
                catalog.expansion = list;
                EditorUtility.SetDirty(catalog);
                log.AppendLine("  Plugged into the FighterCatalog (expansion characters are never rolled at random).");
            }
            else if (catalog == null) log.AppendLine("  FighterCatalog not found at " + CatalogPath + ": run Tools > Kaiju > Fighters > Setup Fighter Generation, then this again.");

            AssetDatabase.SaveAssets();
            Debug.Log("[Expansion] " + list.characters.Count + " expansion character(s), " + added + " new.\n" + log);
        }
    }
}
#endif

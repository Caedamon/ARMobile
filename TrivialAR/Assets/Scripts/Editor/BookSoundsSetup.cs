// File: Assets/Scripts/Editor/BookSoundsSetup.cs
#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Game;

// Tools > Kaiju > Book > Set Up Book Sounds
// Puts the book clips into the three sound sets of the BookStage prefab (Open Sounds, Close Sounds, Page Turn Sounds):
//   ModernDayFX: book_open_*, book_close_*, book_page_turn_*, paper_page_turn_*
//   Mixed (the ARena pack, optional variants): ARena_Book_Open_*, ARena_Book_Close_*, ARena_Book_Page_Turn_*
// Only ADDS clips a set does not hold yet: nothing is removed or reordered and no clip goes in twice, so it is safe to run again.
// One clip is picked per action from the whole set, so a ModernDayFX and a Mixed sound never play together for the same action.
// To drop a clip, delete it from the set in the Inspector (running this again would put it back).
// The audition-only and reward files of the Mixed folder do not match these names and are never picked up.
namespace KaijuTools
{
    public static class BookSoundsSetup
    {
        static readonly string[] Folders = { "ModernDayFX", "Mixed" };

        [MenuItem("Tools/Kaiju/Book/Set Up Book Sounds")]
        public static void Run()
        {
            var clips = FindClips();
            var open = Pick(clips, "book_open_", "arena_book_open_");
            var close = Pick(clips, "book_close_", "arena_book_close_");
            var turn = Pick(clips, "book_page_turn_", "paper_page_turn_", "arena_book_page_turn_");
            if (open.Count + close.Count + turn.Count == 0)
            {
                EditorUtility.DisplayDialog("Book sounds", "Found no book open / close / page turn clips in a ModernDayFX or Mixed folder.\nNothing was changed.", "OK");
                return;
            }

            var paths = AssetDatabase.FindAssets("BookStage t:Prefab").Select(AssetDatabase.GUIDToAssetPath).ToList();
            int seen = 0, added = 0;
            foreach (var path in paths)
            {
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var stage = root.GetComponent<BookStage>();
                    if (stage == null) continue;
                    seen++;
                    var so = new SerializedObject(stage);
                    bool changed = false;
                    changed |= AddMissing(so, "openSounds", open, ref added);
                    changed |= AddMissing(so, "closeSounds", close, ref added);
                    changed |= AddMissing(so, "pageTurnSounds", turn, ref added);
                    if (changed)
                    {
                        so.ApplyModifiedPropertiesWithoutUndo();
                        PrefabUtility.SaveAsPrefabAsset(root, path);
                    }
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }

            string msg = seen == 0
                ? "No BookStage prefab found. Run Tools > Kaiju > Game > Create Book Prefabs first."
                : "Added " + added + " clip(s) to the sound sets of " + seen + " Book prefab(s) (clips already there were kept).\n\n"
                  + "Open: " + Names(open) + "\nClose: " + Names(close) + "\nPage turn: " + Names(turn);
            Debug.Log("[Book] " + msg.Replace("\n", "  "));
            EditorUtility.DisplayDialog("Book sounds", msg, "OK");
        }

        // adds the clips the set does not hold yet (an empty slot is reused before the list grows); nothing is removed
        static bool AddMissing(SerializedObject so, string setName, List<AudioClip> clips, ref int added)
        {
            var arr = so.FindProperty(setName + ".clips");
            if (arr == null || !arr.isArray || clips.Count == 0) return false;
            var have = new HashSet<Object>();
            for (int i = 0; i < arr.arraySize; i++)
            {
                var o = arr.GetArrayElementAtIndex(i).objectReferenceValue;
                if (o != null) have.Add(o);
            }

            bool changed = false;
            foreach (var clip in clips)
            {
                if (have.Contains(clip)) continue;
                int slot = -1;
                for (int i = 0; i < arr.arraySize; i++)
                    if (arr.GetArrayElementAtIndex(i).objectReferenceValue == null) { slot = i; break; }
                if (slot < 0) { slot = arr.arraySize; arr.arraySize = slot + 1; }
                arr.GetArrayElementAtIndex(slot).objectReferenceValue = clip;
                have.Add(clip);
                added++;
                changed = true;
            }
            return changed;
        }

        static List<AudioClip> FindClips()
        {
            var result = new List<AudioClip>();
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip"))
            {
                var p = AssetDatabase.GUIDToAssetPath(guid);
                var norm = p.Replace('\\', '/');
                if (!Folders.Any(f => norm.Contains("/" + f + "/"))) continue;
                var c = AssetDatabase.LoadAssetAtPath<AudioClip>(p);
                if (c != null) result.Add(c);
            }
            return result;
        }

        static List<AudioClip> Pick(List<AudioClip> clips, params string[] prefixes)
        {
            return clips.Where(c => prefixes.Any(pre => c.name.ToLowerInvariant().StartsWith(pre))).Distinct().OrderBy(c => c.name).ToList();
        }

        static string Names(List<AudioClip> clips)
        {
            return clips.Count == 0 ? "(none found)" : string.Join(", ", clips.Select(c => c.name).ToArray());
        }
    }
}
#endif

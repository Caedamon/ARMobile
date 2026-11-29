using System;
using System.IO;
using UnityEngine;

namespace Fighters
{
    /// <summary>
    /// Saves the Codex progress in its own file (codex.json in the persistent data folder), separate from the run save, so it
    /// never depends on a fighter and a dead fighter can never take it along. Written every time something is learned.
    /// </summary>
    public static class CodexStore
    {
        static string FilePath { get { return Path.Combine(Application.persistentDataPath, "codex.json"); } }

        /// <summary>Always returns something usable: the saved progress, or an empty one.</summary>
        public static CodexProgress Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var p = JsonUtility.FromJson<CodexProgress>(File.ReadAllText(FilePath));
                    if (p != null)
                    {
                        if (p.entries == null) p.entries = new System.Collections.Generic.List<ArchetypeKnowledge>();
                        foreach (var k in p.entries)
                        {
                            if (k == null) continue;
                            if (k.words == null) k.words = new System.Collections.Generic.List<int>();
                            if (k.modifierKinds == null) k.modifierKinds = new System.Collections.Generic.List<int>();
                        }
                        return p;
                    }
                }
            }
            catch (Exception e) { Debug.LogWarning("[Codex] Could not read the codex file: " + e.Message); }
            return new CodexProgress();
        }

        public static void Save(CodexProgress progress)
        {
            if (progress == null) return;
            try { File.WriteAllText(FilePath, JsonUtility.ToJson(progress, true)); }
            catch (Exception e) { Debug.LogWarning("[Codex] Could not write the codex file: " + e.Message); }
        }

        public static void Delete()
        {
            try { if (File.Exists(FilePath)) File.Delete(FilePath); }
            catch (Exception e) { Debug.LogWarning("[Codex] Could not delete the codex file: " + e.Message); }
        }
    }
}

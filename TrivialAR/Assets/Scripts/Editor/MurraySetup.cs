// File: Assets/Scripts/Editor/MurraySetup.cs
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Economy;
using Fighters;
using Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KaijuTools
{
    /// <summary>
    /// Tools > Kaiju > Shop > Set Up Murray (also part of Set Up AR Shop). Safe to run again.
    ///  1. makes Assets/Resources/MerchantDialogue.asset (Murray's name, title and every line; edit them there),
    ///  2. renders his portrait from the Skeleton Minion model (Assets/Art/Shop/MurrayPortrait.png) when the asset has none,
    ///  3. gives the four scrolls the real skill icons (nothing is copied: the items point at the original sprites in the skill packs).
    ///
    /// ICON MAP (pack + the number on the contact sheets). Only the first four are configured now; the rest are written down for later.
    ///   Scroll of Resurrection  Priest 26        Scroll of Shielding     Paladin 29
    ///   Scroll of Empowerment   Buff 1           Scroll of Regeneration  Buff 8
    ///   Later: Bloodlust Blood mage 3 | Swiftness Buff 22 | Evasion Buff 27 | Death's Defiance Paladin 43 | Tome of Might Buff 40 | Tome of Ego Buff 21 |
    ///   Tome of Education Priest 38 | Tome of Insight Buff 43 | Tome of Mastery Buff 39 | Tome of Enlightenment Paladin 49 | Scroll of Rebirth Priest 47 |
    ///   Scroll of Rediscovery Priest 37 | Scroll of Ascension and Scroll of Experience Buff 12 | Scroll of Understanding Buff 39 | Scroll of Fortune Buff 25 |
    ///   Forgotten Manuscript Blood mage 40 | Martial Records Paladin 28
    /// </summary>
    public static class MurraySetup
    {
        const string DialoguePath = "Assets/Resources/MerchantDialogue.asset";
        const string PortraitPath = "Assets/Art/Shop/MurrayPortrait.png";
        const string ItemDir = "Assets/Data/Shop/Items";
        const string OldIconDir = "Assets/Art/Shop/Icons/";       // the placeholders drawn by the first shop package
        const string LibraryPath = "Assets/Data/Skills/SkillIcons.asset";
        const string CodexLibraryPath = "Assets/Data/ArchetypeLibrary.asset";
        const string CodexEntryPath = "Assets/Data/Archetypes/Murray.asset";
        const int MaxIconSize = 256;

        struct IconRow
        {
            public string item, pack; public int number;
            public IconRow(string item, string pack, int number) { this.item = item; this.pack = pack; this.number = number; }
        }

        static readonly IconRow[] Icons =
        {
            new IconRow("ScrollOfResurrection", "Priest", 26),
            new IconRow("ScrollOfShielding",    "Paladin", 29),
            new IconRow("ScrollOfEmpowerment",  "Buff", 1),
            new IconRow("ScrollOfRegeneration", "Buff", 8),
            new IconRow("TomeOfMight",          "Buff", 40),
            new IconRow("TomeOfEgo",            "Buff", 21),
            new IconRow("TomeOfEducation",      "Priest", 38),
            new IconRow("TomeOfInsight",        "Buff", 43),
            new IconRow("TomeOfEnlightenment",  "Paladin", 49),
        };

        [MenuItem("Tools/Kaiju/Shop/Set Up Murray")]
        static void Menu()
        {
            var log = new StringBuilder();
            Selection.activeObject = null;
            RunInto(log, false);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Murray] Set up.\n" + log);
        }

        [MenuItem("Tools/Kaiju/Shop/Remake Murray Portrait")]
        static void RemakePortrait()
        {
            var log = new StringBuilder();
            Selection.activeObject = null;
            RunInto(log, true);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Murray] Portrait.\n" + log);
        }

        /// <summary>Gives the items that are still missing their icon the skill icon from the table above (the tome setup calls this after making the tomes).</summary>
        public static void FillIcons(StringBuilder log) { SetUpIcons(log); }

        /// <summary>Called by Set Up AR Shop.</summary>
        public static void RunInto(StringBuilder log, bool forcePortrait)
        {
            Directory.CreateDirectory("Assets/Resources");
            var dlg = SetUpDialogue(log);
            SetUpPortrait(dlg, forcePortrait, log);
            SetUpCodex(dlg, log);
            SetUpIcons(log);
        }

        // ------------------------------------------------------------------ 1. the dialogue asset
        static MerchantDialogue SetUpDialogue(StringBuilder log)
        {
            var dlg = AssetDatabase.LoadAssetAtPath<MerchantDialogue>(DialoguePath);
            if (dlg == null)
            {
                dlg = ScriptableObject.CreateInstance<MerchantDialogue>();
                AssetDatabase.CreateAsset(dlg, DialoguePath);
                log.AppendLine("  Created " + DialoguePath + " (Murray's name, title and all his lines: edit them there).");
            }
            return dlg;
        }

        // ------------------------------------------------------------------ 2. the portrait
        static void SetUpPortrait(MerchantDialogue dlg, bool force, StringBuilder log)
        {
            if (dlg == null) return;
            if (dlg.portrait != null && !force) return;

            // a picture already rendered earlier: just use it
            if (!force)
            {
                var existing = AssetDatabase.LoadAssetAtPath<Sprite>(PortraitPath);
                if (existing != null) { dlg.portrait = existing; EditorUtility.SetDirty(dlg); log.AppendLine("  Portrait: used " + PortraitPath); return; }
            }

            string why;
            if (RenderPortrait(dlg.modelId, out why))
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(PortraitPath);
                if (sprite != null)
                {
                    dlg.portrait = sprite;
                    EditorUtility.SetDirty(dlg);
                    log.AppendLine("  Portrait: rendered " + PortraitPath + " from the " + dlg.modelId + " model.");
                    return;
                }
                why = "the picture was written but is not a sprite";
            }
            log.AppendLine("  Portrait: NOT made (" + why + "). The 2D shop shows a plain 'M' until you assign a Sprite to 'Portrait' on " + DialoguePath + ".");
        }

        static bool RenderPortrait(string modelId, out string why)
        {
            why = null;
            var catalog = FindCatalog();
            if (catalog == null) { why = "no Fighter Catalog asset in the project"; return false; }
            var prefab = FindModel(catalog, modelId);
            if (prefab == null) { why = "no model '" + modelId + "' (or any Skeleton) in the Fighter Catalog"; return false; }

            Scene3 scene = default(Scene3);
            RenderTexture rt = null;
            Camera cam = null;
            GameObject camGo = null, lightGo = null, model = null;
            var prevActive = RenderTexture.active;
            try
            {
                var ps = EditorSceneManager.NewPreviewScene();
                scene.scene = ps;

                model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, ps);
                model.transform.position = Vector3.zero;
                model.transform.rotation = Quaternion.identity;

                // not a T-pose: put the model in a clip of the game's animation pack (its idle), a moment into the clip
                string poseNote = PoseModel(model);
                Debug.Log("[Murray] Portrait pose: " + poseNote);

                var rends = model.GetComponentsInChildren<Renderer>();
                if (rends.Length == 0) { why = "the model has no renderers"; return false; }
                foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.updateWhenOffscreen = true;     // bounds follow the posed bones
                Bounds b = rends[0].bounds;
                foreach (var r in rends) b.Encapsulate(r.bounds);

                float h = Mathf.Max(0.01f, b.size.y);

                camGo = new GameObject("PortraitCamera");
                SceneManagerMove(camGo, ps);
                cam = camGo.AddComponent<Camera>();
                cam.scene = ps;
                cam.orthographic = true;
                float size = h * PortraitSize;                     // half the height of the picture: bigger = the camera is further back
                cam.orthographicSize = size;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.20f, 0.18f, 0.15f, 1f);
                cam.nearClipPlane = 0.01f;
                cam.farClipPlane = h * 10f;
                cam.allowHDR = false;
                cam.allowMSAA = false;
                // the TOP of the picture sits a little above the top of the head, whatever the model's bones are called
                camGo.transform.position = new Vector3(b.center.x, b.max.y + h * HeadRoom - size, b.center.z + h * 3f);   // the model faces +Z
                camGo.transform.rotation = Quaternion.LookRotation(Vector3.back, Vector3.up);

                lightGo = new GameObject("PortraitLight");
                SceneManagerMove(lightGo, ps);
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1.1f;
                lightGo.transform.rotation = Quaternion.Euler(25f, 160f, 0f);

                rt = new RenderTexture(512, 512, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;
                cam.Render();

                RenderTexture.active = rt;
                var tex = new Texture2D(512, 512, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, 512, 512), 0, 0);
                tex.Apply();
                var png = tex.EncodeToPNG();
                Object.DestroyImmediate(tex);

                Directory.CreateDirectory(Path.GetDirectoryName(PortraitPath));
                File.WriteAllBytes(PortraitPath, png);
                AssetDatabase.ImportAsset(PortraitPath, ImportAssetOptions.ForceUpdate);

                var imp = AssetImporter.GetAtPath(PortraitPath) as TextureImporter;
                if (imp != null)
                {
                    imp.textureType = TextureImporterType.Sprite;
                    imp.spriteImportMode = SpriteImportMode.Single;
                    imp.mipmapEnabled = false;
                    imp.maxTextureSize = 512;
                    imp.SaveAndReimport();
                }
                return true;
            }
            catch (System.Exception e)
            {
                why = e.GetType().Name + ": " + e.Message;
                return false;
            }
            finally
            {
                RenderTexture.active = prevActive;
                if (cam != null) cam.targetTexture = null;          // the camera must let go before the texture is released
                if (rt != null) { rt.Release(); Object.DestroyImmediate(rt); }
                if (model != null) Object.DestroyImmediate(model);
                if (camGo != null) Object.DestroyImmediate(camGo);
                if (lightGo != null) Object.DestroyImmediate(lightGo);
                if (scene.scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene.scene);
            }
        }

        struct Scene3 { public UnityEngine.SceneManagement.Scene scene; }

        static void SceneManagerMove(GameObject go, UnityEngine.SceneManagement.Scene s)
        {
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, s);
        }

        // Portrait framing. PortraitSize: half the picture height as a share of the model's height (0.30 = the picture shows 60% of him).
        // HeadRoom: the empty space above the top of his head, as a share of his height.
        const float PortraitSize = 0.30f;
        const float HeadRoom = 0.05f;

        // Poses the model with the idle clip of the Animation Pack (found anywhere in the project). Returns what happened (for the Console).
        static string PoseModel(GameObject model)
        {
            AnimationClip clip = null;
            string from = null;
            foreach (var guid in AssetDatabase.FindAssets("t:AnimationPack"))
            {
                var pack = AssetDatabase.LoadAssetAtPath<Combat.AnimationPack>(AssetDatabase.GUIDToAssetPath(guid));
                if (pack == null) continue;
                clip = pack.idleOriginal != null ? pack.idleOriginal : pack.idleUnarmed;
                if (clip != null) { from = AssetDatabase.GetAssetPath(pack); break; }
            }
            if (clip == null)
            {
                // no pack: any clip called Idle that is not a pose-only one
                foreach (var guid in AssetDatabase.FindAssets("Idle t:AnimationClip"))
                {
                    var c = AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetDatabase.GUIDToAssetPath(guid));
                    if (c != null && c.name.IndexOf("idle", System.StringComparison.OrdinalIgnoreCase) >= 0 && !c.name.StartsWith("__preview")) { clip = c; from = AssetDatabase.GetAssetPath(c); break; }
                }
            }
            if (clip == null) return "no idle clip found: the model stays in its T-pose.";

            try
            {
                clip.SampleAnimation(model, Mathf.Min(0.35f, clip.length * 0.5f));
                return "'" + clip.name + "' (from " + from + ").";
            }
            catch (System.Exception e) { return "could not sample '" + clip.name + "' (" + e.Message + "): the model stays in its T-pose."; }
        }

        static FighterCatalog FindCatalog()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:FighterCatalog"))
            {
                var c = AssetDatabase.LoadAssetAtPath<FighterCatalog>(AssetDatabase.GUIDToAssetPath(guid));
                if (c != null) return c;
            }
            return null;
        }

        static GameObject FindModel(FighterCatalog catalog, string modelId)
        {
            GameObject p = Pick(!string.IsNullOrEmpty(modelId) ? catalog.Find(modelId) : null);
            if (p != null) return p;
            if (catalog.models != null)
                foreach (var m in catalog.models)
                    if (m != null && !string.IsNullOrEmpty(m.id) && m.id.IndexOf("Skeleton", System.StringComparison.OrdinalIgnoreCase) >= 0 && !m.large)
                    {
                        p = Pick(m);
                        if (p != null) return p;
                    }
            return null;
        }

        static GameObject Pick(FighterCatalog.Model m)
        {
            if (m == null) return null;
            return m.enemyPrefab != null ? m.enemyPrefab : m.playerPrefab;
        }

        // ------------------------------------------------------------------ 3. Murray's Codex page
        // "Murray, the Magnificent": a character entry in the Codex, after the fighter classes. Created once; edit the asset afterwards (nothing is overwritten).
        static void SetUpCodex(MerchantDialogue dlg, StringBuilder log)
        {
            var lib = AssetDatabase.LoadAssetAtPath<ArchetypeLibrary>(CodexLibraryPath);
            if (lib == null) { log.AppendLine("  Codex: no " + CodexLibraryPath + " yet. Run Tools > Kaiju > Book > Set Up Codex first, then Set Up Murray again."); return; }

            var a = AssetDatabase.LoadAssetAtPath<ArchetypeDefinition>(CodexEntryPath);
            if (a == null)
            {
                string dir = Path.GetDirectoryName(CodexEntryPath).Replace('\\', '/');
                if (!AssetDatabase.IsValidFolder(dir)) Directory.CreateDirectory(dir);
                a = ScriptableObject.CreateInstance<ArchetypeDefinition>();
                a.archetypeId = "murray";
                a.displayName = "Murray, the Magnificent";
                a.classification = ArchetypeClass.EnemyOnly;
                a.isCharacter = true;
                a.portraitModelId = dlg != null && !string.IsNullOrEmpty(dlg.modelId) ? dlg.modelId : "Skeleton_Minion";
                a.classLabel = "Merchant of Questionable Morality";
                a.unlockCounterKey = MerchantTalk.VisitsKey;
                a.undiscoveredHint = "Someone of great importance keeps a shop on the hub. He will insist that you visit.";
                a.description = "According to Murray, he is an ancient and immensely powerful being whose deeds have shaped the course of history. " +
                                "Unfortunately, all known records of these achievements appear to have been written by Murray himself.";
                a.profile = new System.Collections.Generic.List<ProfileRow>
                {
                    new ProfileRow("Might", "Classified", ProfileTone.Faint),
                    new ProfileRow("Ego", "Immeasurable", ProfileTone.Gold),
                    new ProfileRow("Education", "Self-proclaimed", ProfileTone.Plain),
                    new ProfileRow("Insight", "Questionable", ProfileTone.Bad),
                    new ProfileRow("Gold", "Never enough", ProfileTone.Gold),
                };
                a.weaknessLabel = "Known weaknesses";
                a.weakness = "Customers who leave without purchasing anything.";
                a.footerLeft = "Visits  {count}";
                a.footerRight = "Defeated  Never";
                AssetDatabase.CreateAsset(a, CodexEntryPath);
                log.AppendLine("  Codex: created " + CodexEntryPath + " (Murray's page: edit it there).");
            }
            if (lib.entries == null) lib.entries = new System.Collections.Generic.List<ArchetypeDefinition>();
            if (!lib.entries.Contains(a))
            {
                lib.entries.Add(a);
                EditorUtility.SetDirty(lib);
                log.AppendLine("  Codex: Murray added to the end of the Archetype Library (it lists " + lib.entries.Count + " entries).");
            }
        }

        // ------------------------------------------------------------------ 4. the scroll icons
        static void SetUpIcons(StringBuilder log)
        {
            var library = AssetDatabase.LoadAssetAtPath<SkillIconLibrary>(LibraryPath);
            Dictionary<string, string> folders = null;                          // cleaned pack name -> folder, built only when needed
            var cache = new Dictionary<string, Dictionary<int, string>>();      // folder -> number -> texture

            foreach (var row in Icons)
            {
                string itemPath = ItemDir + "/" + row.item + ".asset";
                var item = AssetDatabase.LoadAssetAtPath<ShopItemDefinition>(itemPath);
                if (item == null) { log.AppendLine("  Icon: " + itemPath + " not found (run Tools > Kaiju > Shop > Set Up Shop first)."); continue; }

                string current = item.icon != null ? AssetDatabase.GetAssetPath(item.icon) : null;
                bool replaceable = item.icon == null || (current != null && current.Replace('\\', '/').StartsWith(OldIconDir));
                if (!replaceable) { log.AppendLine("  Icon: " + row.item + " keeps its own icon (" + current + ")."); continue; }

                string texture = FindIcon(row.pack, row.number, library, ref folders, cache);
                if (texture == null) { log.AppendLine("  Icon: " + row.item + ": " + row.pack + " " + row.number + " not found. Is the " + row.pack + " skill icon pack imported?"); continue; }

                var sprite = AsSprite(texture);
                if (sprite == null) { log.AppendLine("  Icon: " + texture + " could not be used as a sprite."); continue; }

                item.icon = sprite;
                EditorUtility.SetDirty(item);
                log.AppendLine("  Icon: " + row.item + " = " + row.pack + " " + row.number + " (" + texture + ")");
            }
        }

        static string FindIcon(string pack, int number, SkillIconLibrary library, ref Dictionary<string, string> folders, Dictionary<string, Dictionary<int, string>> cache)
        {
            var candidates = new List<string>();

            // 1. the skill icon library knows where the pack lives (an entry whose source says "Priest 12")
            if (library != null)
                foreach (var e in library.entries)
                {
                    if (e == null || e.icon == null || string.IsNullOrEmpty(e.source)) continue;
                    if (!e.source.StartsWith(pack + " ", System.StringComparison.OrdinalIgnoreCase)) continue;
                    string p = AssetDatabase.GetAssetPath(e.icon);
                    if (string.IsNullOrEmpty(p)) continue;
                    string dir = Path.GetDirectoryName(p).Replace('\\', '/');
                    if (!candidates.Contains(dir)) candidates.Add(dir);
                    string parent = Path.GetDirectoryName(dir);
                    if (!string.IsNullOrEmpty(parent)) { parent = parent.Replace('\\', '/'); if (!candidates.Contains(parent)) candidates.Add(parent); }
                }

            // 2. else folders called like the pack, anywhere in Assets
            if (folders == null) { folders = new Dictionary<string, string>(); Collect("Assets", folders); }
            // the Priest pack's folder is spelled "RPG Prist skill icons" (sic), so both spellings are tried
            var keys = new List<string> { pack.ToLowerInvariant() };
            if (keys[0] == "priest") keys.Add("prist");
            foreach (var key in keys)
            {
                string exact;
                if (folders.TryGetValue(key, out exact) && !candidates.Contains(exact)) candidates.Add(exact);
                foreach (var kv in folders)
                {
                    if (key == "buff" && kv.Key.Contains("debuff")) continue;
                    if (kv.Key.Contains(key) && !candidates.Contains(kv.Value)) candidates.Add(kv.Value);
                }
            }

            foreach (var folder in candidates)
            {
                Dictionary<int, string> index;
                if (!cache.TryGetValue(folder, out index)) { index = Index(folder); cache[folder] = index; }
                string path;
                if (index.TryGetValue(number, out path)) return path;
            }
            return null;
        }

        static void Collect(string folder, Dictionary<string, string> into)
        {
            foreach (var sub in AssetDatabase.GetSubFolders(folder))
            {
                string key = Clean(Path.GetFileName(sub));
                if (!into.ContainsKey(key)) into[key] = sub;
                Collect(sub, into);
            }
        }

        static string Clean(string folderName)
        {
            string s = folderName.ToLowerInvariant();
            s = Regex.Replace(s, @"^\s*\d+\s*", "");
            s = s.Replace("rpg", "").Replace("skill icons", "").Replace("skill icon", "").Replace("icons", "");
            return s.Trim();
        }

        static Dictionary<int, string> Index(string folder)
        {
            var map = new Dictionary<int, string>();
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var m = Regex.Match(Path.GetFileNameWithoutExtension(path), @"(\d+)\s*$");
                int n;
                if (m.Success && int.TryParse(m.Groups[1].Value, out n) && !map.ContainsKey(n)) map[n] = path;
            }
            return map;
        }

        static Sprite AsSprite(string path)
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
    }
}

// File: Assets/Scripts/Editor/GemSetup.cs
using System.Collections.Generic;
using System.IO;
using System.Text;
using Economy;
using Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KaijuTools
{
    /// <summary>
    /// Tools > Kaiju > Gems > Set Up Gems. Safe to run again.
    ///  1. gives the three gem models (Art/Stuff/Stuff/Stuff/Gem_Small, Gem_Medium, Gem_Large) their texture if it is missing,
    ///  2. renders each to a picture with a see-through background (Assets/Art/Shop/Icons/Gem_*.png) when that picture does not exist yet,
    ///  3. puts them in the ShopSkin (gemSmall / gemMedium / gemLarge) and the small one in RewardRevealSettings.gemSprite,
    ///     but only where the slot is empty or already holds one of these pictures (your own sprites are kept).
    /// Small blue = Normal boss, medium green = Hard, large red = Epic. The Gem numbers are in ShopConfig (Gems header).
    /// "Remake Gem Icons (overwrite)" renders the three pictures again.
    /// </summary>
    public static class GemSetup
    {
        const string ModelDir = "Assets/Art/Stuff/Stuff/Stuff/";
        const string IconDir = "Assets/Art/Shop/Icons/";
        const string RevealSettingsPath = "Assets/Resources/RewardRevealSettings.asset";
        const int IconSize = 256;

        static readonly string[] Names = { "Gem_Small", "Gem_Medium", "Gem_Large" };

        [MenuItem("Tools/Kaiju/Gems/Set Up Gems")]
        static void Menu() { Run(false); }

        [MenuItem("Tools/Kaiju/Gems/Remake Gem Icons (overwrite)")]
        static void Remake() { Run(true); }

        [MenuItem("Tools/Kaiju/Shop/Testing/Give 20 Gems")]
        static void GiveGems() { GemWallet.Add(20, "testing menu"); Debug.Log("[Shop] Gems: " + GemWallet.Gems); }

        static void Run(bool forceRender)
        {
            var log = new StringBuilder();

            // 1. models and their texture
            var modelPaths = new List<string>();
            foreach (var n in Names)
            {
                string p = FindModelPath(n);
                if (p == null) log.AppendLine("  No model " + n + ".fbx found (looked in " + ModelDir + " first).");
                else modelPaths.Add(p);
            }
            if (modelPaths.Count > 0)
            {
                int fixedCount = ShopArSetup.FixMaterials(modelPaths, log);
                if (fixedCount > 0) log.AppendLine("  Gave a texture to " + fixedCount + " gem model(s).");
            }

            // 2. pictures
            Directory.CreateDirectory(IconDir);
            var sprites = new Sprite[Names.Length];
            for (int i = 0; i < Names.Length; i++)
            {
                string iconPath = IconDir + Names[i] + ".png";
                string modelPath = FindModelPath(Names[i]);
                if (forceRender || !File.Exists(iconPath))
                {
                    string why;
                    if (modelPath == null) log.AppendLine("  " + Names[i] + ": no model, no picture.");
                    else if (Render(modelPath, iconPath, out why)) log.AppendLine("  " + Names[i] + ": rendered to " + iconPath);
                    else log.AppendLine("  " + Names[i] + ": could not render (" + why + ").");
                }
                sprites[i] = AsSprite(iconPath);
            }

            // 3. into the skin and the reveal settings
            var skin = ShopConfig.Current.skin;
            if (skin == null) log.AppendLine("  No ShopSkin in ShopConfig: run Tools > Kaiju > Shop > Set Up Shop, then this again.");
            else
            {
                skin.gemSmall = Keep(skin.gemSmall, sprites[0]);
                skin.gemMedium = Keep(skin.gemMedium, sprites[1]);
                skin.gemLarge = Keep(skin.gemLarge, sprites[2]);
                EditorUtility.SetDirty(skin);
                log.AppendLine("  ShopSkin: small " + Name(skin.gemSmall) + ", medium " + Name(skin.gemMedium) + ", large " + Name(skin.gemLarge));
            }

            var reveal = AssetDatabase.LoadAssetAtPath<RewardRevealSettings>(RevealSettingsPath);
            if (reveal == null) log.AppendLine("  No " + RevealSettingsPath + " (Tools > Kaiju > Rewards > Set Up Reward Reveal makes it). The Gem cards still use the ShopSkin gems.");
            else
            {
                reveal.gemSprite = Keep(reveal.gemSprite, sprites[0]);
                EditorUtility.SetDirty(reveal);
                log.AppendLine("  RewardRevealSettings.gemSprite: " + Name(reveal.gemSprite));
            }

            AssetDatabase.SaveAssets();
            var cfg = ShopConfig.Current;
            log.AppendLine("  Boss Gems (ShopConfig > Gems): Normal " + Range(cfg, BossDifficulty.Normal) + ", Hard " + Range(cfg, BossDifficulty.Hard) + ", Epic " + Range(cfg, BossDifficulty.Epic));
            Debug.Log("[Gems] Set Up Gems done.\n" + log);
        }

        // An empty slot, or one that already holds one of our rendered pictures, gets the new one. Anything else is the user's choice and stays.
        static Sprite Keep(Sprite current, Sprite made)
        {
            if (made == null) return current;
            if (current == null) return made;
            string p = AssetDatabase.GetAssetPath(current);
            return p.StartsWith(IconDir + "Gem_") ? made : current;
        }

        static string Name(Object o) { return o != null ? o.name : "(none)"; }

        static string Range(ShopConfig cfg, BossDifficulty d)
        {
            int min, max;
            cfg.BossGemRange(d, out min, out max);
            return min + "-" + max;
        }

        static string FindModelPath(string name)
        {
            string direct = ModelDir + name + ".fbx";
            if (File.Exists(direct)) return direct;
            foreach (var guid in AssetDatabase.FindAssets(name + " t:Model"))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(p) == name) return p;
            }
            return null;
        }

        static Sprite AsSprite(string path)
        {
            if (!File.Exists(path)) return null;
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null && (imp.textureType != TextureImporterType.Sprite || !imp.alphaIsTransparency))
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = false;
                imp.maxTextureSize = IconSize;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // Renders the model three-quarters from the front and a little above, on a see-through background (same way as Murray's portrait).
        static bool Render(string modelPath, string pngPath, out string why)
        {
            why = null;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (prefab == null) { why = "cannot load " + modelPath; return false; }

            UnityEngine.SceneManagement.Scene scene = default(UnityEngine.SceneManagement.Scene);
            RenderTexture rt = null;
            Camera cam = null;
            GameObject camGo = null, keyGo = null, fillGo = null, model = null;
            var prevActive = RenderTexture.active;
            try
            {
                scene = EditorSceneManager.NewPreviewScene();
                model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                model.transform.position = Vector3.zero;
                model.transform.rotation = Quaternion.Euler(0f, 25f, 0f);

                var rends = model.GetComponentsInChildren<Renderer>();
                if (rends.Length == 0) { why = "the model has no renderers"; return false; }
                Bounds b = rends[0].bounds;
                foreach (var r in rends) b.Encapsulate(r.bounds);
                float radius = Mathf.Max(0.01f, b.extents.magnitude);

                camGo = new GameObject("GemCamera");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camGo, scene);
                cam = camGo.AddComponent<Camera>();
                cam.scene = scene;
                cam.orthographic = true;
                cam.orthographicSize = radius * 1.02f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                cam.nearClipPlane = 0.01f;
                cam.farClipPlane = radius * 10f;
                cam.allowHDR = false;
                cam.allowMSAA = false;
                var dir = Quaternion.Euler(18f, 0f, 0f) * Vector3.back;          // from the front (the models face +Z), slightly above
                camGo.transform.position = b.center - dir * (radius * 4f);
                camGo.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

                keyGo = new GameObject("GemKeyLight");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(keyGo, scene);
                var key = keyGo.AddComponent<Light>();
                key.type = LightType.Directional;
                key.intensity = 1.2f;
                keyGo.transform.rotation = Quaternion.Euler(35f, 150f, 0f);

                fillGo = new GameObject("GemFillLight");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(fillGo, scene);
                var fill = fillGo.AddComponent<Light>();
                fill.type = LightType.Directional;
                fill.intensity = 0.6f;
                fillGo.transform.rotation = Quaternion.Euler(20f, -150f, 0f);

                rt = new RenderTexture(IconSize, IconSize, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;
                cam.Render();

                RenderTexture.active = rt;
                var tex = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, IconSize, IconSize), 0, 0);
                tex.Apply();
                var png = tex.EncodeToPNG();
                Object.DestroyImmediate(tex);

                File.WriteAllBytes(pngPath, png);
                AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceUpdate);
                var imp = AssetImporter.GetAtPath(pngPath) as TextureImporter;
                if (imp != null)
                {
                    imp.textureType = TextureImporterType.Sprite;
                    imp.spriteImportMode = SpriteImportMode.Single;
                    imp.alphaIsTransparency = true;
                    imp.mipmapEnabled = false;
                    imp.maxTextureSize = IconSize;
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
                if (cam != null) cam.targetTexture = null;
                if (rt != null) { rt.Release(); Object.DestroyImmediate(rt); }
                if (model != null) Object.DestroyImmediate(model);
                if (camGo != null) Object.DestroyImmediate(camGo);
                if (keyGo != null) Object.DestroyImmediate(keyGo);
                if (fillGo != null) Object.DestroyImmediate(fillGo);
                if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
            }
        }
    }
}

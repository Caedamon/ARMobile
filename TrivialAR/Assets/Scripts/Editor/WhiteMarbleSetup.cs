#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

// Put in Assets/Scripts/Editor/
// Menu: Tools > Kaiju > Art > Set Up White Marble Material
// Finds the white-marble texture set (unzipped into Assets/Art/Materials/white-marble-unity),
// fixes its import settings for mobile and creates/updates a URP Lit material "WhiteMarble" next to it.
// Safe to run twice: textures are only reimported when a setting actually changes, and an existing
// material keeps its colour/tiling/smoothness tweaks; only its texture slots and keywords are refreshed.
// The height map is left out of the material on purpose (parallax costs too much on mobile).
// The preview jpg is not touched.
namespace KaijuTools
{
    public static class WhiteMarbleSetup
    {
        const string Tag = "[WhiteMarble]";
        const string DefaultFolder = "Assets/Art/Materials/white-marble-unity";
        const string MaterialName = "WhiteMarble";
        const int AndroidMaxSize = 1024;

        enum Kind { Colour, Linear, Normal }

        [MenuItem("Tools/Kaiju/Art/Set Up White Marble Material")]
        public static void Run()
        {
            string folder = FindFolder();
            if (folder == null)
            {
                Debug.LogError($"{Tag} Could not find white-marble_albedo.png. Unzip the texture set into {DefaultFolder} first.");
                return;
            }

            string albedoPath = folder + "/white-marble_albedo.png";
            string aoPath = folder + "/white-marble_ao.png";
            string heightPath = folder + "/white-marble_height.png";
            string metallicPath = folder + "/white-marble_metallic.psd";
            string normalPath = folder + "/white-marble_normal-ogl.png";

            int changed = 0;
            if (Configure(albedoPath, Kind.Colour, false, TextureImporterFormat.ASTC_6x6)) changed++;
            if (Configure(metallicPath, Kind.Linear, true, TextureImporterFormat.ASTC_6x6)) changed++;   // smoothness lives in alpha
            if (Configure(normalPath, Kind.Normal, false, TextureImporterFormat.ASTC_4x4)) changed++;   // 4x4 keeps the veins crisp
            if (Configure(aoPath, Kind.Linear, false, TextureImporterFormat.ASTC_6x6)) changed++;
            if (Configure(heightPath, Kind.Linear, false, TextureImporterFormat.ASTC_6x6)) changed++;   // not used by the material, but correct if you ever want it

            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
            var metallic = AssetDatabase.LoadAssetAtPath<Texture2D>(metallicPath);
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
            var ao = AssetDatabase.LoadAssetAtPath<Texture2D>(aoPath);
            if (albedo == null || metallic == null || normal == null || ao == null)
            {
                Debug.LogError($"{Tag} One or more textures are missing in {folder} (need albedo, metallic.psd, normal-ogl, ao).");
                return;
            }

            string matPath = folder + "/" + MaterialName + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            bool created = false;
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) { Debug.LogError($"{Tag} URP Lit shader not found."); return; }
                mat = new Material(shader) { name = MaterialName };
                mat.SetColor("_BaseColor", Color.white);
                mat.SetFloat("_Smoothness", 1f);        // with a metallic map this scales the map's alpha
                mat.SetFloat("_BumpScale", 1f);
                mat.SetFloat("_OcclusionStrength", 1f);
                AssetDatabase.CreateAsset(mat, matPath);
                created = true;
            }

            mat.SetTexture("_BaseMap", albedo);
            mat.SetTexture("_MetallicGlossMap", metallic);
            mat.SetTexture("_BumpMap", normal);
            mat.SetTexture("_OcclusionMap", ao);
            mat.SetTexture("_ParallaxMap", null);
            mat.SetFloat("_WorkflowMode", 1f);              // Metallic
            mat.SetFloat("_SmoothnessTextureChannel", 0f);  // Metallic Alpha

            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.EnableKeyword("_NORMALMAP");
            mat.EnableKeyword("_OCCLUSIONMAP");
            mat.DisableKeyword("_PARALLAXMAP");
            mat.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            mat.DisableKeyword("_SPECULAR_SETUP");

            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            EditorGUIUtility.PingObject(mat);
            Debug.Log($"{Tag} Done. {changed} texture(s) reimported, material {(created ? "created" : "updated")} at {matPath}.");
        }

        static string FindFolder()
        {
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(DefaultFolder + "/white-marble_albedo.png") != null) return DefaultFolder;
            foreach (var guid in AssetDatabase.FindAssets("white-marble_albedo t:Texture2D"))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (p.EndsWith("/white-marble_albedo.png")) return System.IO.Path.GetDirectoryName(p).Replace('\\', '/');
            }
            return null;
        }

        // Returns true if the texture was reimported.
        static bool Configure(string path, Kind kind, bool alphaIsData, TextureImporterFormat androidFormat)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) { Debug.LogWarning($"{Tag} Not found or not a texture: {path}"); return false; }

            bool dirty = false;
            var type = kind == Kind.Normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            bool srgb = kind == Kind.Colour;
            if (imp.textureType != type) { imp.textureType = type; dirty = true; }
            if (kind != Kind.Normal && imp.sRGBTexture != srgb) { imp.sRGBTexture = srgb; dirty = true; }
            if (imp.mipmapEnabled != true) { imp.mipmapEnabled = true; dirty = true; }
            if (imp.wrapMode != TextureWrapMode.Repeat) { imp.wrapMode = TextureWrapMode.Repeat; dirty = true; }
            if (alphaIsData)
            {
                if (imp.alphaSource != TextureImporterAlphaSource.FromInput) { imp.alphaSource = TextureImporterAlphaSource.FromInput; dirty = true; }
                if (imp.alphaIsTransparency) { imp.alphaIsTransparency = false; dirty = true; }
            }

            var android = imp.GetPlatformTextureSettings("Android");
            if (!android.overridden || android.maxTextureSize != AndroidMaxSize || android.format != androidFormat)
            {
                android.overridden = true;
                android.maxTextureSize = AndroidMaxSize;
                android.format = androidFormat;
                imp.SetPlatformTextureSettings(android);
                dirty = true;
            }

            if (dirty) imp.SaveAndReimport();
            return dirty;
        }
    }
}
#endif

// File: Assets/Scripts/Editor/QualitySetup.cs
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Weaponary;

namespace KaijuTools
{
    /// <summary>
    /// Tools > Kaiju > Weapons > Set Up Weapon Quality: makes the WeaponQualityConfig asset (Assets/Resources, so builds find it) and the two reusable
    /// aura prefabs (Magical = blue, Legendary = gold) with their material, and plugs them into the config. Things that already exist or that you have
    /// already changed (a prefab you assigned, a number you edited) are left alone, so it is safe to run again.
    /// </summary>
    public static class QualitySetup
    {
        const string ConfigPath = "Assets/Resources/WeaponQualityConfig.asset";
        const string Dir = "Assets/Prefabs/Quality";

        /// <summary>Makes the two effect prefabs again (same files, so the config keeps pointing at them) and switches the Console messages on.</summary>
        [MenuItem("Tools/Kaiju/Weapons/Rebuild Weapon Quality Effects")]
        public static void Rebuild()
        {
            Run(true);
        }

        [MenuItem("Tools/Kaiju/Weapons/Set Up Weapon Quality")]
        public static void Run() { Run(false); }

        static void Run(bool rebuild)
        {
            var log = new StringBuilder();
            Directory.CreateDirectory("Assets/Resources");
            Directory.CreateDirectory(Dir);
            AssetDatabase.Refresh();

            var cfg = AssetDatabase.LoadAssetAtPath<WeaponQualityConfig>(ConfigPath);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<WeaponQualityConfig>();
                AssetDatabase.CreateAsset(cfg, ConfigPath);
                log.AppendLine("  Created " + ConfigPath);
            }
            if (cfg.tiers == null || cfg.tiers.Length != 4) cfg.tiers = WeaponQualityConfig.DefaultTiers();

            var tex = MakeSoftDot();
            if (rebuild) AssetDatabase.DeleteAsset(Dir + "/QualityGlow.mat");      // made again below, in case the old one was wrong
            var mat = MakeMaterial("QualityGlow", tex);

            if (rebuild || cfg.tiers[(int)WeaponQuality.Magical].auraPrefab == null)
            {
                cfg.tiers[(int)WeaponQuality.Magical].auraPrefab = MakeAura("Aura_Magical", false, mat, rebuild);
                log.AppendLine("  Aura_Magical " + (rebuild ? "rebuilt" : "assigned to Magical") + ".");
            }
            if (rebuild || cfg.tiers[(int)WeaponQuality.Legendary].auraPrefab == null)
            {
                cfg.tiers[(int)WeaponQuality.Legendary].auraPrefab = MakeAura("Aura_Legendary", true, mat, rebuild);
                log.AppendLine("  Aura_Legendary " + (rebuild ? "rebuilt" : "assigned to Legendary") + ".");
            }
            if (rebuild)
            {
                cfg.effectsEnabled = true;
                cfg.debugLogs = true;      // the Console now tells you for each piece that spawns what quality it has and whether its effect was made
                log.AppendLine("  Effects on, Debug Logs on (untick Debug Logs in the config when you no longer need them).");
            }

            EditorUtility.SetDirty(cfg);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Quality] Weapon quality is set up. Change chances, damage / defence multipliers, colours and effects in " + ConfigPath + ".\n" + log);
        }

        // ------------------------------------------------------------------ texture and material
        static Texture2D MakeSoftDot()
        {
            string path = Dir + "/SoftDot.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;

            const int n = 64;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    float a = d * d * (3f - 2f * d);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);

            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = false;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material MakeMaterial(string name, Texture2D tex)
        {
            string path = Dir + "/" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            bool urp = sh != null;
            if (sh == null) sh = Shader.Find("Sprites/Default");
            var mat = new Material(sh) { name = name };
            if (urp)
            {
                // transparent, additive (the light adds up, like a glow)
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 2f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.One);
                mat.SetFloat("_DstBlend", (float)BlendMode.One);
                mat.SetFloat("_ZWrite", 0f);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Transparent;
                mat.SetColor("_BaseColor", Color.white);
                mat.SetTexture("_BaseMap", tex);
            }
            else
            {
                mat.mainTexture = tex;
            }
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        // ------------------------------------------------------------------ the effect prefabs
        // Written for a weapon about one unit long: QualityAura resizes them to the weapon they are put on.
        static GameObject MakeAura(string name, bool legendary, Material mat, bool overwrite)
        {
            string path = Dir + "/" + name + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null && !overwrite) return existing;

            var root = new GameObject(name);
            try
            {
                root.AddComponent<QualityAura>();
                if (!legendary)
                {
                    // a few blue sparks drifting up, in a faint blue haze
                    AddSystem(root.transform, "Sparkles", mat, 14f, 1.0f, 1.6f, 0.10f, 0.18f, 0.25f,
                              new Color(0.35f, 0.70f, 1.00f), new Color(0.65f, 0.90f, 1.00f), 1.00f, 60);
                    AddSystem(root.transform, "Haze", mat, 3f, 1.4f, 2.0f, 0.80f, 1.20f, 0.03f,
                              new Color(0.25f, 0.55f, 1.00f), new Color(0.35f, 0.65f, 1.00f), 0.30f, 12);
                }
                else
                {
                    // gold sparks, rising embers and a warm glow
                    AddSystem(root.transform, "Sparkles", mat, 26f, 1.0f, 1.7f, 0.12f, 0.22f, 0.35f,
                              new Color(1.00f, 0.82f, 0.25f), new Color(1.00f, 0.95f, 0.60f), 1.00f, 90);
                    AddSystem(root.transform, "Embers", mat, 14f, 1.2f, 2.0f, 0.08f, 0.14f, 0.55f,
                              new Color(1.00f, 0.50f, 0.10f), new Color(1.00f, 0.70f, 0.20f), 1.00f, 60);
                    AddSystem(root.transform, "Glow", mat, 4f, 1.4f, 2.0f, 1.00f, 1.50f, 0.03f,
                              new Color(1.00f, 0.75f, 0.20f), new Color(1.00f, 0.85f, 0.35f), 0.40f, 14);
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { Object.DestroyImmediate(root); }
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        static void AddSystem(Transform parent, string name, Material mat, float rate, float lifeMin, float lifeMax, float sizeMin, float sizeMax,
                              float rise, Color c0, Color c1, float alpha, int maxParticles)
        {
            var go = new GameObject(name, typeof(ParticleSystem));
            go.transform.SetParent(parent, false);
            var ps = go.GetComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 1f;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startColor = new ParticleSystem.MinMaxGradient(c0, c1);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = maxParticles;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = rate;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = Vector3.one;

            var color = ps.colorOverLifetime;
            color.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(alpha, 0.25f), new GradientAlphaKey(0f, 1f) });
            color.color = new ParticleSystem.MinMaxGradient(g);

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.2f)));

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(0f);
            vel.y = new ParticleSystem.MinMaxCurve(rise);
            vel.z = new ParticleSystem.MinMaxCurve(0f);

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }
}

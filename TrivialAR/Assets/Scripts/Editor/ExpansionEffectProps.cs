// File: Assets/Scripts/Editor/ExpansionEffectProps.cs
#if UNITY_EDITOR
using System.Collections.Generic;
using Fighters;
using UnityEditor;
using UnityEngine;

// Tools > Kaiju > Expansion > Build Effect Props
//   Makes the small prefabs that expansion skills show on the fighter, and the Engineer's turret (Assets/Prefabs/Expansion/Props). Only missing ones are made,
//   so a prop you adjusted by hand (position, size, motion) is never touched. Delete a prop prefab and run this again to rebuild it.
//   Tools > Kaiju > Skills > Create Skills runs this first, so you do not normally need it on its own.
namespace KaijuTools
{
    public static class ExpansionEffectProps
    {
        const string Folder = "Assets/Prefabs/Expansion/Props";
        const string Farmers = "Assets/Art/Characters/New-Additions/Farmers";
        const string FarmerModel = Farmers + "/Male_Farmer.fbx";
        const string FarmerMaterial = Farmers + "/Materials/Male_Farmer_Player.mat";   // the produce uses the same texture (farmer_texture_A)
        const string Brute = "Assets/Art/Characters/New-Additions/Brute";
        const string Cleric = "Assets/Art/Characters/New-Additions/Cleric";
        const string Engineer = "Assets/Art/Characters/New-Additions/Engineer";

        sealed class Spec
        {
            public string name, material, sizeFrom; public string[] parts;
            public float size;   // largest side of the whole prop, as a share of the character's height
            // Ground: stands on the floor (its lowest point at the root) instead of floating over the head, 'side' character heights
            // to the right of the root, and does not spin or bob. For banners, zone models and summons (a turret).
            public bool ground; public float side;
        }

        static readonly Spec[] Specs =
        {
            new Spec { name = "Farmer_HeartyMeal", parts = new[] { Farmers + "/carrot.fbx", Farmers + "/lettuce.fbx" }, material = FarmerMaterial, sizeFrom = FarmerModel, size = 0.40f },
            new Spec { name = "Farmer_Rations", parts = new[] { Farmers + "/carrot.fbx" }, material = FarmerMaterial, sizeFrom = FarmerModel, size = 0.28f },
            // Orc Brute: Banner of Conquest (planted next to the Brute while the bonus lasts)
            new Spec { name = "OrcBrute_Banner", parts = new[] { Brute + "/Orc_Banner.fbx" }, material = Brute + "/Materials/OrcBrute_Player.mat", sizeFrom = Brute + "/OrcBrute.fbx", size = 0.85f, ground = true, side = 0.45f },
            // Cleric: Consecration (the font stands in the holy area, which follows the Cleric)
            new Spec { name = "Cleric_Font", parts = new[] { Cleric + "/Cleric_Font.fbx" }, material = Cleric + "/Materials/Cleric_Player.mat", sizeFrom = Cleric + "/Cleric.fbx", size = 0.45f, ground = true, side = 0.5f },
            // Engineer: Deploy Turret (the summon itself; CombatSummon places it next to the Engineer)
            new Spec { name = "Engineer_Turret", parts = new[] { Engineer + "/turret_base.fbx" }, material = Engineer + "/Materials/Engineer_Player.mat", sizeFrom = Engineer + "/Engineer.fbx", size = 0.5f, ground = true, side = 0f },
        };

        [MenuItem("Tools/Kaiju/Expansion/Build Effect Props")]
        public static void BuildMenu()
        {
            var report = new List<string>();
            foreach (var s in Specs) Get(s.name, report);
            Debug.Log("[Expansion] Effect props:\n" + (report.Count > 0 ? string.Join("\n", report) : "all present, nothing changed."));
        }

        /// <summary>The prop prefab with this name; built first when it does not exist yet. Null (with a reason in 'report') when its models are missing.</summary>
        public static GameObject Get(string name, List<string> report = null)
        {
            string path = Folder + "/" + name + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;

            Spec spec = null;
            foreach (var s in Specs) if (s.name == name) spec = s;
            if (spec == null) { Note(report, "No effect prop called '" + name + "' is known to the tool."); return null; }

            var models = new List<GameObject>();
            foreach (var p in spec.parts)
            {
                var m = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (m == null) { Note(report, name + ": model missing at " + p + " (not built)."); return null; }
                models.Add(m);
            }

            EnsureFolder(Folder);
            float charHeight = MeasureHeight(spec.sizeFrom, 2f);

            var root = new GameObject(name);
            var holder = new GameObject("Model");
            holder.transform.SetParent(root.transform, false);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(spec.material);

            // The parts side by side, centred on the root.
            float spacing = 0f;
            var made = new List<GameObject>();
            foreach (var m in models)
            {
                var go = (GameObject)Object.Instantiate(m);
                go.name = m.name;
                go.transform.SetParent(holder.transform, false);
                foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                foreach (var a in go.GetComponentsInChildren<Animator>()) Object.DestroyImmediate(a);
                if (mat != null) foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterials = Fill(r.sharedMaterials.Length, mat);
                made.Add(go);
                spacing = Mathf.Max(spacing, MeasureBounds(go).size.x);
            }
            for (int i = 0; i < made.Count; i++)
                made[i].transform.localPosition = new Vector3((i - (made.Count - 1) * 0.5f) * spacing * 1.1f, 0f, 0f);

            // Scale to the wanted size and centre the model on the root, so it turns around its middle.
            var b = MeasureBounds(holder);
            float largest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            float scale = largest > 1e-5f ? charHeight * spec.size / largest : 1f;
            holder.transform.localScale = Vector3.one * scale;
            b = MeasureBounds(holder);
            if (spec.ground)
            {
                // On the floor beside the fighter. The offset is on the model, so it also holds where the root is put at the fighter's feet (zones, summons).
                holder.transform.localPosition = new Vector3(-b.center.x + charHeight * spec.side, -b.min.y, -b.center.z);
                root.transform.localPosition = Vector3.zero;
            }
            else
            {
                holder.transform.localPosition = -b.center;
                // Above the head (in the fighter's own units: AddProp parents it to the fighter and keeps this position).
                root.transform.localPosition = new Vector3(0f, charHeight * 1.15f + b.size.y * 0.5f, 0f);
                root.AddComponent<EffectPropMotion>();
            }

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            Note(report, name + ": built at " + path + (mat == null ? " (material " + spec.material + " not found: it keeps the model's own material)" : "") + ".");
            return prefab;
        }

        static Material[] Fill(int n, Material m)
        {
            var a = new Material[Mathf.Max(1, n)];
            for (int i = 0; i < a.Length; i++) a[i] = m;
            return a;
        }

        // The height of a model (top of its meshes above its origin), or 'fallback' when it cannot be read.
        static float MeasureHeight(string modelPath, float fallback)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null) return fallback;
            var go = (GameObject)Object.Instantiate(model);
            try
            {
                go.transform.position = Vector3.zero; go.transform.rotation = Quaternion.identity; go.transform.localScale = Vector3.one;
                var b = MeasureBounds(go);
                return b.size.y > 1e-4f ? b.max.y : fallback;
            }
            finally { Object.DestroyImmediate(go); }
        }

        // Bounds of every mesh under 'go', in the space of go's parent (or world space when it has none).
        static Bounds MeasureBounds(GameObject go)
        {
            var space = go.transform.parent;
            bool any = false;
            var result = new Bounds();
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                Mesh mesh = null;
                var mf = r.GetComponent<MeshFilter>();
                if (mf != null) mesh = mf.sharedMesh;
                var smr = r as SkinnedMeshRenderer;
                if (smr != null) mesh = smr.sharedMesh;
                if (mesh == null) continue;
                var lb = mesh.bounds;
                Vector3 c = lb.center, e = lb.extents;
                for (int i = 0; i < 8; i++)
                {
                    var corner = c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
                    var w = r.transform.TransformPoint(corner);
                    var p = space != null ? space.InverseTransformPoint(w) : w;
                    if (!any) { result = new Bounds(p, Vector3.zero); any = true; } else result.Encapsulate(p);
                }
            }
            return result;
        }

        static void Note(List<string> report, string line)
        {
            if (report != null) report.Add(line); else Debug.LogWarning("[Expansion] " + line);
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int i = path.LastIndexOf('/');
            EnsureFolder(path.Substring(0, i));
            AssetDatabase.CreateFolder(path.Substring(0, i), path.Substring(i + 1));
        }
    }
}
#endif

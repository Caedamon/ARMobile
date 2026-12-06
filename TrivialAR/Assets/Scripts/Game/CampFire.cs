using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game
{
    /// <summary>
    /// A small low-poly fire on the camp's campfire logs (RosterStage), in the KayKit look: five faceted flame tongues (a tall yellow-orange
    /// one in the middle, smaller orange-red ones round it) that lean, sway and flicker each on their own, a few embers drifting up, and a
    /// gentle warm light. Built in code (a little six-sided flame mesh, copies of the stage material) so it needs no art and shows in an
    /// Android build. Silent, nothing to tap.
    /// </summary>
    public sealed class CampFire : MonoBehaviour
    {
        // a tongue: where it stands on the logs (angle, and distance as a part of the fire's radius), how tall and wide, how far it leans out
        struct Tongue { public float angle, dist, height, width, lean; public Color colour; }

        static readonly Tongue[] Tongues =
        {
            new Tongue { angle =   0f, dist = 0.00f, height = 1.45f, width = 0.62f, lean = 0f,  colour = new Color(1.00f, 0.62f, 0.12f) },   // middle
            new Tongue { angle =  20f, dist = 0.42f, height = 0.95f, width = 0.42f, lean = 12f, colour = new Color(0.95f, 0.30f, 0.06f) },
            new Tongue { angle = 140f, dist = 0.40f, height = 1.10f, width = 0.46f, lean = 10f, colour = new Color(1.00f, 0.42f, 0.08f) },
            new Tongue { angle = 255f, dist = 0.44f, height = 0.80f, width = 0.38f, lean = 14f, colour = new Color(0.92f, 0.26f, 0.05f) },
            new Tongue { angle =  80f, dist = 0.15f, height = 0.85f, width = 0.34f, lean = 6f,  colour = new Color(1.00f, 0.86f, 0.38f) },   // bright core
        };

        const float EmissionStrength = 0.55f;   // how much the flames glow (above ~1 the scene's bloom turns them into a sun)
        const float LightStrength = 0.45f;      // the warm light on the logs and the hero
        const int EmberCount = 4;

        static Mesh _flameMesh;

        sealed class Live { public Transform t; public Tongue def; public float seed; }
        sealed class Ember { public Transform t; public float age, life, drift; public Vector3 start; }

        readonly List<Live> _tongues = new List<Live>();
        readonly List<Ember> _embers = new List<Ember>();
        float _size;
        Light _light;
        float _seed;

        /// <summary>A fire sitting on these logs (bounds in the stage's own space).</summary>
        public static CampFire Build(Transform stage, Bounds logs)
        {
            var go = new GameObject("CampFire");
            go.transform.SetParent(stage, false);
            go.transform.localPosition = new Vector3(logs.center.x, logs.min.y + logs.size.y * 0.35f, logs.center.z);
            var fire = go.AddComponent<CampFire>();
            fire.Make(Mathf.Max(0.005f, Mathf.Min(logs.size.x, logs.size.z) * 0.45f));
            return fire;
        }

        void Make(float size)
        {
            _size = size;
            _seed = Random.value * 100f;
            var mesh = FlameMesh();

            for (int i = 0; i < Tongues.Length; i++)
            {
                var d = Tongues[i];
                var t = NewPart("Flame" + i, mesh, d.colour, EmissionStrength);
                float a = d.angle * Mathf.Deg2Rad;
                t.localPosition = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * (d.dist * size * 0.5f);
                t.localScale = new Vector3(d.width, d.height, d.width) * size;
                _tongues.Add(new Live { t = t, def = d, seed = _seed + i * 7.3f });
            }

            for (int i = 0; i < EmberCount; i++)
            {
                var e = new Ember { t = NewPart("Ember" + i, mesh, new Color(1f, 0.55f, 0.15f), 1.0f) };
                Respawn(e, Random.value);
                _embers.Add(e);
            }

            var lightGo = new GameObject("FireLight");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = new Vector3(0f, size * 1.2f, 0f);
            _light = lightGo.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.color = new Color(1f, 0.6f, 0.25f, 1f);
            _light.shadows = LightShadows.None;
            _light.range = size * 5f * Mathf.Max(0.0001f, transform.lossyScale.x);   // range is in world units
            _light.intensity = LightStrength;
        }

        Transform NewPart(string name, Mesh mesh, Color colour, float glow)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var rend = go.AddComponent<MeshRenderer>();
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
            var mat = StageMaterials.Make(colour);
            if (mat != null)
            {
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", colour * glow);
                }
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0f);
                rend.sharedMaterial = mat;
            }
            return go.transform;
        }

        // A faceted flame, 1 tall and 1 wide: a six-sided bulb that narrows to a point, the tip a little off-centre, flat-shaded. Made once, shared.
        static Mesh FlameMesh()
        {
            if (_flameMesh != null) return _flameMesh;
            const int sides = 6;
            float[] ringY = { 0f, 0.22f, 0.55f, 1f };
            float[] ringR = { 0.32f, 0.5f, 0.3f, 0f };
            float[] ringX = { 0f, 0f, 0.04f, 0.10f };   // the upper part bends a little, like a licking flame
            var rings = new Vector3[ringY.Length, sides];
            for (int r = 0; r < ringY.Length; r++)
                for (int k = 0; k < sides; k++)
                {
                    float a = (k + (r % 2) * 0.5f) * Mathf.PI * 2f / sides;   // every other ring turned half a facet: a crisper low-poly look
                    rings[r, k] = new Vector3(ringX[r] + Mathf.Cos(a) * ringR[r], ringY[r], Mathf.Sin(a) * ringR[r]);
                }

            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int k = 0; k < sides; k++)
            {
                int n = (k + 1) % sides;
                AddTri(verts, tris, Vector3.zero, rings[0, k], rings[0, n]);   // the base
                for (int r = 0; r < ringY.Length - 1; r++)
                {
                    AddTri(verts, tris, rings[r, k], rings[r + 1, k], rings[r + 1, n]);
                    AddTri(verts, tris, rings[r, k], rings[r + 1, n], rings[r, n]);
                }
            }
            _flameMesh = new Mesh { name = "CampFlame" };
            _flameMesh.SetVertices(verts);
            _flameMesh.SetTriangles(tris, 0);
            _flameMesh.RecalculateNormals();
            _flameMesh.RecalculateBounds();
            return _flameMesh;
        }

        // its own three vertices per face: flat shading
        static void AddTri(List<Vector3> verts, List<int> tris, Vector3 a, Vector3 b, Vector3 c)
        {
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
        }

        void Respawn(Ember e, float startAge)
        {
            e.life = Random.Range(0.8f, 1.4f);
            e.age = startAge * e.life;
            e.drift = Random.Range(-1f, 1f);
            e.start = new Vector3(Random.Range(-0.25f, 0.25f), 0.6f, Random.Range(-0.25f, 0.25f)) * _size;
        }

        void Update()
        {
            float t = Time.time;
            foreach (var f in _tongues)
            {
                if (f.t == null) continue;
                // each tongue stretches, narrows, leans and turns on its own: no two move together, nothing bounces as a whole
                float n1 = Mathf.PerlinNoise(t * 3.1f, f.seed);
                float n2 = Mathf.PerlinNoise(f.seed, t * 2.3f);
                float n3 = Mathf.PerlinNoise(t * 1.7f + 50f, f.seed + 20f);
                float h = f.def.height * (0.82f + 0.30f * n1);
                float w = f.def.width * (1.06f - 0.14f * n1);
                f.t.localScale = new Vector3(w, h, w) * _size;
                float a = f.def.angle * Mathf.Deg2Rad;
                Vector3 outward = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                float lean = f.def.lean + (n2 - 0.5f) * 16f;
                f.t.localRotation = Quaternion.AngleAxis(lean, Vector3.Cross(Vector3.up, outward)) * Quaternion.Euler(0f, f.def.angle + (n3 - 0.5f) * 60f, 0f);
            }

            float dt = Time.deltaTime;
            foreach (var e in _embers)
            {
                if (e.t == null) continue;
                e.age += dt;
                if (e.age >= e.life) Respawn(e, 0f);
                float k = e.age / e.life;   // 0..1
                e.t.localPosition = e.start + new Vector3(Mathf.Sin(k * 6f + e.drift * 3f) * 0.15f * _size, k * 1.8f * _size, e.drift * k * 0.2f * _size);
                float sz = _size * 0.07f * (1f - k);
                e.t.localScale = new Vector3(sz, sz * 1.4f, sz);
            }

            if (_light != null) _light.intensity = LightStrength * (0.85f + 0.3f * Mathf.PerlinNoise(t * 6f, _seed + 20f));
        }
    }
}

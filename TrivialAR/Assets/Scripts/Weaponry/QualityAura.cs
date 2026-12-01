// File: Assets/Scripts/Weaponry/QualityAura.cs
using System.Collections.Generic;
using UnityEngine;

namespace Weaponary
{
    /// <summary>
    /// The glow / sparkle around a Magical or Legendary weapon. Sits on the root of a reusable effect prefab (made by Tools > Kaiju > Weapons >
    /// Set Up Weapon Quality, listed per tier in the WeaponQualityConfig). The prefab is written for a weapon about one unit long: Attach measures
    /// the weapon it is put on and resizes the effect to it, and a given intensity makes it stronger on the floor than in a hand.
    /// Effects are pooled: Detach hands one back (stopped and cleared) instead of destroying it.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class QualityAura : MonoBehaviour
    {
        // the pool: one stack of idle effects per prefab
        static readonly Dictionary<GameObject, Stack<QualityAura>> Idle = new Dictionary<GameObject, Stack<QualityAura>>();
        static Transform _poolRoot;
        static bool _quitting;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Idle.Clear();
            _poolRoot = null;
            _quitting = false;
            Application.quitting -= OnQuit;
            Application.quitting += OnQuit;
        }

        static void OnQuit() { _quitting = true; }

        ParticleSystem[] _systems;
        ParticleSystem.MinMaxCurve[] _baseSize, _baseSpeed, _baseRate, _baseVelY;
        GameObject _prefab;
        bool _captured;

        // ------------------------------------------------------------------ use
        /// <summary>
        /// Puts the effect of this quality on a weapon model. Null when the quality has no effect (Low, Normal), effects are off, or no prefab is set.
        /// </summary>
        public static QualityAura Attach(Transform model, WeaponQuality quality, bool onGround)
        {
            if (model == null || _quitting) return null;
            var cfg = WeaponQualityConfig.Current;
            if (!cfg.effectsEnabled) return null;
            var tier = cfg.Get(quality);
            float intensity = onGround ? tier.groundIntensity : tier.wieldedIntensity;
            if (tier.auraPrefab == null || intensity <= 0.001f)
            {
                if (cfg.debugLogs && quality != WeaponQuality.Normal && quality != WeaponQuality.Low)
                    Debug.Log("[Quality] no effect for " + model.name + " (" + quality + "): " + (tier.auraPrefab == null ? "this tier has no Aura Prefab" : "intensity is 0"));
                return null;
            }

            QualityAura aura = Take(tier.auraPrefab);
            if (aura == null) return null;

            var t = aura.transform;
            t.SetParent(model, false);
            Bounds local = LocalBounds(model);
            t.localPosition = local.center;
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one;
            if (model.gameObject.layer != aura.gameObject.layer) SetLayer(t, model.gameObject.layer);

            aura.gameObject.SetActive(true);
            aura.Fit(local.size, intensity);
            aura.Restart();
            if (cfg.debugLogs)
                Debug.Log("[Quality] " + quality + " effect on " + model.name + (onGround ? " (floor)" : " (held)") + ": weapon size " + local.size.ToString("F3")
                          + ", " + aura._systems.Length + " particle systems, intensity " + intensity.ToString("0.00"));
            return aura;
        }

        /// <summary>Hands the effect back to the pool (stopped and cleared). Safe to call with null or an effect that is already gone.</summary>
        public static void Detach(QualityAura aura)
        {
            if (aura == null) return;                      // destroyed together with its weapon: nothing to do
            if (_quitting || !Application.isPlaying) return;

            aura.Stop();
            Stack<QualityAura> stack;
            if (aura._prefab == null) { Destroy(aura.gameObject); return; }
            if (!Idle.TryGetValue(aura._prefab, out stack)) { stack = new Stack<QualityAura>(); Idle[aura._prefab] = stack; }
            aura.transform.SetParent(PoolRoot(), false);
            aura.gameObject.SetActive(false);
            stack.Push(aura);
        }

        // ------------------------------------------------------------------ pool
        static Transform PoolRoot()
        {
            if (_poolRoot == null)
            {
                var go = new GameObject("QualityAuraPool");
                go.SetActive(true);
                DontDestroyOnLoad(go);
                _poolRoot = go.transform;
            }
            return _poolRoot;
        }

        static QualityAura Take(GameObject prefab)
        {
            Stack<QualityAura> stack;
            if (Idle.TryGetValue(prefab, out stack))
                while (stack.Count > 0)
                {
                    var a = stack.Pop();
                    if (a != null) return a;                // a destroyed one (its scene went away) is skipped
                }

            var go = Instantiate(prefab);
            go.name = prefab.name;
            var aura = go.GetComponent<QualityAura>();
            if (aura == null) aura = go.AddComponent<QualityAura>();
            aura._prefab = prefab;
            aura.Capture();
            return aura;
        }

        // ------------------------------------------------------------------ the effect itself
        void Capture()
        {
            if (_captured) return;
            _captured = true;
            _systems = GetComponentsInChildren<ParticleSystem>(true);
            int n = _systems.Length;
            _baseSize = new ParticleSystem.MinMaxCurve[n]; _baseSpeed = new ParticleSystem.MinMaxCurve[n];
            _baseRate = new ParticleSystem.MinMaxCurve[n]; _baseVelY = new ParticleSystem.MinMaxCurve[n];
            for (int i = 0; i < n; i++)
            {
                var ps = _systems[i];
                var main = ps.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.playOnAwake = false;
                _baseSize[i] = main.startSize;
                _baseSpeed[i] = main.startSpeed;
                _baseRate[i] = ps.emission.rateOverTime;
                _baseVelY[i] = ps.velocityOverLifetime.y;
            }
        }

        // a curve (constant, two constants or curve) made k times bigger
        static ParticleSystem.MinMaxCurve Scale(ParticleSystem.MinMaxCurve c, float k)
        {
            switch (c.mode)
            {
                case ParticleSystemCurveMode.Constant:     c.constant *= k; break;
                case ParticleSystemCurveMode.TwoConstants: c.constantMin *= k; c.constantMax *= k; break;
                default:                                   c.curveMultiplier *= k; break;
            }
            return c;
        }

        // Size the effect to the weapon (the prefab is written for one unit) and set how strong it is.
        void Fit(Vector3 weaponSize, float intensity)
        {
            Capture();
            float strength = Mathf.Max(0.1f, WeaponQualityConfig.Current.effectStrength);
            float longest = Mathf.Max(0.0001f, Mathf.Max(weaponSize.x, Mathf.Max(weaponSize.y, weaponSize.z)));
            Vector3 box = weaponSize;
            // a thin weapon still needs a little volume to glow around
            float minSide = longest * 0.12f;
            box.x = Mathf.Max(box.x, minSide); box.y = Mathf.Max(box.y, minSide); box.z = Mathf.Max(box.z, minSide);

            for (int i = 0; i < _systems.Length; i++)
            {
                var ps = _systems[i];
                if (ps == null) continue;
                var main = ps.main;
                main.startSize = Scale(_baseSize[i], longest * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(intensity)) * Mathf.Sqrt(strength));
                main.startSpeed = Scale(_baseSpeed[i], longest);

                var emission = ps.emission;
                emission.rateOverTime = Scale(_baseRate[i], intensity * strength);

                var shape = ps.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = box;
                shape.position = Vector3.zero;

                var vel = ps.velocityOverLifetime;
                if (vel.enabled) vel.y = Scale(_baseVelY[i], longest);
            }
        }

        void Restart()
        {
            for (int i = 0; i < _systems.Length; i++)
            {
                if (_systems[i] == null) continue;
                _systems[i].Clear(true);
                _systems[i].Play(true);
            }
        }

        void Stop()
        {
            if (_systems == null) return;
            for (int i = 0; i < _systems.Length; i++)
            {
                if (_systems[i] == null) continue;
                _systems[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        // ------------------------------------------------------------------ helpers
        // The renderers of a model, measured in the model's own space (position and size).
        static Bounds LocalBounds(Transform model)
        {
            var renderers = model.GetComponentsInChildren<Renderer>(false);
            bool any = false;
            Bounds result = new Bounds(Vector3.zero, Vector3.one * 0.5f);
            for (int r = 0; r < renderers.Length; r++)
            {
                var rend = renderers[r];
                if (rend == null || rend is ParticleSystemRenderer || rend is TrailRenderer || rend is LineRenderer) continue;
                // the model's own mesh gives a tight box even when the model is turned; anything else falls back to the renderer's box
                var mf = rend.GetComponent<MeshFilter>();
                Bounds b = (mf != null && mf.sharedMesh != null) ? mf.sharedMesh.bounds : rend.bounds;
                Transform space = (mf != null && mf.sharedMesh != null) ? mf.transform : null;
                Vector3 c = b.center, e = b.extents;
                for (int k = 0; k < 8; k++)
                {
                    Vector3 corner = c + new Vector3((k & 1) == 0 ? -e.x : e.x, (k & 2) == 0 ? -e.y : e.y, (k & 4) == 0 ? -e.z : e.z);
                    Vector3 world = space != null ? space.TransformPoint(corner) : corner;
                    Vector3 p = model.InverseTransformPoint(world);
                    if (!any) { result = new Bounds(p, Vector3.zero); any = true; }
                    else result.Encapsulate(p);
                }
            }
            return result;
        }

        static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++) SetLayer(t.GetChild(i), layer);
        }
    }
}

using System.Collections.Generic;
using UnityEngine;
using Weaponary;

namespace Items
{
    /// <summary>A weapon lying in the arena. Fighters find it through WeaponItem.All.</summary>
    [DisallowMultipleComponent]
    public sealed class WeaponItem : MonoBehaviour
    {
        public static readonly List<WeaponItem> All = new List<WeaponItem>();

        public WeaponDefinition definition;

        /// <summary>The quality of THIS piece on the floor (a loadout with two pieces has one roll for each). Belongs to the instance, not to the definition.</summary>
        public WeaponRoll MainRoll { get; private set; }
        public WeaponRoll OffhandRoll { get; private set; }
        readonly List<QualityAura> _auras = new List<QualityAura>();

        [Header("Presentation (meters / seconds)")]
        public float bobHeight = 0.004f;
        public float bobSpeed = 2.0f;
        public float spinDegPerSecond = 60f;

        public Component Claimant { get; private set; }
        public bool IsAvailable => !_taken;

        Transform _visual;
        bool _taken;
        float _phase;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { All.Clear(); }

        void OnEnable()  { if (!All.Contains(this)) All.Add(this); _phase = Random.value * 6.28f; }
        void OnDisable() { All.Remove(this); }

        void OnDestroy()
        {
            if (gameObject.scene.isLoaded) ReleaseAuras();
        }

        void ReleaseAuras()
        {
            foreach (var a in _auras) QualityAura.Detach(a);     // back to the pool
            _auras.Clear();
        }

        /// <summary>How much damage this piece does compared with the same weapon at Normal quality (the seekers value better weapons higher).</summary>
        public float DamageMultiplier
        {
            get { return definition != null ? WeaponQualityConfig.Current.DamageMultiplier(definition, MainRoll, OffhandRoll) : 1f; }
        }

        public void Init(WeaponDefinition def, float worldScale) { Init(def, worldScale, null, null); }

        public void Init(WeaponDefinition def, float worldScale, WeaponRoll mainRoll, WeaponRoll offhandRoll)
        {
            definition = def;
            MainRoll = mainRoll != null ? mainRoll : new WeaponRoll(WeaponQuality.Normal);
            OffhandRoll = offhandRoll != null ? offhandRoll : new WeaponRoll(WeaponQuality.Normal);
            ReleaseAuras();
            if (_visual != null) Destroy(_visual.gameObject);
            if (def == null || def.visualPrefab == null) return;

            // A container holds the main weapon and, for sets (dual wield, weapon + shield), the off-hand item beside it.
            var container = new GameObject("Visual").transform;
            container.SetParent(transform, false);

            bool pair = def.offhandVisualPrefab != null;
            float gap = 0.30f * worldScale;   // half the spacing between the two items
            AddModel(container, def.visualPrefab, pair ? new Vector3(-gap, 0f, 0f) : Vector3.zero, worldScale, MainRoll.quality);
            if (pair) AddModel(container, def.offhandVisualPrefab, new Vector3(gap, 0f, 0f), worldScale, OffhandRoll.quality);

            _visual = container;
        }

        void AddModel(Transform parent, GameObject prefab, Vector3 localPos, float worldScale, WeaponQuality quality)
        {
            var go = Instantiate(prefab, parent);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = prefab.transform.localScale * worldScale;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;

            // Magical and Legendary pieces glow (clearly, here on the floor; much less once a fighter holds them)
            var aura = QualityAura.Attach(go.transform, quality, true);
            if (aura != null) _auras.Add(aura);
            if (WeaponQualityConfig.Current.debugLogs)
                Debug.Log("[Quality] floor piece " + prefab.name + ": " + quality + (aura != null ? " (effect on)" : " (no effect)"));
        }

        void Update()
        {
            if (_taken || _visual == null) return;
            _phase += Time.deltaTime * bobSpeed;
            var p = _visual.localPosition;
            p.y = Mathf.Sin(_phase) * bobHeight;
            _visual.localPosition = p;
            _visual.Rotate(0f, spinDegPerSecond * Time.deltaTime, 0f, Space.Self);
        }

        /// <summary>First come, first served. A destroyed claimant counts as free.</summary>
        public bool TryClaim(Component who)
        {
            if (_taken) return false;
            if (Claimant != null && Claimant != who) return false;
            Claimant = who;
            return true;
        }

        public void Release(Component who)
        {
            if (Claimant == who) Claimant = null;
        }

        /// <summary>Removes the item from the arena and returns its definition (null if already taken).</summary>
        public WeaponDefinition Take()
        {
            if (_taken) return null;
            _taken = true;
            All.Remove(this);
            var d = definition;
            ReleaseAuras();
            Destroy(gameObject);
            return d;
        }
    }
}

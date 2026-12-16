using System;
using System.Collections.Generic;
using UnityEngine;
using Weaponary;

namespace Items
{
    /// <summary>
    /// Put on the arena root. Spawns a fully random set of weapons: random type (weighted by the table)
    /// at random positions. Positions are local to this object, in meters.
    /// Fighters start at z = +/-0.5 in KaijuArenaAR, so the default area keeps weapons between them.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WeaponSpawner : MonoBehaviour
    {
        [Serializable]
        public struct Entry
        {
            public WeaponDefinition weapon;
            [Min(0f)] public float weight;
        }

        [Header("What can spawn")]
        public List<Entry> table = new List<Entry>();

        [Header("Random loadouts (any weapon with any shield / second weapon)")]
        [Tooltip("Optional. Made by Tools > Kaiju > Weapons > Create Random Loadouts. When set, this share of the weapons on the floor is a random loadout from the pool.")]
        public LoadoutPool pool;
        [Range(0f, 1f)] public float randomChance = 0.85f;
        [Tooltip("Set by the arena's fighter spawner when a large fighter is in the fight: then some two-handed loadouts come with a one-handed weapon in the other hand (large fighters only).")]
        public bool giantLoadouts;
        [Tooltip("Set by the arena's fighter spawner in a Boss fight when the boss is a large fighter: the first weapon on the floor, and then this share of the others, is boss gear (the Large sword / Large shield). Only that boss can pick it up.")]
        public bool bossLoadouts;
        [Range(0f, 1f)] public float bossGearChance = 0.35f;

        [Header("Layout (local meters)")]
        [Min(0)] public int weaponCount = 5;
        public Vector2 areaHalfExtents = new Vector2(0.35f, 0.30f);
        public float minSpacing = 0.10f;
        public float hoverHeight = 0.03f;
        [Tooltip("Characters are scaled 0.05 in your prefabs, so weapons use the same scale.")]
        public float weaponWorldScale = 0.05f;

        [Header("Behaviour")]
        public bool spawnOnStart = true;
        [Tooltip("0 = different layout every time. Any other number = repeatable layout (handy for testing).")]
        public int seed = 0;

        readonly List<GameObject> _spawned = new List<GameObject>();

        void Start() { if (spawnOnStart) SpawnAll(); }

        public void ClearAll()
        {
            foreach (var go in _spawned) if (go != null) Destroy(go);
            _spawned.Clear();
        }

        public void SpawnAll()
        {
            ClearAll();
            if (ArenaRules.IsExpansion) return;   // Expansion Arena: heroes bring their own gear (Armoury); nothing lies on the floor
            var rng = seed != 0 ? new System.Random(seed) : new System.Random();
            var used = new List<Vector2>();
            bool bossGearPlaced = false;

            for (int i = 0; i < weaponCount; i++)
            {
                for (int attempt = 0; attempt < 30; attempt++)
                {
                    var p = RandomPoint(rng);
                    if (!FarFromAll(p, used)) continue;

                    WeaponDefinition def = null;
                    if (bossLoadouts && pool != null && pool.HasBossGear && (!bossGearPlaced || rng.NextDouble() < bossGearChance))
                    {
                        def = pool.RollBoss(rng);
                        if (def != null) bossGearPlaced = true;
                    }
                    if (def == null) def = Pick(rng);
                    if (def == null) return;       // empty table
                    Place(def, p, rng);
                    used.Add(p);
                    break;
                }
            }
        }

        Vector2 RandomPoint(System.Random rng)
        {
            float x = ((float)rng.NextDouble() * 2f - 1f) * areaHalfExtents.x;
            float z = ((float)rng.NextDouble() * 2f - 1f) * areaHalfExtents.y;
            return new Vector2(x, z);
        }

        bool FarFromAll(Vector2 p, List<Vector2> others)
        {
            foreach (var o in others) if ((o - p).magnitude < minSpacing) return false;
            return true;
        }

        WeaponDefinition Pick(System.Random rng)
        {
            if (pool != null && pool.HasAnything && rng.NextDouble() < randomChance)
            {
                var rolled = pool.Roll(rng, giantLoadouts);
                if (rolled != null) return rolled;
            }

            float total = 0f;
            foreach (var e in table) if (Usable(e)) total += e.weight;
            if (total <= 0f) return null;

            double r = rng.NextDouble() * total;
            WeaponDefinition last = null;
            foreach (var e in table)
            {
                if (!Usable(e)) continue;
                last = e.weapon;
                r -= e.weight;
                if (r <= 0.0) return e.weapon;
            }
            return last;
        }

        // Carl: expansion-only weapons and the Black Knight's Large weapons and shield never spawn in the Standard Arena
        bool Usable(Entry e)
        {
            if (e.weapon == null || e.weight <= 0f || !ArenaRules.Allows(e.weapon.expansionOnly)) return false;
            return ArenaRules.IsExpansion || !e.weapon.HasLargeModel;
        }

        // Every piece gets its own quality here: the weapon and, in a set, the shield or second weapon beside it. Fist pairs are one pair: one roll.
        void Place(WeaponDefinition def, Vector2 p, System.Random rng)
        {
            var cfg = WeaponQualityConfig.Current;
            var main = cfg.Roll(rng);
            WeaponRoll off = null;
            if (def.offhandVisualPrefab != null)
            {
                bool samePair = def.weaponClass == WeaponClass.DualOneHand && def.visualPrefab != null && def.offhandVisualPrefab.name == def.visualPrefab.name;
                bool fists = def.visualPrefab != null && def.visualPrefab.name.ToLowerInvariant().StartsWith("fist");
                off = (samePair || fists) ? main : cfg.Roll(rng);
            }

            var go = new GameObject("Pickup_" + def.displayName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(p.x, hoverHeight, p.y);
            var item = go.AddComponent<WeaponItem>();
            item.Init(def, weaponWorldScale, main, off);
            _spawned.Add(go);
        }

#if UNITY_EDITOR
        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.6f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(new Vector3(0f, hoverHeight, 0f), new Vector3(areaHalfExtents.x * 2f, 0.01f, areaHalfExtents.y * 2f));
        }
#endif
    }
}

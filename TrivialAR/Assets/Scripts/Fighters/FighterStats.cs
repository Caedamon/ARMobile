using UnityEngine;
using Weaponary;

namespace Fighters
{
    /// <summary>
    /// A fighter's power and defence stats (stats overhaul): archetype base (layer A) + historical growth (layer B).
    /// Worked out once by FighterIdentity at spawn and read by the damage code. Temporary effects (skills, scrolls) are never written here.
    /// Compute() is the one formula: the fight, the Hero pages and the testing tools all use it.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FighterStats : MonoBehaviour
    {
        public struct Values
        {
            public int level;
            public float physicalPower, magicalPower, healingPower, armour, resistance;

            public float Power(DamageKind kind) { return kind == DamageKind.Magical ? magicalPower : physicalPower; }
            public float Defence(DamageKind kind) { return kind == DamageKind.Magical ? resistance : armour; }
        }

        public Values Now;

        public int Level { get { return Now.level; } }

        public static Values Compute(FighterData d, ArchetypeDefinition archetype)
        {
            var v = new Values { level = d != null ? Mathf.Max(1, d.level) : 1 };
            if (d == null) return v;
            GrowthRules.EnsureInitialised(d);
            var b = archetype != null && archetype.HasBaseStats ? archetype.baseStats : null;
            var g = d.growth;
            v.physicalPower = (b != null ? b.physicalPower : 0f) + g.physical;
            v.magicalPower = (b != null ? b.magicalPower : 0f) + g.magical;
            v.healingPower = (b != null ? b.healingPower : 0f) + g.healing;
            v.armour = (b != null ? b.armour : 0f) + g.armour;
            v.resistance = (b != null ? b.resistance : 0f) + g.resistance;
            return v;
        }

        public static FighterStats Attach(GameObject fighter, FighterData d, ArchetypeDefinition archetype)
        {
            var fs = fighter.GetComponent<FighterStats>();
            if (fs == null) fs = fighter.AddComponent<FighterStats>();
            fs.Now = Compute(d, archetype);
            return fs;
        }

        /// <summary>The stats of a fighter object, or null (props, old prefabs).</summary>
        public static FighterStats Of(GameObject go)
        {
            if (go == null) return null;
            var fs = go.GetComponent<FighterStats>();
            return fs != null ? fs : go.GetComponentInParent<FighterStats>();
        }
    }
}

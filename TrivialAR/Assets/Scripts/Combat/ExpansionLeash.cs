// File: Assets/Scripts/Combat/ExpansionLeash.cs
using Fighters;
using UnityEngine;

namespace Combat
{
    /// <summary>
    /// Expansion Arena only: ties a hero to the zone it was deployed in (an anchor, not a wall). Put on the hero by the ArenaFighterSpawner;
    /// FighterBrain.Leash.cs reads it. Melee heroes may advance to the front line and go for enemies threatening their allies or breaking
    /// through, then drift back to the anchor when nothing needs them. Everything is measured in the arena's own (local) space, so it
    /// follows the AR placement, its rotation and its scale. Fighters without this component (every Standard Arena fighter, every enemy)
    /// behave exactly as before.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ExpansionLeash : MonoBehaviour
    {
        public DeployZone zone = DeployZone.Close;
        public CombatClass combatClass = CombatClass.Tank;
        [Tooltip("The hero's starting point, arena-local.")]
        public Vector3 anchorLocal;
        [Tooltip("Ranged1: ranged and magic heroes hold their zone and fight from there. Off for everyone until ranged attacks exist.")]
        public bool holdZone;

        public Transform Arena { get; private set; }
        public ExpansionSettings Settings { get; private set; }

        public void Init(Transform arena, DeployZone z, CombatClass c, Vector3 localAnchor, ExpansionSettings settings)
        {
            Arena = arena;
            zone = z;
            combatClass = c;
            anchorLocal = localAnchor;
            Settings = settings;
        }

        public bool Ready { get { return isActiveAndEnabled && Arena != null && Settings != null; } }

        /// <summary>How far along the battle lane a point is (arena-local x: heroes' side negative, enemies come from positive).</summary>
        public float LaneX(Vector3 world) { return Arena.InverseTransformPoint(world).x; }

        public Vector3 AnchorWorld { get { return Arena.TransformPoint(anchorLocal); } }

        /// <summary>One arena-local unit in world metres (the arena's scale), for turning settings into world distances.</summary>
        public float UnitToWorld { get { return Mathf.Max(1e-5f, Arena.lossyScale.x); } }

        /// <summary>The direction the heroes face: towards the enemy side.</summary>
        public Vector3 Forward { get { return Arena.right; } }
    }
}

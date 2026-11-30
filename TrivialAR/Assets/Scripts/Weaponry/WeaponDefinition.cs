using System.Collections.Generic;
using UnityEngine;

namespace Weaponary
{
    /// <summary>
    /// One weapon type. Owns its model, damage, reach and its own list of attack animations.
    /// Create via: Assets > Create > Kaiju > Weapon Definition (or use Tools > Kaiju > Weapons > Setup).
    /// </summary>
    [CreateAssetMenu(fileName = "NewWeapon", menuName = "Kaiju/Weapon Definition")]
    public sealed class WeaponDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string displayName = "Weapon";
        public WeaponClass weaponClass = WeaponClass.OneHand;
        [Tooltip("Shown on the Armoury pages of the Book (right page, under the stats). Tools > Kaiju > Book > Set Up Index, Stats and Armoury fills empty ones.")]
        [TextArea(3, 8)] public string description = "";

        [Header("Visuals")]
        [Tooltip("Model shown on the floor and in the right hand.")]
        public GameObject visualPrefab;
        [Tooltip("Optional second model for the left hand (dual wield).")]
        public GameObject offhandVisualPrefab;

        [Header("Combat")]
        [Min(1f)] public float baseDamage = 25f;
        [Min(0.1f)] public float damageScalar = 1f;
        [Tooltip("How close (world meters) the wielder stands to hit. Replaces MeleeMotor.attackRange while equipped.")]
        [Min(0.01f)] public float reach = 0.10f;
        [Tooltip("Filled in for random loadouts with a second weapon: the part of Base Damage that comes from the left-hand weapon. Its quality scales only this part.")]
        [Min(0f)] public float offhandDamagePart = 0f;

        [Header("Attacks (owned by the weapon)")]
        [Tooltip("One of these is picked per attack (never the same twice in a row).")]
        public List<AnimationClip> attackClips = new List<AnimationClip>();
        
        [Header("Real-time combat")]
        [Tooltip("Attack set used by the real-time FighterBrain. Filled in by Tools > Kaiju > Combat > Create Starter Movesets.")]
        public Combat.Moveset moveset;

        [Header("Who can use it")]
        [Tooltip("Only LARGE fighters (Black Knight, Clanker, the Golems) pick this up. Used for a two-handed weapon with a one-handed weapon in the other hand.")]
        public bool largeOnly;
        [Tooltip("A boss weapon: only a Boss that is also a large fighter picks it up (the Large sword and the Large shield). Never in the ordinary random loadouts.")]
        public bool bossOnly;

        [Header("Armoury page of the Book (only used by the single-weapon entries)")]
        [Tooltip("Replaces the line under the name on the Armoury page (for example 'Magic, one-handed (off-hand)'). Empty = the usual 'One-handed' / 'Two-handed'.")]
        public string armouryType = "";
        [Tooltip("Shields and books: the Damage / Reach / Speed bars show a dash instead of numbers.")]
        public bool hideStats;

        [Header("Main hand (right) fine tuning")]
        [Tooltip("Rotation of the main-hand model in the hand socket, in degrees. Normally 0. Used to turn a model that sits the wrong way round (fist weapons).")]
        public Vector3 mainEuler;
        [Tooltip("Position offset of the main-hand model in the hand socket (socket-local units), added on top of the usual grip position.")]
        public Vector3 mainOffset;

        [Header("Off-hand (shield or second weapon)")]
        [Tooltip("Rotation of the off-hand model in the hand socket, in degrees. Use this if a shield sits wrong.")]
        public Vector3 offhandEuler;
        [Tooltip("Position offset of the off-hand model in the hand socket (socket-local units).")]
        public Vector3 offhandOffset;
    }
}

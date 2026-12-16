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
        [Tooltip("What kind of weapon the main hand is (skill conditions: 'with polearms', 'with a ranged weapon'). None = not tagged (old name matching).")]
        public WeaponCategory category = WeaponCategory.None;
        [Tooltip("The kind of the left-hand item (Shield, Book, or a second weapon). None when the left hand is empty or not tagged.")]
        public WeaponCategory offhandCategory = WeaponCategory.None;
        [Tooltip("ON = only the Expansion Arena may use it (signature weapons). Never on the floor of the Standard Arena.")]
        public bool expansionOnly;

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
        [Tooltip("A character's own weapon (the Space Ranger's rifle): only that character carries it, through their signature loadout or a test hero's settings. " +
                 "Never a generic item: never in the Expansion stash, the starter set, drops or a shop.")]
        public bool characterExclusive;
        [Tooltip("The archetype id whose own weapon this is (Engineer, Farmer, SpaceRanger...). That archetype fights better with it in the Expansion Arena " +
                 "(ExpansionSettings > Owner Weapon Bonus). Others may still use it, without the bonus. Empty = nobody's in particular.")]
        [UnityEngine.Serialization.FormerlySerializedAs("ownerArchetypeId")]   // the Sig_ assets already hold their owner under the old name
        public string ownerArchetype = "";

        /// <summary>Is this the given archetype's own weapon (Owner Archetype)?</summary>
        public bool IsOwnedBy(string archetypeId)
        {
            return !string.IsNullOrEmpty(ownerArchetype) && !string.IsNullOrEmpty(archetypeId) && ownerArchetype == archetypeId;
        }

        public bool IsOwnedBy(Fighters.ArchetypeDefinition archetype) { return archetype != null && IsOwnedBy(archetype.Id); }

        /// <summary>
        /// May the player own this piece in the Expansion stash and equip it in the Armoury? Everything but a character's own weapon
        /// (Character Exclusive) and boss gear. Large gear is allowed (only large heroes may equip it), so are other archetypes' own weapons.
        /// </summary>
        public bool IsStashItem { get { return !characterExclusive && !bossOnly; } }

        /// <summary>
        /// May this turn up as a generic item (starter set, battle drops, shops)? A stash item that is neither large gear nor anybody's own
        /// weapon. Every future drop or shop list should filter with this, so large and signature pieces stay special until they get their
        /// own way in.
        /// </summary>
        public bool IsGenericItem { get { return IsStashItem && !RequiresLarge && string.IsNullOrEmpty(ownerArchetype); } }

        /// <summary>Only large fighters may hold it: ticked Large Only, or one of its models is a Large one (BlackKnight_Shield_Large, BlackKnight_Sword_Large).</summary>
        public bool RequiresLarge { get { return largeOnly || IsLargeModel(visualPrefab) || IsLargeModel(offhandVisualPrefab); } }

        /// <summary>A model made for the large fighters: its name contains "_Large".</summary>
        public static bool IsLargeModel(GameObject model)
        {
            return model != null && model.name.IndexOf("_Large", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>One of its models is a Large one. The Standard Arena never puts such a weapon on the floor.</summary>
        public bool HasLargeModel { get { return IsLargeModel(visualPrefab) || IsLargeModel(offhandVisualPrefab); } }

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
        [Tooltip("Extra turn of the main-hand model while a ranged shot plays (degrees, on top of the grip above). The shoot clips (Rig_Medium_CombatRanged) " +
                 "turn the hand differently from the melee idle the grip was set in, so a gun can end up upside down when it fires. (0, 0, 180) rolls it " +
                 "half a turn round its barrel. 0 = no change. Can be changed in Play mode: it is read again at every shot.")]
        public Vector3 shootGripTurn;

        [Header("Off-hand (shield or second weapon)")]
        [Tooltip("Rotation of the off-hand model in the hand socket, in degrees. Use this if a shield sits wrong.")]
        public Vector3 offhandEuler;
        [Tooltip("Position offset of the off-hand model in the hand socket (socket-local units).")]
        public Vector3 offhandOffset;
    }
}

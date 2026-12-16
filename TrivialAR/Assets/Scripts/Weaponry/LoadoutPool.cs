// File: Assets/Scripts/Weaponry/LoadoutPool.cs
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Weaponary
{
    /// <summary>
    /// A pool of weapon parts that are combined at random into loadouts: any one-hand weapon in the main hand, and in the other hand a shield,
    /// a second one-hand weapon (dual wield) or a book; or a two-hand weapon on its own. The arena's weapon spawner asks this pool for what to
    /// put on the floor. Filled by Tools > Kaiju > Weapons > Create Random Loadouts; every number can be changed in the Inspector.
    /// </summary>
    [CreateAssetMenu(fileName = "LoadoutPool", menuName = "Kaiju/Loadout Pool")]
    public sealed class LoadoutPool : ScriptableObject
    {
        [Serializable]
        public class Part
        {
            public string name = "Part";
            public GameObject prefab;
            [Min(1f)] public float damage = 26f;
            [Min(0.01f)] public float reach = 0.11f;
            [Tooltip("Magic item (wand, staff). A wand can be paired with a book.")]
            public bool isMagic;
            [Tooltip("Only for main-hand weapons: a model made for the left hand (like Knife_Offhand). Used first when this weapon is dual wielded.")]
            public GameObject ownOffhandPrefab;
            [Tooltip("Never put this one in the left hand.")]
            public bool noOffhand;
            [Tooltip("Only ever held in the LEFT hand (wands). It is never the main-hand weapon.")]
            public bool leftHandOnly;
            [Tooltip("A boss weapon (the Large sword and Large shield): never in the ordinary loadouts. Only a Boss that is also a large fighter can pick it up, see RollBoss.")]
            public bool bossOnly;
            [Tooltip("The name was set by hand (Tools > Kaiju > Book > Import Weapon Texts, or typed here): Create Random Loadouts leaves it alone.")]
            public bool nameLocked;
            [Tooltip("Always carried in BOTH hands (fist weapons). Uses its own left-hand twin if it has one, else the same model again.")]
            public bool alwaysPaired;
            [Tooltip("Gives the attack clips and moveset instead of the class default (for example the Spear definition for spear-like weapons).")]
            public WeaponDefinition template;
            [Tooltip("What kind of weapon this is (skill conditions). None = not tagged (old name matching).")]
            public WeaponCategory category = WeaponCategory.None;
            [Tooltip("ON = only the Expansion Arena puts this on the floor. The Standard Arena never uses it.")]
            public bool expansionOnly;

            /// <summary>Made for the large fighters (the Black Knight's Large sword and shield): never in an ordinary loadout.</summary>
            public bool IsLarge { get { return WeaponDefinition.IsLargeModel(prefab); } }
            [Header("When held in the RIGHT (main) hand (tune if it sits wrong)")]
            public Vector3 mainEuler;
            public Vector3 mainOffset;
            [Header("When held in the LEFT hand (tune if it sits wrong)")]
            public Vector3 offhandEuler;
            public Vector3 offhandOffset;
        }

        [Header("Parts")]
        public List<Part> oneHand = new List<Part>();     // swords, axes, hammers, wands ...
        public List<Part> twoHand = new List<Part>();     // greatswords, spears, staves ...
        public List<Part> shields = new List<Part>();
        public List<Part> books = new List<Part>();
        [Tooltip("Left-hand-only models that do not belong to one weapon.")]
        public List<Part> offhandOnly = new List<Part>();
        [Tooltip("Also allow ordinary one-hand weapons in the left hand. Off by default: the left hand is mirrored, so only models made for it (the offhand list) sit right.")]
        public bool anyWeaponInLeftHand = false;

        [Header("Chances")]
        [Range(0f, 1f), Tooltip("Share of loadouts that are a two-hand weapon.")] public float twoHandChance = 0.22f;
        [Range(0f, 1f), Tooltip("Of the one-hand loadouts: with a shield.")] public float shieldChance = 0.35f;
        [Range(0f, 1f), Tooltip("Of the one-hand loadouts: with a second weapon (or a book). The rest has an empty left hand.")] public float dualChance = 0.20f;
        [Range(0f, 1f), Tooltip("A wand's dual loadout uses a book this often (if there are books).")] public float bookChance = 0.6f;
        [Range(0f, 1f), Tooltip("When large fighters are in the fight: this share of the two-handed loadouts has a one-handed weapon in the other hand. Only large fighters pick those up.")] public float giantChance = 0.35f;
        [Range(0f, 1f), Tooltip("A weapon that has its own left-hand twin (sword, axe, knife) uses it this often, as a matching pair.")] public float matchingPairChance = 0.4f;

        [Header("Damage")]
        [Tooltip("The left-hand weapon adds this share of its own damage to the main weapon.")] public float offhandDamageShare = 0.4f;
        [Tooltip("A weapon with a shield hits a little softer.")] public float shieldDamageFactor = 0.95f;

        [Header("Attack clips and movesets (copied from these existing weapon definitions)")]
        public WeaponDefinition oneHandTemplate;   // Sword
        public WeaponDefinition twoHandTemplate;   // Greatsword
        public WeaponDefinition dualTemplate;      // Dual Knives (its clips are the generic dual-wield set)
        public WeaponDefinition shieldTemplate;    // Sword & Round Shield

        bool _warned;

        public bool HasAnything { get { return Normal(oneHand) > 0 || Normal(twoHand) > 0; } }

        /// <summary>True when the pool holds boss weapons (so a Boss fight has something special to put on the floor).</summary>
        public bool HasBossGear { get { return Boss(twoHand) > 0 || Boss(shields) > 0; } }

        /// <summary>The Standard Arena never uses parts marked 'expansion only' (signature weapons).</summary>
        // Carl: the Black Knight's Large weapons and shield never spawn in the Standard Arena (not even as boss gear)
        static bool InArena(Part p) { return p != null && ArenaRules.Allows(p.expansionOnly) && !(p.IsLarge && !ArenaRules.IsExpansion); }

        static int Normal(List<Part> list)
        {
            int n = 0;
            foreach (var p in list) if (p != null && p.prefab != null && InArena(p) && !p.bossOnly && !p.IsLarge) n++;
            return n;
        }

        static int Boss(List<Part> list)
        {
            int n = 0;
            foreach (var p in list) if (p != null && p.prefab != null && InArena(p) && p.bossOnly) n++;
            return n;
        }

        // a random part that is not a boss weapon
        static Part PickNormal(List<Part> list, System.Random rng)
        {
            var ok = new List<Part>();
            foreach (var p in list) if (p != null && p.prefab != null && InArena(p) && !p.bossOnly && !p.IsLarge) ok.Add(p);
            return ok.Count > 0 ? Pick(ok, rng) : null;
        }

        /// <summary>A new loadout (a runtime-only weapon definition), or null when the pool is empty.</summary>
        public WeaponDefinition Roll(System.Random rng, bool allowGiant = false)
        {
            bool two = Normal(twoHand) > 0 && (Normal(oneHand) == 0 || rng.NextDouble() < twoHandChance);
            if (two)
            {
                if (allowGiant && rng.NextDouble() < giantChance)
                {
                    var giant = RollGiant(rng);
                    if (giant != null) return giant;
                }
                return Make(PickNormal(twoHand, rng), null, WeaponClass.TwoHand);
            }
            if (Normal(oneHand) == 0) return null;

            var main = PickMain(true, rng) ?? PickNormal(oneHand, rng);
            if (main.alwaysPaired) return Make(main, Twin(main), WeaponClass.DualOneHand);
            double r = rng.NextDouble();
            if (r < shieldChance && Normal(shields) > 0)
                return Make(main, PickNormal(shields, rng), WeaponClass.OneHandAndShield);

            if (r < shieldChance + dualChance)
            {
                Part off = PickSecond(main, rng);
                if (off != null) return Make(main, off, WeaponClass.DualOneHand);
            }
            return Make(main, null, WeaponClass.OneHand);
        }

        /// <summary>
        /// A loadout of one given fighting style (used by the selection screen: a fighter who prefers sword and shield stands there with a sword and
        /// a shield). Falls back to any loadout when the pool has nothing of that style.
        /// </summary>
        public WeaponDefinition RollFor(WeaponClass cls, System.Random rng)
        {
            switch (cls)
            {
                case WeaponClass.TwoHand:
                    if (Normal(twoHand) > 0) return Make(PickNormal(twoHand, rng), null, WeaponClass.TwoHand);
                    break;
                case WeaponClass.OneHandAndShield:
                case WeaponClass.ShieldOnly:
                {
                    var main = PickMain(false, rng);
                    if (main != null && Normal(shields) > 0) return Make(main, PickNormal(shields, rng), WeaponClass.OneHandAndShield);
                    break;
                }
                case WeaponClass.DualOneHand:
                {
                    var main = PickMain(true, rng);
                    if (main != null)
                    {
                        Part off = main.alwaysPaired ? Twin(main) : PickSecond(main, rng);
                        if (off != null) return Make(main, off, WeaponClass.DualOneHand);
                    }
                    break;
                }
                default:
                {
                    var main = PickMain(false, rng);
                    if (main != null) return Make(main, null, WeaponClass.OneHand);
                    break;
                }
            }
            return Roll(rng);
        }

        /// <summary>
        /// A two-handed weapon in the main hand and any one-handed MELEE weapon (not a fist weapon, not a wand) in the other. Only large fighters
        /// can use it (largeOnly). It swings like a two-handed weapon.
        /// </summary>
        public WeaponDefinition RollGiant(System.Random rng)
        {
            var big = new List<Part>();
            foreach (var p in twoHand) if (p != null && p.prefab != null && InArena(p) && !p.isMagic && !p.bossOnly) big.Add(p);
            var small = new List<Part>();
            foreach (var p in oneHand) if (p != null && p.prefab != null && InArena(p) && !p.isMagic && !p.alwaysPaired && !p.bossOnly) small.Add(p);
            if (big.Count == 0 || small.Count == 0) return null;

            var main = Pick(big, rng);
            var off = Pick(small, rng);
            var left = off.ownOffhandPrefab != null
                ? new Part { name = off.name, prefab = off.ownOffhandPrefab, damage = off.damage, offhandEuler = off.offhandEuler, offhandOffset = off.offhandOffset }
                : off;
            var def = Make(main, left, WeaponClass.DualOneHand, main.template != null ? main.template : twoHandTemplate);
            if (def != null) def.largeOnly = true;
            return def;
        }

        /// <summary>
        /// The gear of a Boss that is also a large fighter: the Large two-handed sword on its own, or an ordinary one-handed weapon with the Large
        /// shield. Marked largeOnly and bossOnly, so nobody else can pick it up. Null when the pool has no boss weapons.
        /// </summary>
        public WeaponDefinition RollBoss(System.Random rng)
        {
            var bigTwo = new List<Part>();
            foreach (var p in twoHand) if (p != null && p.prefab != null && InArena(p) && p.bossOnly) bigTwo.Add(p);
            var bigShields = new List<Part>();
            foreach (var p in shields) if (p != null && p.prefab != null && InArena(p) && p.bossOnly) bigShields.Add(p);
            if (bigTwo.Count == 0 && bigShields.Count == 0) return null;

            WeaponDefinition def = null;
            if (bigShields.Count > 0 && (bigTwo.Count == 0 || rng.NextDouble() < 0.5))
            {
                var main = PickMain(false, rng);
                if (main != null) def = Make(main, Pick(bigShields, rng), WeaponClass.OneHandAndShield);
            }
            if (def == null && bigTwo.Count > 0) def = Make(Pick(bigTwo, rng), null, WeaponClass.TwoHand);
            if (def != null) { def.largeOnly = true; def.bossOnly = true; }
            return def;
        }

        // a main-hand weapon; fist weapons only when a pair is wanted
        Part PickMain(bool allowPaired, System.Random rng)
        {
            var list = new List<Part>();
            foreach (var p in oneHand) if (p != null && p.prefab != null && InArena(p) && !p.leftHandOnly && !p.bossOnly && !p.IsLarge && (allowPaired || !p.alwaysPaired)) list.Add(p);
            return list.Count > 0 ? Pick(list, rng) : null;
        }

        // the matching left-hand twin of a fist weapon (its own left model, else the same model again)
        static Part Twin(Part main)
        {
            return new Part
            {
                name = main.name, prefab = main.ownOffhandPrefab != null ? main.ownOffhandPrefab : main.prefab,
                damage = main.damage, offhandEuler = main.offhandEuler, offhandOffset = main.offhandOffset,
            };
        }

        // what goes in the left hand of a dual-wielder: a book (wand), its own twin, or another left-hand weapon
        Part PickSecond(Part main, System.Random rng)
        {
            if (main.ownOffhandPrefab != null && rng.NextDouble() < matchingPairChance)
                return new Part { name = main.name, prefab = main.ownOffhandPrefab, damage = main.damage, offhandEuler = main.offhandEuler, offhandOffset = main.offhandOffset };
            var candidates = new List<Part>();
            foreach (var p in offhandOnly) if (p != null && p.prefab != null && InArena(p) && !p.noOffhand && !p.IsLarge) candidates.Add(p);
            foreach (var p in oneHand) if (p != null && p != main && p.leftHandOnly && p.prefab != null && InArena(p) && !p.IsLarge) candidates.Add(p);       // wands
            foreach (var p in books) if (p != null && p.prefab != null && InArena(p) && !p.IsLarge) candidates.Add(p);                            // books
            if (anyWeaponInLeftHand || candidates.Count == 0)
                foreach (var p in oneHand) if (p != null && p != main && !p.noOffhand && !p.leftHandOnly && p.prefab != null && InArena(p) && !p.IsLarge) candidates.Add(p);
            return candidates.Count > 0 ? Pick(candidates, rng) : null;
        }

        static Part Pick(List<Part> list, System.Random rng) { return list[rng.Next(list.Count)]; }

        WeaponDefinition Make(Part main, Part off, WeaponClass cls, WeaponDefinition forceTemplate = null)
        {
            if (main == null || main.prefab == null) return null;
            var def = CreateInstance<WeaponDefinition>();
            def.hideFlags = HideFlags.DontSave;
            def.weaponClass = cls;
            def.visualPrefab = main.prefab;
            def.reach = main.reach;
            def.mainEuler = main.mainEuler;
            def.mainOffset = main.mainOffset;
            def.displayName = off != null ? main.name + " & " + off.name : main.name;
            def.category = main.category;
            def.offhandCategory = off != null ? off.category : WeaponCategory.None;
            def.expansionOnly = main.expansionOnly || (off != null && off.expansionOnly);
            // a Large model anywhere in it: only the large fighters can hold it, however it was rolled
            if (main.IsLarge || (off != null && off.IsLarge)) def.largeOnly = true;

            float dmg = main.damage;
            if (off != null)
            {
                def.offhandVisualPrefab = off.prefab;
                def.offhandEuler = off.offhandEuler;
                def.offhandOffset = off.offhandOffset;
                if (cls == WeaponClass.OneHandAndShield) dmg *= shieldDamageFactor;
                else
                {
                    def.offhandDamagePart = off.damage * offhandDamageShare;      // the left-hand weapon's share of the damage (its quality scales just this)
                    dmg += def.offhandDamagePart;
                }
            }
            def.baseDamage = dmg;

            WeaponDefinition tpl = forceTemplate != null ? forceTemplate : main.template;
            if (tpl == null)
            {
                switch (cls)
                {
                    case WeaponClass.TwoHand:          tpl = twoHandTemplate; break;
                    case WeaponClass.DualOneHand:      tpl = dualTemplate; break;
                    case WeaponClass.OneHandAndShield: tpl = shieldTemplate; break;
                    default:                           tpl = oneHandTemplate; break;
                }
            }
            if (tpl != null)
            {
                def.attackClips = new List<AnimationClip>(tpl.attackClips);
                def.moveset = tpl.moveset;
                def.damageScalar = tpl.damageScalar;
            }
            else if (!_warned)
            {
                _warned = true;
                Debug.LogWarning("[LoadoutPool] No template for " + cls + ": loadouts of this kind have no attack animations. Run Tools > Kaiju > Weapons > Create Random Loadouts again.", this);
            }
            return def;
        }
    }
}

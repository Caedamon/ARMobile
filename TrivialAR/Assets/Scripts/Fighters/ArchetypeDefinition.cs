using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fighters
{
    /// <summary>What a modifier changes. Each one is worth a small, fixed amount per point (see ArchetypeRules).</summary>
    public enum ArchetypeModifierKind
    {
        Health,        // maximum health
        Damage,        // damage of every hit
        Dodge,         // chance to dodge an incoming swing
        Movement,      // walking and running speed
        AttackSpeed,   // swing speed
        Poise          // chance to shrug off a flinch while attacking
    }

    /// <summary>Where the archetype is listed in the Codex, and how it is described.</summary>
    public enum ArchetypeClass
    {
        Playable,     // a class you can pick (it can also appear as an opponent)
        EnemyOnly,    // only met as an opponent
        Large         // the big ones
    }

    /// <summary>One bonus (positive points) or penalty (negative points).</summary>
    [Serializable]
    public struct ArchetypeModifier
    {
        public ArchetypeModifierKind kind;
        [Tooltip("Points: +1 is a small bonus, -1 a small penalty. See ArchetypeRules for what one point is worth.")]
        [Range(-5, 5)] public int points;

        public ArchetypeModifier(ArchetypeModifierKind kind, int points) { this.kind = kind; this.points = points; }
    }

    /// <summary>
    /// An archetype's base stats (stats overhaul, layer A) and its growth multipliers (1 = the GrowthProfile numbers as they are).
    /// Nothing is used until "Has Base Stats" is ticked: until then the archetype keeps the old universal 120 HP and its Health modifier.
    /// Filled by Tools > Kaiju > Stats > Set Archetype Base Stats.
    /// </summary>
    [Serializable]
    public sealed class ArchetypeBaseStats
    {
        [Tooltip("Ticked = these base stats are used, and the archetype's Health modifier no longer is (the base HP replaces it).")]
        public bool hasBaseStats = false;
        [Min(1)] public float maxHealth = 120f;
        [Min(0)] public float physicalPower = 10f;
        [Min(0)] public float magicalPower = 2f;
        [Min(0)] public float healingPower = 2f;
        [Min(0)] public float armour = 5f;
        [Min(0)] public float resistance = 5f;

        [Header("Growth multipliers (1 = as GrowthProfile says)")]
        [Min(0)] public float hpGrowth = 1f;
        [Min(0)] public float physicalGrowth = 1f;
        [Min(0)] public float magicalGrowth = 1f;
        [Min(0)] public float healingGrowth = 1f;
        [Min(0)] public float armourGrowth = 1f;
        [Min(0)] public float resistanceGrowth = 1f;
    }

    /// <summary>How a value in a character's profile table is coloured.</summary>
    public enum ProfileTone { Plain, Faint, Good, Bad, Gold }

    /// <summary>One line of a character's profile table in the Codex ("Ego: Immeasurable").</summary>
    [Serializable]
    public struct ProfileRow
    {
        public string label;
        public string value;
        public ProfileTone tone;

        public ProfileRow(string label, string value, ProfileTone tone) { this.label = label; this.value = value; this.tone = tone; }
    }

    /// <summary>
    /// Room for the unique innate abilities that archetypes will get later (a Vampire draining life, a Paladin smiting the undead...).
    /// Nothing implements this yet: make an asset type that derives from it, add it to an archetype's "abilities" list, and let
    /// ArchetypeEffects hand it to the fighter. Until then the list stays empty and nothing happens.
    /// </summary>
    public abstract class ArchetypeAbility : ScriptableObject
    {
        public string displayName;
        [TextArea(1, 4)] public string description;
    }

    /// <summary>
    /// One archetype (class) as data: its lore, its listing in the Codex, and its modifiers. It applies to catalog model ids
    /// (the same ids the FighterCatalog already has), so no fighter is defined twice. It knows nothing about quality tiers,
    /// individual names or gender: those stay on the fighter. Create them with Tools > Kaiju > Book > Set Up Codex, edit in the Inspector.
    /// </summary>
    [CreateAssetMenu(fileName = "Archetype", menuName = "Kaiju/Archetype")]
    public sealed class ArchetypeDefinition : ScriptableObject
    {
        [Tooltip("The stable id the player's Codex progress is saved under. Never change it once the game is out (it defaults to the asset's file name). Names, genders and quality tiers are not part of it.")]
        public string archetypeId = "";
        [Tooltip("Shown as the title of the Codex page.")]
        public string displayName = "Archetype";
        public ArchetypeClass classification = ArchetypeClass.Playable;

        [Tooltip("The FighterCatalog model ids this archetype applies to (the prefab file names, like Paladin_with_Helmet). Usually one.")]
        public List<string> modelIds = new List<string>();

        [Tooltip("The fixed lore text on the Codex page.")]
        [TextArea(4, 12)] public string description = "";

        [Tooltip("Bonuses and penalties. Leave empty and the fighter fights exactly as before.")]
        public List<ArchetypeModifier> modifiers = new List<ArchetypeModifier>();

        [Tooltip("Base stats and growth multipliers (stats overhaul). Cosmetic variants (variantModelIds) share them.")]
        public ArchetypeBaseStats baseStats = new ArchetypeBaseStats();

        [Tooltip("Reserved for unique abilities (not used yet).")]
        public List<ArchetypeAbility> abilities = new List<ArchetypeAbility>();

        [Tooltip("The skills of this archetype (Skill assets). Innate ones the fighter has from the start; the rest are learned with talent points. Made by Tools > Kaiju > Skills > Create Skills.")]
        public List<ArchetypeSkill> skills = new List<ArchetypeSkill>();

        [Header("What kind of creature (skill conditions: 'against undead', 'against constructs')")]
        [Tooltip("Any combination. Nothing ticked = not classified yet: the old model-name rules are used (Skeleton = undead, Robot/Clanker/Golem = construct).")]
        public CreatureTag creatureTags = CreatureTag.None;

        [Header("Alternative looks and forms (never rolled or sold on their own)")]
        [Tooltip("Catalog model ids that are temporary forms or ability looks of this archetype (4GTN_Forgotten, SpaceRanger_FlightMode). They are never recruited or met as fighters.")]
        public List<string> variantModelIds = new List<string>();

        [Header("Expansion Arena only (never used in the Standard Arena)")]
        [Tooltip("The loadout this archetype enters the Expansion Arena with. Ignored in the Standard Arena, where everyone picks up what lies on the floor.")]
        public Weaponary.WeaponDefinition signatureLoadout;
        [Tooltip("What powers this archetype's Expansion class skills (Physical, Magical, Mechanical, Undead). Not a creature tag: the Engineer is Mechanical but alive. Unassigned = not decided yet.")]
        public CombatNature combatNature = CombatNature.Unassigned;

        [Header("Character entry (a person, not a fighter class: Murray the merchant)")]
        [Tooltip("Tick for a story character. The page shows the whole lore (nothing hidden), a profile table instead of modifiers and a 'known weaknesses' line. Leave Model Ids empty so no fight ever uses it.")]
        public bool isCharacter = false;
        [Tooltip("The model drawn on the left page when Model Ids is empty (a catalog model id, like Skeleton_Minion).")]
        public string portraitModelId = "";
        [Tooltip("The line under the name (a class entry shows 'Playable class' / 'Enemy class' there). Empty = the usual one.")]
        public string classLabel = "";
        [Tooltip("The page is a '???' until this PlayerPrefs counter is above 0 (Murray: kaiju.merchant.visits, i.e. after the first visit to his shop). Empty = known from the start.")]
        public string unlockCounterKey = "";
        [Tooltip("What the undiscovered left page says.")]
        [TextArea(1, 3)] public string undiscoveredHint = "";
        [Tooltip("The table on the right page (up to 6 lines).")]
        public List<ProfileRow> profile = new List<ProfileRow>();
        public string weaknessLabel = "Known weaknesses";
        [TextArea(1, 3)] public string weakness = "";
        [Tooltip("The two small lines at the foot of the left page. {count} is replaced by the unlock counter. Empty = the usual 'Encountered / Defeated'.")]
        public string footerLeft = "";
        public string footerRight = "";

        /// <summary>The stable id used for saved discovery progress.</summary>
        public string Id { get { return !string.IsNullOrEmpty(archetypeId) ? archetypeId : name; } }

#if UNITY_EDITOR
        void OnValidate()
        {
            if (string.IsNullOrEmpty(archetypeId) && !string.IsNullOrEmpty(name)) archetypeId = name;
        }
#endif

        /// <summary>True when the archetype's base stats are set (stats overhaul).</summary>
        public bool HasBaseStats { get { return baseStats != null && baseStats.hasBaseStats; } }

        public bool HasModifiers
        {
            get
            {
                if (modifiers == null) return false;
                foreach (var m in modifiers) if (m.points != 0) return true;
                return false;
            }
        }

        public bool AppliesTo(string modelId)
        {
            if (string.IsNullOrEmpty(modelId)) return false;
            if (modelIds != null && modelIds.Contains(modelId)) return true;
            return variantModelIds != null && variantModelIds.Contains(modelId);   // a form of the same archetype (4GTN Forgotten): a hero can be played in it
        }
    }
}

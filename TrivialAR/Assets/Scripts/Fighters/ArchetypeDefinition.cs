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

        [Tooltip("Reserved for unique abilities (not used yet).")]
        public List<ArchetypeAbility> abilities = new List<ArchetypeAbility>();

        [Tooltip("The skills of this archetype (Skill assets). Innate ones the fighter has from the start; the rest are learned with talent points. Made by Tools > Kaiju > Skills > Create Skills.")]
        public List<ArchetypeSkill> skills = new List<ArchetypeSkill>();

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
            return !string.IsNullOrEmpty(modelId) && modelIds != null && modelIds.Contains(modelId);
        }
    }
}

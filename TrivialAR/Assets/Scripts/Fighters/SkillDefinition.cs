using UnityEngine;
using Weaponary;

namespace Fighters
{
    /// <summary>WHEN a skill does something.</summary>
    public enum SkillTrigger
    {
        Passive,        // always on while its condition holds (a stat bonus, or a bonus to every hit that fits the condition)
        OnAttack,       // rolled just before one of this fighter's hits lands; the bonus counts for THAT hit only
        OnHit,          // right after this fighter's hit has landed
        OnDodge,        // right after this fighter dodged
        OnDamaged,      // right after this fighter took a hit
        OnKill,         // right after this fighter's hit killed someone
        BattleStart,    // once, when the fighter starts fighting
        HealthBelow,    // when health drops to 'Trigger Value' (0.3 = 30%) or lower
        Periodic,       // every 'Trigger Value' seconds
        FatalDamage,    // instead of dying: the fighter is left on 1 health (or a share of health, see 'Fatal Leaves Health')
        OnNearbyDeath,  // another fighter died within 'Radius Heights' of this one (the condition looks at the one who died)
        OnCritTaken     // right after this fighter took a critical hit
    }

    /// <summary>An extra requirement: "only while / only against ...".</summary>
    public enum SkillCondition
    {
        None,
        SelfHealthBelow,      // this fighter's health is below 'Condition Value' (0.3 = 30%)
        TargetHealthBelow,    // the fighter being hit is below 'Condition Value'
        TargetUndead,         // the fighter being hit is undead (see SkillTags)
        TargetTargetsOther,   // the fighter being hit is busy fighting someone else (a backstab)
        AllyNearby,           // a living friend is within 'Condition Value' body heights
        FirstHitOfBattle,     // this fighter has not landed a hit yet in this battle
        TargetLiving,         // the fighter being hit is a living creature (not undead, not a construct)
        SelfUnarmed,          // this fighter is fighting without a weapon (claws, fists)
        TargetModelMark,      // the model name of the target contains 'Condition Text' (Oathbreaker: 'Paladin_with')
        SelfBluntOrUnarmed,   // this fighter is unarmed or holds a blunt weapon (hammer, club, mace ...)
        TargetIsolated,       // the target has no friend within 'Condition Value' body heights (8 if empty)
        FirstAttackOnTarget,  // this fighter has not yet hit the fighter it is now fighting
        SelfBetterProficiency // this fighter's weapon proficiency is higher than the target's
    }

    /// <summary>WHO gets the bonus a skill gives when it goes off.</summary>
    public enum SkillTarget
    {
        Self,
        Target,
        Allies,    // friends within 'Radius Heights' (and itself)
        Enemies    // opponents within 'Radius Heights' (an aura: use Periodic to keep it on)
    }

    /// <summary>
    /// One skill as data. A skill is a trigger (when), an optional condition (only if), limits (chance, cooldown, uses) and an effect (the numbers).
    /// The same few building blocks make every archetype skill, title and weapon bonus. Made by Tools > Kaiju > Skills > Create Skills; edit in the Inspector.
    /// Fractions: 0.2 = 20%.
    /// </summary>
    [CreateAssetMenu(fileName = "Skill", menuName = "Kaiju/Skill")]
    public sealed class SkillDefinition : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("The name the Skill Icon Library and the talent pages know it by. Skills that are the same on several archetypes share one asset.")]
        public string skillId = "";
        public string displayName = "Skill";
        [TextArea(2, 5)] public string description = "";
        [Tooltip("Shown with the popup in a fight (and later on the talent pages). Filled in from the Skill Icon Library by the setup tool; change it here any time.")]
        public Sprite icon;

        [Header("When")]
        public SkillTrigger trigger = SkillTrigger.Passive;
        [Tooltip("HealthBelow: the health fraction (0.3 = 30%). Periodic: seconds between. Otherwise not used.")]
        public float triggerValue = 0f;
        public SkillCondition condition = SkillCondition.None;
        [Tooltip("SelfHealthBelow / TargetHealthBelow: a fraction. AllyNearby / TargetIsolated: body heights.")]
        public float conditionValue = 0f;
        [Tooltip("TargetModelMark: part of the model name to look for.")]
        public string conditionText = "";

        [Header("How often (this is what keeps a skill from going off all the time)")]
        [Range(0f, 1f)] public float chance = 1f;
        [Tooltip("Seconds before the skill can go off again. 3-5 for the visible ones.")]
        public float cooldown = 0f;
        [Tooltip("How many times per battle at most. 0 = no limit.")]
        public int maxUsesPerBattle = 0;
        [Tooltip("OnAttack / OnHit: only every Nth time the condition fits (5 = every fifth hit). 0 = every time.")]
        public int everyNth = 0;

        [Header("What it gives")]
        public SkillTarget appliesTo = SkillTarget.Self;
        [Tooltip("How long the bonus lasts after the skill goes off (seconds). 0 = no timer (Passive skills, instant heals, and OnAttack skills that only change one hit).")]
        public float duration = 0f;
        [Tooltip("Going off again while it is still running adds a stack, up to this many. 1 = just refreshes the time.")]
        public int maxStacks = 1;
        [Tooltip("The stacks are lost when this fighter misses (whiffs or is dodged).")]
        public bool resetStacksOnMiss = false;
        [Tooltip("The bonus ends after this fighter's next hit (a 'next attack deals more' skill).")]
        public bool endsAfterNextHit = false;
        [Tooltip("Allies: how far 'nearby' reaches, in body heights.")]
        public float radiusHeights = 10f;

        [Header("The numbers (added together; +0.2 = +20%, -0.1 = -10%)")]
        [Tooltip("Damage of this fighter's hits.")] public float damageDealt = 0f;
        [Tooltip("Damage this fighter takes (negative = takes less).")] public float damageTaken = 0f;
        public float attackSpeed = 0f;
        public float moveSpeed = 0f;
        [Tooltip("Percentage points of dodge chance: 0.1 = +10 points.")] public float dodge = 0f;
        [Tooltip("Percentage points of poise (shrugging off a flinch while attacking).")] public float poise = 0f;
        [Tooltip("How much shorter a flinch lasts (0.4 = 40% shorter).")] public float staggerReduction = 0f;
        [Tooltip("Maximum health (0.15 = +15%). Only for Passive skills without a condition.")] public float maxHealth = 0f;
        [Tooltip("Health regained per second, as a fraction of maximum health (0.005 = 0.5% per second).")] public float regenPerSecond = 0f;
        [Tooltip("Makes the Damage Dealt number count once for every this much missing health (0.05 = 'for every 5% health missing'). 0 = off.")]
        public float perMissingHealthStep = 0f;
        [Tooltip("Instant heal when the skill goes off, as a fraction of maximum health.")] public float healPercentMax = 0f;
        [Tooltip("Life steal: this fraction of the damage of each of this fighter's hits comes back as health (0.1 = 10%). Works on targets that are not immune.")]
        public float lifeSteal = 0f;
        [Tooltip("Makes this fighter immune to other fighters' life steal (Mechanical Body, Fleshless).")]
        public bool lifeStealImmune = false;
        [Tooltip("Damage over time, put on the TARGET when the skill goes off (Applies To = Target, needs a Duration): damage per second as a fraction of the hit that set it off (0.2 = a fifth of that hit every second).")]
        public float damageOverTime = 0f;
        [Tooltip("Reflection: this fraction of every hit this fighter takes is dealt back to the attacker (0.05 = 5%).")]
        public float reflect = 0f;
        [Tooltip("FatalDamage skills: health left after surviving, as a fraction of maximum (0.15 = 15%). 0 = just 1 health.")]
        public float fatalLeavesHealth = 0f;
        [Tooltip("Extra requirement on top of the condition: the target must be a living creature (vampire skills).")]
        public bool alsoTargetLiving = false;
        [Tooltip("Passive: the Damage Dealt number counts once for every living friend of the same model nearby (Strength in Numbers).")]
        public bool perAllySameModel = false;
        [Tooltip("Largest count for the 'per ...' skills. 0 = no limit.")]
        public int maxCount = 0;
        [Tooltip("Critical hits: extra chance (0.2 = +20 points).")] public float critChance = 0f;
        [Tooltip("Critical hits: extra damage multiplier (0.5 = a crit hits 0.5 harder).")] public float critDamage = 0f;
        [Tooltip("Critical hits taken: -0.3 = crits against this fighter do 30% less.")] public float critDamageTaken = 0f;
        [Tooltip("Healing this fighter receives (-0.5 = half; -1 = none). On the TARGET of a debuff it stops healing and regeneration.")] public float healingTaken = 0f;
        [Tooltip("Extra damage taken from blunt weapons and fists (0.25 = 25% more).")] public float damageTakenBlunt = 0f;
        [Tooltip("Extra damage taken from sharp weapons (swords, axes, spears ...). Negative = resists them.")] public float damageTakenSharp = 0f;
        [Tooltip("Makes the weapon proficiency damage bonus bigger by this share (0.5 = +50% of it).")] public float proficiencyDamage = 0f;
        [Tooltip("Faster running to a weapon on the floor (0.5 = +50%).")] public float pickupSpeed = 0f;
        [Tooltip("Gives a shield that soaks up damage first: this fraction of maximum health. Lasts until it is used up, or 'Duration' seconds if that is set.")]
        public float shieldPercentMax = 0f;
        [Tooltip("OnAttack: the bonus is a random number between minus this and Damage Dealt (Wild Swing).")]
        public float damageSpread = 0f;
        [Tooltip("Passive: how targeting looks at the OTHER fighter: -0.3 = a candidate that fits the condition seems 30% closer, so it is picked first.")]
        public float targetPreference = 0f;
        [Tooltip("Passive: how enemies see THIS fighter when they pick a target: +0.35 = seems 35% farther, so it is picked later.")]
        public float drawsAggro = 0f;
        [Tooltip("While the skill is on, this fighter loses this fraction of maximum health per second (Overheating, Defiance of Death).")]
        public float selfDamagePerSecond = 0f;
        [Tooltip("The self damage only applies once the skill has reached its maximum number of stacks.")]
        public bool selfDamageOnlyAtMaxStacks = false;
        [Tooltip("FatalDamage: the fighter keeps fighting on 1 health for this many seconds, then dies (Lingering Death).")]
        public float fatalGraceSeconds = 0f;
        [Tooltip("Fear and morale effects do not exist yet; this is the mark they will look for.")]
        public bool immuneToFear = false;
        [Tooltip("OnHit stacks start again from zero when the fighter hits somebody else than last time (Combat Analysis).")]
        public bool stacksResetOnNewTarget = false;
        [Tooltip("Passive: this fighter cannot be flinched or interrupted at all (hits still push it back a little).")]
        public bool unflinching = false;

        [Header("Top talent rank (rank 2): set these to give rank 2 its own numbers instead of the usual +50%. 0 = not used")]
        [Tooltip("Rank 2 chance (Reassemble 0.5). 0 = same as rank 1.")]
        [Range(0f, 1f)] public float topRankChance = 0f;
        [Tooltip("Rank 2: health left after surviving a fatal blow, as a fraction of maximum (Last Stand 0.5). 0 = same as rank 1.")]
        public float topRankFatalLeavesHealth = 0f;
        [Tooltip("Rank 2: seconds of fighting on after a fatal blow (Lingering Death 6). 0 = same as rank 1.")]
        public float topRankFatalGraceSeconds = 0f;
        [Tooltip("Rank 2: extra damage while the condition holds (Predatory Instinct 0.25 against wounded targets). 0 = same as rank 1.")]
        public float topRankDamageDealt = 0f;
        [Tooltip("Rank 2: cannot be flinched or interrupted at all (Unstoppable).")]
        public bool topRankUnflinching = false;

        /// <summary>Rank 2 of this skill is defined by the 'Top talent rank' fields (see TalentRules.TopRankVersion), not by the +50% rule.</summary>
        public bool HasTopRank { get { return topRankChance > 0f || topRankFatalLeavesHealth > 0f || topRankFatalGraceSeconds > 0f || topRankDamageDealt > 0f || topRankUnflinching; } }

        [Header("Feedback in a fight")]
        public bool showPopup = true;
        [Tooltip("Empty = the skill's name with a '!'.")] public string popupText = "";
        [Tooltip("The same skill shows its popup at most this often (seconds), so the screen does not fill up.")]
        public float popupCooldown = 3f;

        public string PopupLabel { get { return string.IsNullOrEmpty(popupText) ? displayName + "!" : popupText; } }
        public string Id { get { return !string.IsNullOrEmpty(skillId) ? skillId : name; } }

#if UNITY_EDITOR
        void OnValidate()
        {
            if (string.IsNullOrEmpty(skillId) && !string.IsNullOrEmpty(name)) skillId = name;
            maxStacks = Mathf.Max(1, maxStacks);
        }
#endif
    }

    /// <summary>One entry of an archetype's skill list.</summary>
    [System.Serializable]
    public struct ArchetypeSkill
    {
        public SkillDefinition skill;
        [Tooltip("Innate = the fighter has it from the start. The others are learned with talent points (the talent pages come later).")]
        public bool innate;
    }

    /// <summary>Simple facts about a fighter's kind. Edit the lists here when the roster grows.</summary>
    public static class SkillTags
    {
        static readonly string[] UndeadMarks = { "Skeleton", "Zombie", "Ghost", "Wraith", "Lich" };

        static readonly string[] BluntMarks = { "hammer", "club", "mace", "staff", "flail", "fist", "morningstar" };

        /// <summary>Fists and blunt weapons (hammers, clubs ...). Edit the list when new weapons arrive.</summary>
        public static bool IsBlunt(WeaponDefinition w)
        {
            if (w == null) return true;   // unarmed
            string n = (w.displayName + " " + w.name).ToLowerInvariant();
            foreach (var m in BluntMarks) if (n.Contains(m)) return true;
            return false;
        }

        static readonly string[] ConstructMarks = { "Robot", "Clanker", "Golem" };

        /// <summary>Robots, Clankers and Golems (Skeleton Golem is undead as well).</summary>
        public static bool IsConstruct(string modelId)
        {
            if (string.IsNullOrEmpty(modelId)) return false;
            foreach (var m in ConstructMarks) if (modelId.IndexOf(m, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        /// <summary>A living creature: neither undead nor a construct. Vampires feed on these.</summary>
        public static bool IsLiving(string modelId) { return !IsUndead(modelId) && !IsConstruct(modelId); }

        public static bool IsUndead(string modelId)
        {
            if (string.IsNullOrEmpty(modelId)) return false;
            foreach (var m in UndeadMarks) if (modelId.IndexOf(m, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }
    }

    /// <summary>Global switches for the skill system.</summary>
    public static class SkillRules
    {
        /// <summary>
        /// TESTING: every fighter gets ALL the skills of its archetype (rank 1), not only the innate and bought ones. Normally false: the talent pages decide.
        /// </summary>
        public static bool GiveEverySkillForTesting = false;

        /// <summary>TESTING: every time a skill goes off, one line in the Console ("[Skill] Name: War Cry"). Turn off when it is no longer needed.</summary>
        public static bool LogActivations = true;

        /// <summary>At most one skill popup per fighter this often (seconds), whatever skills go off.</summary>
        public const float PopupGapPerFighter = 1.0f;
    }
}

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
        OnCritTaken,    // right after this fighter took a critical hit
        // ---- added for the expansion archetypes (append only: saved as numbers)
        ArenaEntry,         // once, when the fighter has finished arriving in the arena (today the same moment as BattleStart)
        FirstEngagement,    // once, the first time a hostile fighter is within this fighter's effective attack range
        FirstAttack,        // once, when this fighter starts its first attack
        FirstSuccessfulHit, // once, right after this fighter's first damaging hit has landed
        EnemyInMelee,       // a hostile fighter is within melee range (use Cooldown and/or Max Uses Per Battle; 1 use = 'first time only')
        OnBlock,            // right after this fighter blocked (parried) a hit with a shield
        AllyHealthBelow,    // this fighter or a friend drops to 'Trigger Value' health or lower; the skill acts on THAT fighter (one shared use with Max Uses 1)
        BattleEnd           // when the encounter ends (clean-up effects; nothing is shown)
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
        SelfBetterProficiency, // this fighter's weapon proficiency is higher than the target's
        // ---- added for the expansion archetypes (append only: saved as numbers)
        SelfWeaponCategory,    // this fighter's main weapon is of 'Weapon Category' (Harvest Season: Polearm)
        SelfRangedWeapon,      // this fighter holds a ranged weapon
        SelfMeleeWeapon,       // this fighter holds a melee weapon or fights unarmed (anything that is not ranged)
        TargetCreature,        // the other fighter has any of 'Creature Tags' (Smite the Unholy: Undead or Demonic)
        TargetLarger,          // the other fighter is bigger: a large model while this one is not, or 'Condition Value' times taller (1.25 if empty)
        AttackerInFront        // only for damage TAKEN: this fighter holds a shield and the attacker is within 'Condition Value' degrees of where it faces (60 if empty)
    }

    /// <summary>WHO gets the bonus a skill gives when it goes off.</summary>
    public enum SkillTarget
    {
        Self,
        Target,
        Allies,    // friends within 'Radius Heights' (and itself)
        Enemies,   // opponents within 'Radius Heights' (an aura: use Periodic to keep it on)
        // ---- added for the expansion archetypes (append only: saved as numbers)
        LowestHealthAlly,  // the living friend (or itself, unless 'Exclude Self') with the lowest health share within 'Radius Heights'
        NearestEnemy       // the nearest hostile fighter (works when there is no target yet, at the start of a battle)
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
        [Tooltip("SelfWeaponCategory: which kind of weapon.")]
        public WeaponCategory weaponCategory = WeaponCategory.None;
        [Tooltip("TargetCreature: any of these.")]
        public CreatureTag creatureTags = CreatureTag.None;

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
        [Tooltip("Allies / LowestHealthAlly: leave this fighter itself out (it is included by default).")]
        public bool excludeSelf = false;

        [Header("The numbers (added together; +0.2 = +20%, -0.1 = -10%)")]
        [Tooltip("Damage of this fighter's hits.")] public float damageDealt = 0f;
        [Tooltip("Damage this fighter takes (negative = takes less).")] public float damageTaken = 0f;
        [Tooltip("ON = the Damage Taken number is ordinary physical protection (Heavy Armour, Thick Skin, Thick Hide): armour penetration ignores part of it. OFF = general damage reduction, which armour penetration does not touch.")]
        public bool damageTakenIsArmour = false;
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
        [Tooltip("Stats overhaul, opt-in: the caster's Healing power x this is added to each heal of this skill (0 = off: the heal stays a share of maximum health). Only with Stat Tuning's New Stats In Combat on.")]
        [Min(0f)] public float healingPowerShare = 0f;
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

        [Header("Expansion effects (0 = not used)")]
        [Tooltip("Armour penetration of the hit this skill boosts (0.5 = ignores half of the target's physical protection; general reduction, shields and immunity are not touched).")]
        [Range(0f, 1f)] public float armourPenetration = 0f;
        [Tooltip("Stats overhaul: flat Armour penetration of the boosted hit (this much Armour is removed before the percentage). 0 = none.")]
        [Min(0f)] public float armourPenetrationFlat = 0f;
        [Tooltip("Stats overhaul: the boosted hit ignores Armour. It skips the standard Armour reduction but still meets the target's Armour Bypass Protection. Not the same as penetration.")]
        public bool ignoresArmour = false;
        [Tooltip("Stats overhaul: Magical Resistance penetration of the boosted hit (0.5 = half the target's Resistance is ignored). Magical hits only.")]
        [Range(0f, 1f)] public float resistancePenetration = 0f;
        [Tooltip("Stats overhaul: flat Resistance penetration (this much Resistance is removed before the percentage). Magical hits only.")]
        [Min(0f)] public float resistancePenetrationFlat = 0f;
        [Tooltip("Stats overhaul: the boosted magical hit ignores Resistance. It skips the standard reduction but still meets Resistance Bypass Protection.")]
        public bool ignoresResistance = false;
        [Tooltip("Staggers the fighter(s) it hits for this many seconds (bosses in a roar and unflinching fighters shrug it off). Capped by SkillRules.MaxSkillStagger.")]
        public float staggerSeconds = 0f;
        [Tooltip("Immune to ALL damage for this many seconds after the skill goes off (separate from damage reduction; Too Angry to Die).")]
        public float immunitySeconds = 0f;
        [Tooltip("The first hit this fighter takes in an encounter does this much less (0.75 = 75% less). Passive skills only.")]
        [Range(0f, 1f)] public float firstHitTakenReduction = 0f;
        [Tooltip("Area damage when the skill goes off: this share of the fighter's normal attack damage to every hostile within 'Area Radius Heights' (1 = 100%).")]
        public float areaDamage = 0f;
        [Tooltip("Area damage per second while a zone lasts ('Duration' seconds), as a share of normal attack damage. The zone follows the fighter and hits hostiles only.")]
        public float areaDamagePerSecond = 0f;
        [Tooltip("Radius of the area damage or zone, in body heights.")]
        public float areaRadiusHeights = 1.5f;
        [Tooltip("Optional model shown while the effect runs (banner, font, carrot ...). Removed with the effect.")]
        public GameObject effectProp;
        [Tooltip("Regeneration from skills in the same group does not add up: only the strongest one counts. Empty = adds up with everything (as before).")]
        public string regenGroup = "";
        [Tooltip("OnDodge skills: also go off right after this fighter blocks (parries) a hit with a shield (Calculated Counter).")]
        public bool alsoOnBlock = false;
        [Tooltip("Moves this fighter away from the opponent when the skill goes off, this many body heights (Jetpack Evasion). Kept inside the arena. 0 = no move.")]
        public float repositionHeights = 0f;

        [Header("Codex knowledge (Lorekeeper)")]
        [Tooltip("Passive: the bonus depends on how far the player's Codex has researched the OTHER fighter's archetype, worked out separately for every opponent. Uses the two lists below instead of Damage Dealt / Damage Taken.")]
        public bool codexKnowledge = false;
        [Tooltip("Extra damage per Codex stage: 0 unknown, 1 discovered, 2 some lore, 3 lore complete, 4 fully researched (0.3 = +30%).")]
        public float[] codexStageDamage = { 0f, 0.05f, 0.10f, 0.20f, 0.30f };
        [Tooltip("Damage taken from that opponent per Codex stage, same order (-0.2 = 20% less).")]
        public float[] codexStageTaken = { 0f, 0f, -0.05f, -0.10f, -0.20f };
        [Tooltip("Passive: adds this to the chance of a Codex fragment after a won encounter (0.2 = +20 percentage points, at most 100%). Lore still comes before stats.")]
        public float codexFragmentChance = 0f;

        [Header("Temporary summon (a turret, later other creatures)")]
        [Tooltip("The model of the summon. Not a fighter: no roster slot, no XP, no grave, never keeps a fight going.")]
        public GameObject summonPrefab;
        [Tooltip("Seconds it stays. 0 = until the encounter ends.")]
        public float summonDuration = 5f;
        [Tooltip("Seconds between its attacks.")]
        public float summonInterval = 0.75f;
        [Tooltip("Damage of each attack, as a share of the owner's normal attack damage.")]
        public float summonDamageShare = 0.35f;
        [Tooltip("How far it reaches, in the owner's body heights.")]
        public float summonRangeHeights = 6f;
        [Tooltip("Stays after the owner dies (normally it goes with the owner).")]
        public bool summonOutlivesOwner = false;
        [Tooltip("Passive: summons of this fighter deal this much more damage (0.25 = +25%).")]
        public float summonDamage = 0f;
        [Tooltip("Passive or timed: summons of this fighter attack this much faster (0.5 = +50%).")]
        public float summonAttackSpeed = 0f;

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

        [Header("Sound (all optional: a skill without clips works exactly the same)")]
        [Tooltip("When the skill goes off (it is never played for a Passive skill just because its bonus counts).")]
        public SkillSound activationSound = new SkillSound();
        [Tooltip("When the effect reaches an opponent: its target, or the first fighter caught by its area damage. Played where that fighter stands.")]
        public SkillSound impactSound = new SkillSound();
        [Tooltip("Loops while the effect lasts (a timed bonus on a fighter, or a zone). Needs a Duration; stops when it runs out, the fighter dies or the fight ends.")]
        public SkillSound loopSound = new SkillSound();
        [Tooltip("For skills that go off again and again (Periodic auras, OnHit): when the activation and impact sounds are played. Automatic: Periodic skills only when their effect starts again, other skills every time.")]
        public SkillSoundRepeat soundRepeat = SkillSoundRepeat.Automatic;

        public bool HasAnySound
        {
            get
            {
                return (activationSound != null && activationSound.HasClips) || (impactSound != null && impactSound.HasClips) || (loopSound != null && loopSound.HasClips);
            }
        }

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

        /// <summary>Fists and blunt weapons (hammers, clubs ...). Uses the weapon's category when it has one, else the name list below.</summary>
        public static bool IsBlunt(WeaponDefinition w)
        {
            if (w == null) return true;   // unarmed
            if (w.category != WeaponCategory.None) return w.category == WeaponCategory.Blunt || w.category == WeaponCategory.Fist || w.category == WeaponCategory.Staff;
            string n = (w.displayName + " " + w.name).ToLowerInvariant();
            foreach (var m in BluntMarks) if (n.Contains(m)) return true;
            return false;
        }

        static readonly string[] ConstructMarks = { "Robot", "Clanker", "Golem" };

        /// <summary>Robots, Clankers and Golems by model name (the old rule; the fallback for archetypes without creature tags).</summary>
        public static bool IsConstructByName(string modelId) { return IsConstruct(modelId); }

        /// <summary>Skeletons and the like by model name (the old rule; the fallback for archetypes without creature tags).</summary>
        public static bool IsUndeadByName(string modelId) { return IsUndead(modelId); }

        /// <summary>Robots, Clankers and Golems (Skeleton Golem is undead as well). Name rule only: fights use CreatureTags.</summary>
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

        /// <summary>Longest stagger a skill can cause (seconds), so nothing is ever stunned for good.</summary>
        public const float MaxSkillStagger = 1.5f;

        /// <summary>TESTING: every time a skill goes off, one line in the Console ("[Skill] Name: War Cry"). Turn off when it is no longer needed.</summary>
        public static bool LogActivations = true;

        /// <summary>At most one skill popup per fighter this often (seconds), whatever skills go off.</summary>
        public const float PopupGapPerFighter = 1.0f;

        /// <summary>
        /// Skill moves (Jetpack Evasion) never end farther from the middle of the arena than the spawn ring (half the spawner's
        /// Fighter Separation) times this, or than the fighter already stood. Arena-local, so it follows the AR surface.
        /// </summary>
        public static float RepositionRingScale = 1.0f;
    }
}

// File: Assets/Scripts/Editor/SkillSetup.cs
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Fighters;
using UnityEditor;
using UnityEngine;

// Tools > Kaiju > Skills > Create Skills
//   Makes one Skill asset per skill in Assets/Data/Skills/Defs (only the ones that do not exist yet: anything you edited is NOT touched),
//   puts the icon from the Skill Icon Library into each, and adds the skills to the archetype assets (all 19 archetypes, five skills each; Tiefling has four until the game has magic damage).
//   Expansion skills have a unique id (Farmer_HeartyMeal) and their own display name, and get their effect prop or summon (Tools > Kaiju > Expansion > Build Effect Props) when it is still empty.
// Tools > Kaiju > Skills > Reset Skill Values To Defaults
//   Same, but also overwrites the numbers of the skills below with the starting values in this file.
// The values are a first draft from the skill list (percentages as in the list); balance them in the assets.
namespace KaijuTools
{
    public static class SkillSetup
    {
        const string Folder = "Assets/Data/Skills/Defs";
        const string IconLibraryPath = "Assets/Data/Skills/SkillIcons.asset";

        sealed class Def
        {
            public string id, desc;
            public string name;   // shown in the game; empty = the id (the original skills)
            public string prop;   // effect prop from Tools > Kaiju > Expansion > Build Effect Props; empty = none
            public string summon; // summon model from the same tool (the Engineer's turret); empty = none
            public Action<SkillDefinition> set;
            public Def(string id, string desc, Action<SkillDefinition> set) { this.id = id; this.desc = desc; this.set = set; }
            // Expansion skills: a unique id (never the same as an existing skill's, so nothing is overwritten) and a separate display name.
            public Def(string id, string name, string desc, Action<SkillDefinition> set, string prop = null, string summon = null) : this(id, desc, set) { this.name = name; this.prop = prop; this.summon = summon; }
        }

        static readonly Def[] Defs =
        {
            // ---- Orc Raider
            new Def("Orcish Constitution", "Gains 15% additional maximum health.",
                d => { d.trigger = SkillTrigger.Passive; d.maxHealth = 0.15f; d.showPopup = false; }),
            new Def("Warrior's Momentum", "Each consecutive successful attack grants 3% additional damage, stacking five times. Resets upon missing.",
                d => { d.trigger = SkillTrigger.OnHit; d.duration = 8f; d.maxStacks = 5; d.resetStacksOnMiss = true; d.damageDealt = 0.03f; d.showPopup = false; }),
            new Def("Thick Skin", "Reduces incoming physical damage by 10%.",
                d => { d.trigger = SkillTrigger.Passive; d.damageTaken = -0.10f; d.damageTakenIsArmour = true; d.showPopup = false; }),
            new Def("War Cry", "Grants nearby allies a temporary damage bonus at the beginning of combat.",
                d => { d.trigger = SkillTrigger.BattleStart; d.appliesTo = SkillTarget.Allies; d.duration = 12f; d.damageDealt = 0.10f; d.radiusHeights = 12f; }),
            new Def("Relentless Assault", "Attacks cannot be interrupted as easily as those of other warriors.",
                d => { d.trigger = SkillTrigger.Passive; d.poise = 0.15f; d.showPopup = false; }),

            // ---- Barbarian
            new Def("Blood Rage", "Gains 1% additional damage for every 5% of maximum health missing.",
                d => { d.trigger = SkillTrigger.Passive; d.damageDealt = 0.01f; d.perMissingHealthStep = 0.05f; d.showPopup = false; }),
            new Def("Frenzy", "Below 30% health, gains 25% attack speed.",
                d => { d.trigger = SkillTrigger.Passive; d.condition = SkillCondition.SelfHealthBelow; d.conditionValue = 0.30f; d.attackSpeed = 0.25f; d.showPopup = false; }),
            new Def("Unyielding", "Reduces the duration of staggering and interruptions.",
                d => { d.trigger = SkillTrigger.Passive; d.staggerReduction = 0.40f; d.showPopup = false; }),
            new Def("Brutal Strike", "Has a 10% chance to inflict 150% normal damage.",
                d => { d.trigger = SkillTrigger.OnAttack; d.chance = 0.10f; d.damageDealt = 0.50f; d.cooldown = 3f; }),
            new Def("Battle Hunger", "Recovers 10% maximum health upon killing an opponent.",
                d => { d.trigger = SkillTrigger.OnKill; d.healPercentMax = 0.10f; }),

            // ---- Ninja
            new Def("Shadow Step", "Gains 10 percentage points of additional dodge chance.",
                d => { d.trigger = SkillTrigger.Passive; d.dodge = 0.10f; d.showPopup = false; }),
            new Def("Counterstrike", "The next attack following a successful dodge deals 150% damage.",
                d => { d.trigger = SkillTrigger.OnDodge; d.duration = 5f; d.damageDealt = 0.50f; d.endsAfterNextHit = true; d.cooldown = 3f; }),
            new Def("First Blood", "The first successful attack of each battle deals double damage.",
                d => { d.trigger = SkillTrigger.Passive; d.condition = SkillCondition.FirstHitOfBattle; d.damageDealt = 1.0f; }),

            // ---- Rogue
            new Def("Opportunist", "Deals 20% additional damage against opponents below 30% health.",
                d => { d.trigger = SkillTrigger.Passive; d.condition = SkillCondition.TargetHealthBelow; d.conditionValue = 0.30f; d.damageDealt = 0.20f; d.showPopup = false; }),
            new Def("Dirty Fighting", "Attacks have a 10% chance to temporarily reduce an opponent's attack speed.",
                d => { d.trigger = SkillTrigger.OnHit; d.chance = 0.10f; d.appliesTo = SkillTarget.Target; d.duration = 4f; d.attackSpeed = -0.30f; d.cooldown = 3f; }),
            new Def("Backstab", "Deals additional damage when attacking an opponent targeting someone else.",
                d => { d.trigger = SkillTrigger.Passive; d.condition = SkillCondition.TargetTargetsOther; d.damageDealt = 0.25f; }),

            // ---- Paladin
            new Def("Sacred Conviction", "Deals 20% additional damage against undead.",
                d => { d.trigger = SkillTrigger.Passive; d.condition = SkillCondition.TargetUndead; d.damageDealt = 0.20f; d.showPopup = false; }),
            new Def("Divine Protection", "Upon falling below 30% health, reduces incoming damage by 30% for 5 seconds. Once per battle.",
                d => { d.trigger = SkillTrigger.HealthBelow; d.triggerValue = 0.30f; d.duration = 5f; d.damageTaken = -0.30f; d.maxUsesPerBattle = 1; }),
            new Def("Last Stand", "Survives an otherwise fatal attack with 1 HP. Once per battle.",
                d => { d.trigger = SkillTrigger.FatalDamage; d.maxUsesPerBattle = 1; d.topRankFatalLeavesHealth = 0.50f; }),
            new Def("Guardian's Oath", "Receives a defensive bonus while fighting alongside an ally.",
                d => { d.trigger = SkillTrigger.Passive; d.condition = SkillCondition.AllyNearby; d.conditionValue = 10f; d.damageTaken = -0.10f; d.showPopup = false; }),
            new Def("Purifying Strike", "Every fifth successful attack deals additional damage against undead.",
                d => { d.trigger = SkillTrigger.OnAttack; d.condition = SkillCondition.TargetUndead; d.everyNth = 5; d.damageDealt = 0.50f; }),

            // ---- the missing fifth skills of the earlier archetypes
            new Def("Elusive Presence", "Enemies are less likely to select the Ninja as their target in group battles.",
                d => { d.trigger = SkillTrigger.Passive; d.drawsAggro = 0.35f; d.showPopup = false; }),
            new Def("Fatal Precision", "Increased critical hit chance (+20 points) against isolated opponents.",
                d => { d.trigger = SkillTrigger.Passive; d.condition = SkillCondition.TargetIsolated; d.conditionValue = 8f; d.critChance = 0.20f; d.showPopup = false; }),
            new Def("Resourceful", "Picks up available weapons faster than other archetypes (+50% running speed to a weapon).",
                d => { d.trigger = SkillTrigger.Passive; d.pickupSpeed = 0.5f; d.showPopup = false; }),
            new Def("Cheap Shot", "The first attack against a new target has increased critical hit chance (+30 points).",
                d => { d.trigger = SkillTrigger.Passive; d.condition = SkillCondition.FirstAttackOnTarget; d.critChance = 0.30f; d.showPopup = false; }),
            new Def("Reinforced Chassis", "Reduces incoming critical damage by 30%.",
                d => { d.trigger = SkillTrigger.Passive; d.critDamageTaken = -0.30f; d.showPopup = false; }),
            new Def("Forgotten Technique", "Weapon proficiency contributes more to damage (+50% of the proficiency bonus).",
                d => { d.trigger = SkillTrigger.Passive; d.proficiencyDamage = 0.50f; d.showPopup = false; }),
            new Def("Predatory Instinct", "Prioritises wounded (below 50% health) living opponents in group encounters.",
                d => { d.trigger = SkillTrigger.Passive; d.condition = SkillCondition.TargetHealthBelow; d.conditionValue = 0.50f; d.alsoTargetLiving = true; d.targetPreference = -0.30f; d.topRankDamageDealt = 0.25f; d.showPopup = false; }),

            // ---- Robot One (the Automaton)
            new Def("Mechanical Body", "Immune to life-stealing effects.",
                d => { d.trigger = SkillTrigger.Passive; d.lifeStealImmune = true; d.showPopup = false; }),
            new Def("Emergency Repairs", "Upon falling below 25% health, gradually restores 15% maximum health (over 5 seconds). Once per battle.",
                d => { d.trigger = SkillTrigger.HealthBelow; d.triggerValue = 0.25f; d.duration = 5f; d.regenPerSecond = 0.03f; d.maxUsesPerBattle = 1; }),
            new Def("Combat Analysis", "Gains 2% additional damage for each successful attack against the same target, up to 20%.",
                d => { d.trigger = SkillTrigger.OnHit; d.duration = 10f; d.maxStacks = 10; d.stacksResetOnNewTarget = true; d.damageDealt = 0.02f; d.showPopup = false; }),
            new Def("Overclock", "Temporarily increases attack and movement speed when critically damaged (below 20% health). Once per battle.",
                d => { d.trigger = SkillTrigger.HealthBelow; d.triggerValue = 0.20f; d.duration = 6f; d.attackSpeed = 0.25f; d.moveSpeed = 0.15f; d.maxUsesPerBattle = 1; }),

            // ---- Skeleton Warrior
            new Def("Fleshless", "Immune to life-stealing effects.",
                d => { d.trigger = SkillTrigger.Passive; d.lifeStealImmune = true; d.showPopup = false; }),
            new Def("Deathless Endurance", "Reduces incoming physical damage by 10%.",
                d => { d.trigger = SkillTrigger.Passive; d.damageTaken = -0.10f; d.damageTakenIsArmour = true; d.showPopup = false; }),
            new Def("Reassemble", "Upon receiving fatal damage, has a small chance to recover with 15% health. Once per battle.",
                d => { d.trigger = SkillTrigger.FatalDamage; d.chance = 0.30f; d.maxUsesPerBattle = 1; d.fatalLeavesHealth = 0.15f; d.topRankChance = 0.50f; d.topRankFatalLeavesHealth = 0.25f; }),
            new Def("Tireless", "Gains increased attack speed during prolonged combat (+4% every 8 seconds, up to five times).",
                d => { d.trigger = SkillTrigger.Periodic; d.triggerValue = 8f; d.duration = 60f; d.maxStacks = 5; d.attackSpeed = 0.04f; d.showPopup = false; }),

            // ---- Tiefling
            new Def("Infernal Touch", "Successful attacks have a 15% chance to apply a small damage-over-time effect.",
                d => { d.trigger = SkillTrigger.OnHit; d.chance = 0.15f; d.appliesTo = SkillTarget.Target; d.duration = 4f; d.damageOverTime = 0.15f; d.cooldown = 3f; }),
            new Def("Hellish Retaliation", "Returns 5% of received melee damage to the attacker.",
                d => { d.trigger = SkillTrigger.Passive; d.reflect = 0.05f; }),
            new Def("Inner Flame", "Gains increased damage (+15%) while below 50% health.",
                d => { d.trigger = SkillTrigger.Passive; d.condition = SkillCondition.SelfHealthBelow; d.conditionValue = 0.50f; d.damageDealt = 0.15f; d.showPopup = false; }),
            new Def("Soul Resonance", "Gains a temporary attack bonus (+20% damage for 8 seconds) after defeating an opponent.",
                d => { d.trigger = SkillTrigger.OnKill; d.duration = 8f; d.damageDealt = 0.20f; }),

            // ---- Vampire
            new Def("Blood Thirst", "Recovers health equal to 10% of damage inflicted against living opponents.",
                d => { d.trigger = SkillTrigger.Passive; d.condition = SkillCondition.TargetLiving; d.lifeSteal = 0.10f; d.showPopup = false; }),
            new Def("Blood Frenzy", "Gains 20% attack speed when fighting a living opponent below 25% health.",
                d => { d.trigger = SkillTrigger.Passive; d.condition = SkillCondition.TargetHealthBelow; d.conditionValue = 0.25f; d.alsoTargetLiving = true; d.attackSpeed = 0.20f; d.showPopup = false; }),
            new Def("Sanguine Feast", "Recovers 20% maximum health upon killing a living opponent.",
                d => { d.trigger = SkillTrigger.OnKill; d.condition = SkillCondition.TargetLiving; d.healPercentMax = 0.20f; }),
            new Def("Ancient Blood", "Passively regenerates health during combat (0.4% maximum health per second).",
                d => { d.trigger = SkillTrigger.Passive; d.regenPerSecond = 0.004f; d.showPopup = false; }),

            // ---- Werewolf
            new Def("Beast Regeneration", "Regenerates 0.5% maximum health per second during combat.",
                d => { d.trigger = SkillTrigger.Passive; d.regenPerSecond = 0.005f; d.showPopup = false; }),
            new Def("Savage Claws", "Increased unarmed damage (+20%).",
                d => { d.trigger = SkillTrigger.Passive; d.condition = SkillCondition.SelfUnarmed; d.damageDealt = 0.20f; d.showPopup = false; }),
            new Def("Blood Scent", "Gains movement speed (+15%) when pursuing wounded opponents (below 50% health).",
                d => { d.trigger = SkillTrigger.Passive; d.condition = SkillCondition.TargetHealthBelow; d.conditionValue = 0.50f; d.moveSpeed = 0.15f; d.showPopup = false; }),
            new Def("Feral Rage", "Gains increased attack speed (+20%) below 50% health.",
                d => { d.trigger = SkillTrigger.Passive; d.condition = SkillCondition.SelfHealthBelow; d.conditionValue = 0.50f; d.attackSpeed = 0.20f; d.showPopup = false; }),
            new Def("Predator's Feast", "Recovers 10% maximum health upon killing a living opponent.",
                d => { d.trigger = SkillTrigger.OnKill; d.condition = SkillCondition.TargetLiving; d.healPercentMax = 0.10f; }),

            // ---- Fallen Paladin
            new Def("Profaned Conviction", "Deals 20% additional damage against living opponents.",
                d => { d.trigger = SkillTrigger.Passive; d.condition = SkillCondition.TargetLiving; d.damageDealt = 0.20f; d.showPopup = false; }),
            new Def("Corrupted Protection", "Below 30% health, gains increased damage (+25%) instead of damage resistance.",
                d => { d.trigger = SkillTrigger.Passive; d.condition = SkillCondition.SelfHealthBelow; d.conditionValue = 0.30f; d.damageDealt = 0.25f; d.showPopup = false; }),
            new Def("Blackened Blade", "Successful attacks have a 20% chance to suppress the target's healing and regeneration for 4 seconds.",
                d => { d.trigger = SkillTrigger.OnHit; d.chance = 0.20f; d.appliesTo = SkillTarget.Target; d.duration = 4f; d.healingTaken = -1f; d.cooldown = 3f; }),
            new Def("Oathbreaker", "Deals 25% additional damage against Paladins.",
                d => { d.trigger = SkillTrigger.Passive; d.condition = SkillCondition.TargetModelMark; d.conditionText = "Paladin_with"; d.damageDealt = 0.25f; d.showPopup = false; }),
            new Def("Defiance of Death", "Survives an otherwise fatal attack with 20% health, but then burns (2.5% maximum health per second for 6 seconds). Once per battle.",
                d => { d.trigger = SkillTrigger.FatalDamage; d.maxUsesPerBattle = 1; d.fatalLeavesHealth = 0.20f; d.duration = 6f; d.selfDamagePerSecond = 0.025f; d.topRankFatalLeavesHealth = 0.50f; }),

            // ---- Caveman
            new Def("Primal Strength", "Deals 20% additional damage with unarmed attacks and blunt weapons.",
                d => { d.trigger = SkillTrigger.Passive; d.condition = SkillCondition.SelfBluntOrUnarmed; d.damageDealt = 0.20f; d.showPopup = false; }),
            new Def("Wild Swing", "Attacks have a 25% chance to deal considerably more (up to +60%) or less (down to -40%) damage than normal.",
                d => { d.trigger = SkillTrigger.OnAttack; d.chance = 0.25f; d.damageDealt = 0.60f; d.damageSpread = 0.40f; d.cooldown = 3f; }),
            new Def("Survival Instinct", "Gains increased dodge chance (+15 points) below 25% health.",
                d => { d.trigger = SkillTrigger.Passive; d.condition = SkillCondition.SelfHealthBelow; d.conditionValue = 0.25f; d.dodge = 0.15f; d.showPopup = false; }),
            new Def("Primitive Fury", "Gains increased damage (+25% for 6 seconds) after receiving a critical hit.",
                d => { d.trigger = SkillTrigger.OnCritTaken; d.duration = 6f; d.damageDealt = 0.25f; d.cooldown = 3f; }),
            new Def("Natural Toughness", "Gains 15% additional maximum health.",
                d => { d.trigger = SkillTrigger.Passive; d.maxHealth = 0.15f; d.showPopup = false; }),

            // ---- Necromancer
            new Def("Death Affinity", "Deals 15% additional damage against living opponents.",
                d => { d.trigger = SkillTrigger.Passive; d.condition = SkillCondition.TargetLiving; d.damageDealt = 0.15f; d.showPopup = false; }),
            new Def("Withering Touch", "Successful attacks (25% chance) temporarily reduce the target's damage by 20% for 4 seconds.",
                d => { d.trigger = SkillTrigger.OnHit; d.chance = 0.25f; d.appliesTo = SkillTarget.Target; d.duration = 4f; d.damageDealt = -0.20f; d.cooldown = 3f; }),
            new Def("Soul Harvest", "Recovers 6% maximum health whenever another combatant dies nearby.",
                d => { d.trigger = SkillTrigger.OnNearbyDeath; d.radiusHeights = 12f; d.healPercentMax = 0.06f; d.cooldown = 1f; }),
            new Def("Undead Communion", "Nearby allied undead gain 15% more damage.",
                d => { d.trigger = SkillTrigger.Periodic; d.triggerValue = 1f; d.appliesTo = SkillTarget.Allies; d.condition = SkillCondition.TargetUndead; d.duration = 1.6f; d.damageDealt = 0.15f; d.radiusHeights = 12f; d.showPopup = false; }),
            new Def("Curse of Mortality", "Attacks (25% chance) halve the effectiveness of the target's healing for 5 seconds.",
                d => { d.trigger = SkillTrigger.OnHit; d.chance = 0.25f; d.appliesTo = SkillTarget.Target; d.duration = 5f; d.healingTaken = -0.5f; d.cooldown = 3f; }),

            // ---- Skeleton Minion
            new Def("Strength in Numbers", "Gains 5% additional damage for each allied Skeleton Minion nearby (up to 6).",
                d => { d.trigger = SkillTrigger.Passive; d.perAllySameModel = true; d.maxCount = 6; d.damageDealt = 0.05f; d.showPopup = false; }),
            new Def("Mindless Obedience", "Immune to future fear or morale-related effects. (There are none in the game yet.)",
                d => { d.trigger = SkillTrigger.Passive; d.immuneToFear = true; d.showPopup = false; }),
            new Def("Lingering Death", "Continues fighting for 4 seconds after receiving otherwise fatal damage. Once per battle.",
                d => { d.trigger = SkillTrigger.FatalDamage; d.maxUsesPerBattle = 1; d.fatalGraceSeconds = 4f; d.topRankFatalGraceSeconds = 6f; }),
            new Def("Brittle Bones", "Receives 25% additional damage from blunt weapons and fists.",
                d => { d.trigger = SkillTrigger.Passive; d.damageTakenBlunt = 0.25f; d.showPopup = false; }),

            // ---- Skeleton Rogue
            new Def("Silent Death", "Deals additional damage (+50%) with its first successful attack.",
                d => { d.trigger = SkillTrigger.Passive; d.condition = SkillCondition.FirstHitOfBattle; d.damageDealt = 0.50f; }),
            new Def("Grave Ambush", "Deals 25% additional damage against distracted opponents.",
                d => { d.trigger = SkillTrigger.Passive; d.condition = SkillCondition.TargetTargetsOther; d.damageDealt = 0.25f; }),
            new Def("Unnatural Reflexes", "Increased dodge chance (+10 points).",
                d => { d.trigger = SkillTrigger.Passive; d.dodge = 0.10f; d.showPopup = false; }),
            new Def("Bone Counter", "Gains a temporary damage bonus (+30% on the next hit) after successfully dodging an attack.",
                d => { d.trigger = SkillTrigger.OnDodge; d.duration = 5f; d.damageDealt = 0.30f; d.endsAfterNextHit = true; d.cooldown = 3f; }),

            // ---- Black Knight
            new Def("Heavy Armour", "Reduces incoming physical damage by 20%.",
                d => { d.trigger = SkillTrigger.Passive; d.damageTaken = -0.20f; d.damageTakenIsArmour = true; d.showPopup = false; }),
            new Def("Crushing Blow", "Every fourth successful attack deals 150% damage.",
                d => { d.trigger = SkillTrigger.OnAttack; d.everyNth = 4; d.damageDealt = 0.50f; }),
            new Def("Unstoppable", "Immune to most staggering and knockback effects (flinches 80% shorter, very hard to interrupt).",
                d => { d.trigger = SkillTrigger.Passive; d.staggerReduction = 0.80f; d.poise = 0.50f; d.showPopup = false;  d.topRankUnflinching = true;}),
            new Def("Martial Supremacy", "Gains 20% increased damage against opponents with inferior weapon proficiency.",
                d => { d.trigger = SkillTrigger.Passive; d.condition = SkillCondition.SelfBetterProficiency; d.damageDealt = 0.20f; d.showPopup = false; }),
            new Def("Unbroken Resolve", "Gains increased damage resistance (-25% damage taken) below 25% health.",
                d => { d.trigger = SkillTrigger.Passive; d.condition = SkillCondition.SelfHealthBelow; d.conditionValue = 0.25f; d.damageTaken = -0.25f; d.showPopup = false; }),

            // ---- Clanker
            new Def("Reinforced Plating", "Reduces incoming damage from ordinary attacks by 15%.",
                d => { d.trigger = SkillTrigger.Passive; d.damageTaken = -0.15f; d.damageTakenIsArmour = true; d.showPopup = false; }),
            new Def("Hydraulic Strike", "Periodically (every fifth attack) performs an attack dealing double damage.",
                d => { d.trigger = SkillTrigger.OnAttack; d.everyNth = 5; d.damageDealt = 1.0f; }),
            new Def("Overheating", "Gains attack speed over time (+5% every 5 seconds, up to six times), but at the top it begins taking damage from overheating.",
                d => { d.trigger = SkillTrigger.Periodic; d.triggerValue = 5f; d.duration = 600f; d.maxStacks = 6; d.attackSpeed = 0.05f; d.selfDamagePerSecond = 0.015f; d.selfDamageOnlyAtMaxStacks = true; d.showPopup = false; }),
            new Def("Emergency Protocol", "Below 20% health, exchanges damage resistance (+20% damage taken) for increased damage output (+40%).",
                d => { d.trigger = SkillTrigger.Passive; d.condition = SkillCondition.SelfHealthBelow; d.conditionValue = 0.20f; d.damageDealt = 0.40f; d.damageTaken = 0.20f; d.showPopup = false; }),

            // ---- Frost Golem
            new Def("Frozen Core", "Immune to life-stealing effects.",
                d => { d.trigger = SkillTrigger.Passive; d.lifeStealImmune = true; d.showPopup = false; }),
            new Def("Chilling Presence", "Nearby opponents suffer a 15% reduction in attack speed.",
                d => { d.trigger = SkillTrigger.Periodic; d.triggerValue = 1f; d.appliesTo = SkillTarget.Enemies; d.duration = 1.6f; d.attackSpeed = -0.15f; d.radiusHeights = 8f; d.showPopup = false; }),
            new Def("Freezing Strike", "Successful attacks temporarily reduce the target's movement speed (-30% for 2.5 seconds).",
                d => { d.trigger = SkillTrigger.OnHit; d.appliesTo = SkillTarget.Target; d.duration = 2.5f; d.moveSpeed = -0.30f; d.cooldown = 2f; }),
            new Def("Ice Armour", "Begins combat with a temporary shield equal to 20% maximum health.",
                d => { d.trigger = SkillTrigger.BattleStart; d.shieldPercentMax = 0.20f; }),
            new Def("Shattering Body", "Receives 30% additional damage from blunt weapons and fists.",
                d => { d.trigger = SkillTrigger.Passive; d.damageTakenBlunt = 0.30f; d.showPopup = false; }),

            // ---- Skeleton Golem
            new Def("Bone Fortress", "Increased resistance (-20% damage) to slashing and piercing weapons.",
                d => { d.trigger = SkillTrigger.Passive; d.damageTakenSharp = -0.20f; d.showPopup = false; }),
            new Def("Bone Reconstruction", "Regenerates 3% maximum health every 5 seconds during combat.",
                d => { d.trigger = SkillTrigger.Periodic; d.triggerValue = 5f; d.healPercentMax = 0.03f; d.showPopup = false; }),
            new Def("Harvest Remains", "Recovers 8% maximum health whenever another undead combatant dies nearby.",
                d => { d.trigger = SkillTrigger.OnNearbyDeath; d.condition = SkillCondition.TargetUndead; d.radiusHeights = 12f; d.healPercentMax = 0.08f; d.cooldown = 1f; }),
            new Def("Deathly Presence", "Nearby living opponents deal 10% less damage.",
                d => { d.trigger = SkillTrigger.Periodic; d.triggerValue = 1f; d.appliesTo = SkillTarget.Enemies; d.condition = SkillCondition.TargetLiving; d.duration = 1.6f; d.damageDealt = -0.10f; d.radiusHeights = 8f; d.showPopup = false; }),

            // ==== Expansion archetypes (unique ids with an archetype prefix; the name is what the player sees)
            // ---- Farmer (Male_Farmer and Female_Farmer share these)
            new Def("Farmer_HeartyMeal", "A Hearty Meal", "When first engaging an opponent, eats a hearty meal: 20% less damage taken and regenerates 5% maximum health per second for 3 seconds.",
                d => { d.trigger = SkillTrigger.FirstEngagement; d.appliesTo = SkillTarget.Self; d.duration = 3f; d.damageTaken = -0.20f; d.regenPerSecond = 0.05f; d.regenGroup = "Farmer_Meal"; d.maxUsesPerBattle = 1; },
                "Farmer_HeartyMeal"),
            new Def("Farmer_HardDaysWork", "Hard Day's Work", "Years of labour in the fields grant 20% additional maximum health.",
                d => { d.trigger = SkillTrigger.Passive; d.maxHealth = 0.20f; d.showPopup = false; }),
            new Def("Farmer_HarvestSeason", "Harvest Season", "Deals 25% additional damage with polearms and pitchforks.",
                d => { d.trigger = SkillTrigger.Passive; d.condition = SkillCondition.SelfWeaponCategory; d.weaponCategory = Weaponary.WeaponCategory.Polearm; d.damageDealt = 0.25f; d.showPopup = false; }),
            new Def("Farmer_EmergencyRations", "Emergency Rations", "Once per battle, upon falling below 25% health, immediately restores 25% maximum health.",
                d => { d.trigger = SkillTrigger.HealthBelow; d.triggerValue = 0.25f; d.healPercentMax = 0.25f; d.maxUsesPerBattle = 1; },
                "Farmer_Rations"),
            new Def("Farmer_GetOffMyLand", "Get Off My Land!", "Against a larger opponent, deals 30% additional damage and takes 15% less damage from it.",
                d => { d.trigger = SkillTrigger.Passive; d.condition = SkillCondition.TargetLarger; d.damageDealt = 0.30f; d.damageTaken = -0.15f; d.popupCooldown = 4f; }),

            // ---- 4GTN
            new Def("4GTN_ForgottenTechnique", "Forgotten Technique", "Every third successful attack deals 200% damage and ignores 50% of the opponent's armour.",
                d => { d.trigger = SkillTrigger.OnAttack; d.everyNth = 3; d.damageDealt = 1.0f; d.armourPenetration = 0.5f; d.popupCooldown = 2f; }),
            new Def("4GTN_PerfectPrecision", "Perfect Precision", "Each consecutive hit on the same opponent grants 5 percentage points of critical hit chance, up to five times. Resets when changing target or when combat ends.",
                d => { d.trigger = SkillTrigger.OnHit; d.duration = 30f; d.maxStacks = 5; d.critChance = 0.05f; d.stacksResetOnNewTarget = true; d.showPopup = false; }),
            new Def("4GTN_CalculatedCounter", "Calculated Counter", "After a successful dodge or parry, the next successful attack deals 75% additional damage. Does not stack.",
                d => { d.trigger = SkillTrigger.OnDodge; d.alsoOnBlock = true; d.duration = 5f; d.endsAfterNextHit = true; d.damageDealt = 0.75f; d.maxStacks = 1; }),
            new Def("4GTN_SilentMotion", "Silent Motion", "At the start of combat, gains 40% movement speed and 20% attack speed for 2 seconds.",
                d => { d.trigger = SkillTrigger.BattleStart; d.duration = 2f; d.moveSpeed = 0.40f; d.attackSpeed = 0.20f; d.maxUsesPerBattle = 1; }),
            new Def("4GTN_TheForgottenOne", "The Forgotten One", "Once per encounter, upon falling below 25% health, takes 50% less damage and deals 50% additional damage for 2 seconds.",
                d => { d.trigger = SkillTrigger.HealthBelow; d.triggerValue = 0.25f; d.maxUsesPerBattle = 1; d.duration = 2f; d.damageTaken = -0.50f; d.damageDealt = 0.50f; }),

            // ---- Orc Brute
            new Def("OrcBrute_BrutalOverpower", "Brutal Overpower", "Every third attack deals 175% damage and staggers the opponent for 0.5 seconds.",
                d => { d.trigger = SkillTrigger.OnAttack; d.everyNth = 3; d.damageDealt = 0.75f; d.staggerSeconds = 0.5f; d.popupCooldown = 2f; }),
            new Def("OrcBrute_ThickHide", "Thick Hide", "Reduces incoming physical damage by 15%.",
                d => { d.trigger = SkillTrigger.Passive; d.damageTaken = -0.15f; d.damageTakenIsArmour = true; d.showPopup = false; }),
            new Def("OrcBrute_BannerOfConquest", "Banner of Conquest", "When first engaging an opponent, plants a war banner: the Brute and nearby allies deal 25% additional damage for 3 seconds.",
                d => { d.trigger = SkillTrigger.FirstEngagement; d.appliesTo = SkillTarget.Allies; d.radiusHeights = 10f; d.duration = 3f; d.damageDealt = 0.25f; d.maxUsesPerBattle = 1; },
                "OrcBrute_Banner"),
            new Def("OrcBrute_BloodAndFury", "Blood and Fury", "Deals 10% additional damage for every 20% of maximum health missing.",
                d => { d.trigger = SkillTrigger.Passive; d.perMissingHealthStep = 0.20f; d.damageDealt = 0.10f; d.showPopup = false; }),
            new Def("OrcBrute_CrushingCharge", "Crushing Charge", "The first successful attack of the encounter deals 150% damage and staggers the opponent for 0.5 seconds.",
                d => { d.trigger = SkillTrigger.OnAttack; d.condition = SkillCondition.FirstHitOfBattle; d.damageDealt = 0.50f; d.staggerSeconds = 0.5f; }),

            // ---- Cleric
            new Def("Cleric_DivineIntervention", "Divine Intervention", "Once per encounter, when the Cleric or an ally falls below 30% health, heals that fighter for 30% of their maximum health.",
                d => { d.trigger = SkillTrigger.AllyHealthBelow; d.triggerValue = 0.30f; d.appliesTo = SkillTarget.LowestHealthAlly; d.radiusHeights = 30f; d.healPercentMax = 0.30f; d.maxUsesPerBattle = 1; }),
            new Def("Cleric_SmiteTheUnholy", "Smite the Unholy", "Deals 30% additional damage against undead and demonic opponents.",
                d => { d.trigger = SkillTrigger.Passive; d.condition = SkillCondition.TargetCreature; d.creatureTags = CreatureTag.Undead | CreatureTag.Demonic; d.damageDealt = 0.30f; d.popupCooldown = 5f; }),
            new Def("Cleric_Consecration", "Consecration", "When an opponent first comes within reach, and every 8 seconds after, consecrates the ground: opponents nearby take 30% of normal attack damage per second for 3 seconds.",
                d => { d.trigger = SkillTrigger.EnemyInMelee; d.cooldown = 8f; d.duration = 3f; d.areaDamagePerSecond = 0.30f; d.areaRadiusHeights = 1.5f; },
                "Cleric_Font"),
            new Def("Cleric_BlessingOfProtection", "Blessing of Protection", "At the start of combat, the Cleric and allies receive a shield of 15% of their own maximum health. It lasts until it is used up or the encounter ends.",
                d => { d.trigger = SkillTrigger.BattleStart; d.appliesTo = SkillTarget.Allies; d.radiusHeights = 30f; d.shieldPercentMax = 0.15f; d.maxUsesPerBattle = 1; }),
            new Def("Cleric_SacredRestoration", "Sacred Restoration", "Every 3 seconds, heals the living ally with the lowest health (the Cleric included) for 10% of their maximum health.",
                d => { d.trigger = SkillTrigger.Periodic; d.triggerValue = 3f; d.appliesTo = SkillTarget.LowestHealthAlly; d.radiusHeights = 30f; d.healPercentMax = 0.10f; d.popupCooldown = 6f; }),

            // ---- Engineer
            new Def("Engineer_DeployTurret", "Deploy Turret", "At the start of combat, deploys a turret that shoots the nearest opponent every 0.75 seconds for 35% of the Engineer's normal damage. It lasts 5 seconds.",
                d => { d.trigger = SkillTrigger.BattleStart; d.maxUsesPerBattle = 1; d.summonDuration = 5f; d.summonInterval = 0.75f; d.summonDamageShare = 0.35f; d.summonRangeHeights = 6f; },
                null, "Engineer_Turret"),
            new Def("Engineer_ImprovisedEngineering", "Improvised Engineering", "Gains 15% attack speed, and the turret deals 25% additional damage.",
                d => { d.trigger = SkillTrigger.Passive; d.attackSpeed = 0.15f; d.summonDamage = 0.25f; d.showPopup = false; }),
            new Def("Engineer_EmergencyRepairs", "Emergency Repairs", "Once per encounter, upon falling below 40% health, restores 25% of maximum health over 1 second.",
                d => { d.trigger = SkillTrigger.HealthBelow; d.triggerValue = 0.40f; d.maxUsesPerBattle = 1; d.duration = 1f; d.regenPerSecond = 0.25f; d.regenGroup = "Engineer_Repairs"; }),
            new Def("Engineer_Overclock", "Overclock", "When first engaging an opponent, the Engineer and the turret gain 50% attack speed for 2 seconds.",
                d => { d.trigger = SkillTrigger.FirstEngagement; d.maxUsesPerBattle = 1; d.duration = 2f; d.attackSpeed = 0.50f; d.summonAttackSpeed = 0.50f; }),
            new Def("Engineer_ConcussiveBlast", "Concussive Blast", "When an opponent comes within reach, a blast deals 100% of normal damage to opponents nearby and staggers them for 0.5 seconds. Cooldown 3 seconds.",
                d => { d.trigger = SkillTrigger.EnemyInMelee; d.cooldown = 3f; d.areaDamage = 1.0f; d.areaRadiusHeights = 1.5f; d.staggerSeconds = 0.5f; }),

            // ---- Lorekeeper
            new Def("Lorekeeper_KnowledgeIsPower", "Knowledge Is Power", "Fights better against archetypes the Codex knows. Discovered: +5% damage. Some lore: +10% damage, 5% less damage taken. Lore complete: +20% damage, 10% less damage taken. Fully researched: +30% damage, 20% less damage taken.",
                d => { d.trigger = SkillTrigger.Passive; d.codexKnowledge = true; d.popupCooldown = 8f; }),
            new Def("Lorekeeper_ExposeWeakness", "Expose Weakness", "Each hit exposes a weakness: the opponent takes 5% more damage from all sources, stacking up to five times, for the rest of the encounter.",
                d => { d.trigger = SkillTrigger.OnHit; d.appliesTo = SkillTarget.Target; d.duration = 60f; d.maxStacks = 5; d.damageTaken = 0.05f; d.popupCooldown = 5f; }),
            new Def("Lorekeeper_Foreknowledge", "Foreknowledge", "The first successful attack against the Lorekeeper in each encounter deals 75% less damage.",
                d => { d.trigger = SkillTrigger.Passive; d.firstHitTakenReduction = 0.75f; d.showPopup = false; }),
            new Def("Lorekeeper_AncientWords", "Ancient Words", "When first engaging an opponent, speaks ancient words: the nearest opponent deals 25% less damage and attacks 25% slower for 2 seconds.",
                d => { d.trigger = SkillTrigger.FirstEngagement; d.appliesTo = SkillTarget.NearestEnemy; d.maxUsesPerBattle = 1; d.duration = 2f; d.damageDealt = -0.25f; d.attackSpeed = -0.25f; }),
            new Def("Lorekeeper_ScholarOfTheArena", "Scholar of the Arena", "Adds 20 percentage points to the chance of a Codex fragment after each won encounter (at most 100%). Lore is still revealed before stats.",
                d => { d.trigger = SkillTrigger.Passive; d.codexFragmentChance = 0.20f; d.showPopup = false; }),

            // ---- Monstrosity
            new Def("Monstrosity_UnnaturalConstitution", "Unnatural Constitution", "Gains 40% additional maximum health, but moves 15% slower.",
                d => { d.trigger = SkillTrigger.Passive; d.maxHealth = 0.40f; d.moveSpeed = -0.15f; d.showPopup = false; }),
            new Def("Monstrosity_AbominableRegeneration", "Abominable Regeneration", "Below 50% health, regenerates 5% of maximum health per second.",
                d => { d.trigger = SkillTrigger.Passive; d.condition = SkillCondition.SelfHealthBelow; d.conditionValue = 0.50f; d.regenPerSecond = 0.05f; d.regenGroup = "Monstrosity_Regen"; d.showPopup = false; }),
            new Def("Monstrosity_BehindTheBarnDoor", "Behind the Barn Door", "While holding a shield, takes 30% less damage from attacks from the front.",
                d => { d.trigger = SkillTrigger.Passive; d.condition = SkillCondition.AttackerInFront; d.conditionValue = 60f; d.damageTaken = -0.30f; d.showPopup = false; }),
            new Def("Monstrosity_Earthshaker", "Earthshaker", "Once per encounter, when an opponent first comes within reach, a shockwave deals 75% of normal damage to opponents nearby and staggers them for 0.5 seconds.",
                d => { d.trigger = SkillTrigger.EnemyInMelee; d.maxUsesPerBattle = 1; d.areaDamage = 0.75f; d.areaRadiusHeights = 1.5f; d.staggerSeconds = 0.5f; }),
            new Def("Monstrosity_TooAngryToDie", "Too Angry to Die", "Once per encounter, survives a fatal attack with 1 health and cannot be harmed for 1 second.",
                d => { d.trigger = SkillTrigger.FatalDamage; d.maxUsesPerBattle = 1; d.immunitySeconds = 1f; }),

            // ---- Space Ranger
            new Def("SpaceRanger_JetpackEvasion", "Jetpack Evasion", "When an opponent comes within reach, boosts away with the jetpack, taking 50% less damage during the move. Cooldown 3 seconds.",
                d => { d.trigger = SkillTrigger.EnemyInMelee; d.cooldown = 3f; d.duration = 0.45f; d.damageTaken = -0.50f; d.repositionHeights = 1.5f; }),
            new Def("SpaceRanger_EnergyShield", "Energy Shield", "At the start of combat, gains a shield of 25% of maximum health. It lasts until it is used up or the encounter ends.",
                d => { d.trigger = SkillTrigger.BattleStart; d.maxUsesPerBattle = 1; d.shieldPercentMax = 0.25f; }),
            new Def("SpaceRanger_TargetingComputer", "Targeting Computer", "While using a ranged weapon, gains 15 percentage points of critical hit chance.",
                d => { d.trigger = SkillTrigger.Passive; d.condition = SkillCondition.SelfRangedWeapon; d.critChance = 0.15f; d.showPopup = false; }),
            new Def("SpaceRanger_OverchargedWeaponry", "Overcharged Weaponry", "Every third attack deals 175% damage and ignores 30% of the opponent's armour.",
                d => { d.trigger = SkillTrigger.OnAttack; d.everyNth = 3; d.damageDealt = 0.75f; d.armourPenetration = 0.3f; d.popupCooldown = 2f; }),
            new Def("SpaceRanger_CloseQuartersProtocol", "Close Quarters Protocol", "While using a melee weapon, gains 30% attack speed and takes 15% less damage.",
                d => { d.trigger = SkillTrigger.Passive; d.condition = SkillCondition.SelfMeleeWeapon; d.attackSpeed = 0.30f; d.damageTaken = -0.15f; d.showPopup = false; }),
        };

        // archetype model id -> skills in order; the bool = innate (the two recommended starting skills)
        static readonly KeyValuePair<string, KeyValuePair<string, bool>[]>[] Archetypes =
        {
            Arch("OrcRaider", "Orcish Constitution", true, "Warrior's Momentum", true, "Thick Skin", false, "War Cry", false, "Relentless Assault", false),
            Arch("Barbarian", "Blood Rage", true, "Frenzy", true, "Unyielding", false, "Brutal Strike", false, "Battle Hunger", false),
            Arch("Ninja", "Shadow Step", true, "Counterstrike", true, "First Blood", false, "Elusive Presence", false, "Fatal Precision", false),
            Arch("RogueHooded", "Opportunist", true, "Backstab", true, "Dirty Fighting", false, "Resourceful", false, "Cheap Shot", false),
            Arch("Paladin_with_Helmet", "Sacred Conviction", true, "Divine Protection", true, "Last Stand", false, "Guardian's Oath", false, "Purifying Strike", false),
            Arch("Robot_One", "Mechanical Body", true, "Combat Analysis", true, "Emergency Repairs", false, "Overclock", false, "Reinforced Chassis", false),
            Arch("Skeleton_Warrior", "Fleshless", true, "Reassemble", true, "Deathless Endurance", false, "Tireless", false, "Forgotten Technique", false),
            Arch("Tiefling", "Infernal Touch", true, "Hellish Retaliation", true, "Inner Flame", false, "Soul Resonance", false),
            Arch("Vampire", "Blood Thirst", true, "Blood Frenzy", true, "Sanguine Feast", false, "Ancient Blood", false, "Predatory Instinct", false),
            Arch("Werewolf_Wolf", "Beast Regeneration", true, "Savage Claws", true, "Blood Scent", false, "Feral Rage", false, "Predator's Feast", false),
            Arch("Fallen_Paladin", "Profaned Conviction", true, "Blackened Blade", true, "Corrupted Protection", false, "Oathbreaker", false, "Defiance of Death", false),
            Arch("Caveman", "Primal Strength", true, "Wild Swing", true, "Survival Instinct", false, "Primitive Fury", false, "Natural Toughness", false),
            Arch("Necromancer", "Withering Touch", true, "Soul Harvest", true, "Death Affinity", false, "Undead Communion", false, "Curse of Mortality", false),
            Arch("Skeleton_Minion", "Fleshless", true, "Strength in Numbers", true, "Mindless Obedience", false, "Lingering Death", false, "Brittle Bones", false),
            Arch("Skeleton_Rogue", "Fleshless", true, "Grave Ambush", true, "Silent Death", false, "Unnatural Reflexes", false, "Bone Counter", false),
            Arch("BlackKnight", "Heavy Armour", true, "Crushing Blow", true, "Unstoppable", false, "Martial Supremacy", false, "Unbroken Resolve", false),
            Arch("Clanker", "Mechanical Body", true, "Overheating", true, "Reinforced Plating", false, "Hydraulic Strike", false, "Emergency Protocol", false),
            Arch("FrostGolem", "Chilling Presence", true, "Ice Armour", true, "Frozen Core", false, "Freezing Strike", false, "Shattering Body", false),
            Arch("Skeleton_Golem", "Bone Fortress", true, "Harvest Remains", true, "Fleshless", false, "Bone Reconstruction", false, "Deathly Presence", false),
            // ---- Expansion (one entry per archetype: any of its models finds the shared archetype asset)
            Arch("Male_Farmer", "Farmer_HeartyMeal", true, "Farmer_HardDaysWork", true, "Farmer_HarvestSeason", false, "Farmer_EmergencyRations", false, "Farmer_GetOffMyLand", false),
            Arch("4GTN", "4GTN_ForgottenTechnique", true, "4GTN_PerfectPrecision", true, "4GTN_CalculatedCounter", false, "4GTN_SilentMotion", false, "4GTN_TheForgottenOne", false),
            Arch("OrcBrute", "OrcBrute_BrutalOverpower", true, "OrcBrute_ThickHide", true, "OrcBrute_BannerOfConquest", false, "OrcBrute_BloodAndFury", false, "OrcBrute_CrushingCharge", false),
            Arch("Cleric", "Cleric_DivineIntervention", true, "Cleric_SmiteTheUnholy", true, "Cleric_Consecration", false, "Cleric_BlessingOfProtection", false, "Cleric_SacredRestoration", false),
            Arch("Engineer", "Engineer_DeployTurret", true, "Engineer_ImprovisedEngineering", true, "Engineer_EmergencyRepairs", false, "Engineer_Overclock", false, "Engineer_ConcussiveBlast", false),
            Arch("Lorekeeper", "Lorekeeper_KnowledgeIsPower", true, "Lorekeeper_ExposeWeakness", true, "Lorekeeper_Foreknowledge", false, "Lorekeeper_AncientWords", false, "Lorekeeper_ScholarOfTheArena", false),
            Arch("Monstrosity", "Monstrosity_UnnaturalConstitution", true, "Monstrosity_AbominableRegeneration", true, "Monstrosity_BehindTheBarnDoor", false, "Monstrosity_Earthshaker", false, "Monstrosity_TooAngryToDie", false),
            Arch("SpaceRanger", "SpaceRanger_JetpackEvasion", true, "SpaceRanger_EnergyShield", true, "SpaceRanger_TargetingComputer", false, "SpaceRanger_OverchargedWeaponry", false, "SpaceRanger_CloseQuartersProtocol", false),
        };

        static KeyValuePair<string, KeyValuePair<string, bool>[]> Arch(string modelId, params object[] pairs)
        {
            var list = new List<KeyValuePair<string, bool>>();
            for (int i = 0; i + 1 < pairs.Length; i += 2) list.Add(new KeyValuePair<string, bool>((string)pairs[i], (bool)pairs[i + 1]));
            return new KeyValuePair<string, KeyValuePair<string, bool>[]>(modelId, list.ToArray());
        }

        [MenuItem("Tools/Kaiju/Skills/Create Skills")]
        public static void Create() { Run(false); }

        [MenuItem("Tools/Kaiju/Skills/Reset Skill Values To Defaults")]
        public static void Reset()
        {
            if (!EditorUtility.DisplayDialog("Reset skill values", "This overwrites the numbers of ALL skills made by this tool with the starting values (anything you balanced by hand is lost). Continue?", "Reset", "Cancel")) return;
            Run(true);
        }

        static void Run(bool overwrite)
        {
            EnsureFolder("Assets/Data");
            EnsureFolder("Assets/Data/Skills");
            EnsureFolder(Folder);

            var icons = AssetDatabase.LoadAssetAtPath<SkillIconLibrary>(IconLibraryPath);
            var made = new Dictionary<string, SkillDefinition>();
            int created = 0, iconsSet = 0, noIcon = 0, propsSet = 0;
            var propNotes = new List<string>();

            foreach (var def in Defs)
            {
                string path = Folder + "/" + def.id.Replace("'", "").Replace(" ", "") + ".asset";
                var asset = AssetDatabase.LoadAssetAtPath<SkillDefinition>(path);
                bool isNew = asset == null;
                if (isNew)
                {
                    asset = ScriptableObject.CreateInstance<SkillDefinition>();
                    AssetDatabase.CreateAsset(asset, path);
                    created++;
                }
                if (isNew || overwrite)
                {
                    asset.skillId = def.id;
                    asset.displayName = string.IsNullOrEmpty(def.name) ? def.id : def.name;
                    asset.description = def.desc;
                    ResetNumbers(asset);
                    def.set(asset);
                }
                if (asset.icon == null && icons != null)
                {
                    var sprite = icons.Find(def.id);
                    if (sprite != null) { asset.icon = sprite; iconsSet++; } else noIcon++;
                }
                if (asset.effectProp == null && !string.IsNullOrEmpty(def.prop))
                {
                    var prop = ExpansionEffectProps.Get(def.prop, propNotes);
                    if (prop != null) { asset.effectProp = prop; propsSet++; }
                }
                if (asset.summonPrefab == null && !string.IsNullOrEmpty(def.summon))
                {
                    var summon = ExpansionEffectProps.Get(def.summon, propNotes);
                    if (summon != null) { asset.summonPrefab = summon; propsSet++; }
                }
                EditorUtility.SetDirty(asset);
                made[def.id] = asset;
            }

            var problems = new List<string>();
            int linked = 0;
            var archGuids = AssetDatabase.FindAssets("t:ArchetypeDefinition");
            foreach (var entry in Archetypes)
            {
                ArchetypeDefinition arch = null;
                foreach (var g in archGuids)
                {
                    var a = AssetDatabase.LoadAssetAtPath<ArchetypeDefinition>(AssetDatabase.GUIDToAssetPath(g));
                    if (a != null && a.AppliesTo(entry.Key)) { arch = a; break; }
                }
                if (arch == null) { problems.Add("No archetype asset for model '" + entry.Key + "' (run Tools > Kaiju > Book > Set Up Codex first)."); continue; }

                if (arch.skills == null) arch.skills = new List<ArchetypeSkill>();
                foreach (var kv in entry.Value)
                {
                    SkillDefinition skill;
                    if (!made.TryGetValue(kv.Key, out skill)) continue;
                    int at = arch.skills.FindIndex(x => x.skill == skill);
                    var item = new ArchetypeSkill { skill = skill, innate = kv.Value };
                    if (at < 0) { arch.skills.Add(item); linked++; }
                    else if (overwrite) arch.skills[at] = item;
                }
                EditorUtility.SetDirty(arch);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Skills] " + created + " skill assets created, " + iconsSet + " icons filled in" + (icons == null ? " (no Skill Icon Library found at " + IconLibraryPath + ")" : noIcon > 0 ? " (" + noIcon + " without an icon)" : "") +
                      ", " + linked + " added to archetypes" + (propsSet > 0 ? ", " + propsSet + " effect props filled in" : "") + "." +
                      (propNotes.Count > 0 ? "\n" + string.Join("\n", propNotes) : "") + (problems.Count > 0 ? "\n" + string.Join("\n", problems) : ""));
        }

        static void ResetNumbers(SkillDefinition d)
        {
            d.trigger = SkillTrigger.Passive; d.triggerValue = 0f; d.condition = SkillCondition.None; d.conditionValue = 0f;
            d.chance = 1f; d.cooldown = 0f; d.maxUsesPerBattle = 0; d.everyNth = 0;
            d.appliesTo = SkillTarget.Self; d.duration = 0f; d.maxStacks = 1; d.resetStacksOnMiss = false; d.endsAfterNextHit = false; d.radiusHeights = 10f;
            d.damageDealt = d.damageTaken = d.attackSpeed = d.moveSpeed = d.dodge = d.poise = d.staggerReduction = d.maxHealth = d.regenPerSecond = d.perMissingHealthStep = d.healPercentMax = 0f;
            d.lifeSteal = d.damageOverTime = d.reflect = d.fatalLeavesHealth = 0f;
            d.lifeStealImmune = d.alsoTargetLiving = d.stacksResetOnNewTarget = false;
            d.conditionText = ""; d.perAllySameModel = false; d.maxCount = 0;
            d.topRankChance = d.topRankFatalLeavesHealth = d.topRankFatalGraceSeconds = d.topRankDamageDealt = 0f;
            d.topRankUnflinching = d.unflinching = false;
            d.critChance = d.critDamage = d.critDamageTaken = d.healingTaken = d.damageTakenBlunt = d.damageTakenSharp = 0f;
            d.proficiencyDamage = d.pickupSpeed = d.shieldPercentMax = d.damageSpread = d.targetPreference = d.drawsAggro = 0f;
            d.selfDamagePerSecond = d.fatalGraceSeconds = 0f;
            d.selfDamageOnlyAtMaxStacks = d.immuneToFear = false;
            d.weaponCategory = Weaponary.WeaponCategory.None; d.creatureTags = CreatureTag.None; d.excludeSelf = false; d.damageTakenIsArmour = false;
            d.armourPenetration = d.staggerSeconds = d.immunitySeconds = d.firstHitTakenReduction = d.areaDamage = d.areaDamagePerSecond = 0f;
            d.areaRadiusHeights = 1.5f; d.effectProp = null; d.regenGroup = "";
            d.summonPrefab = null; d.summonDuration = 5f; d.summonInterval = 0.75f; d.summonDamageShare = 0.35f; d.summonRangeHeights = 6f;
            d.summonOutlivesOwner = false; d.summonDamage = d.summonAttackSpeed = 0f;
            d.alsoOnBlock = false; d.repositionHeights = 0f; d.codexKnowledge = false; d.codexFragmentChance = 0f;
            d.codexStageDamage = new[] { 0f, 0.05f, 0.10f, 0.20f, 0.30f }; d.codexStageTaken = new[] { 0f, 0f, -0.05f, -0.10f, -0.20f };
            d.showPopup = true; d.popupText = ""; d.popupCooldown = 3f;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int i = path.LastIndexOf('/');
            AssetDatabase.CreateFolder(path.Substring(0, i), path.Substring(i + 1));
        }
    }
}
#endif

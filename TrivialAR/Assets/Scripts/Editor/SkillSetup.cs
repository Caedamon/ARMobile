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
            public Action<SkillDefinition> set;
            public Def(string id, string desc, Action<SkillDefinition> set) { this.id = id; this.desc = desc; this.set = set; }
        }

        static readonly Def[] Defs =
        {
            // ---- Orc Raider
            new Def("Orcish Constitution", "Gains 15% additional maximum health.",
                d => { d.trigger = SkillTrigger.Passive; d.maxHealth = 0.15f; d.showPopup = false; }),
            new Def("Warrior's Momentum", "Each consecutive successful attack grants 3% additional damage, stacking five times. Resets upon missing.",
                d => { d.trigger = SkillTrigger.OnHit; d.duration = 8f; d.maxStacks = 5; d.resetStacksOnMiss = true; d.damageDealt = 0.03f; d.showPopup = false; }),
            new Def("Thick Skin", "Reduces incoming physical damage by 10%.",
                d => { d.trigger = SkillTrigger.Passive; d.damageTaken = -0.10f; d.showPopup = false; }),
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
                d => { d.trigger = SkillTrigger.Passive; d.damageTaken = -0.10f; d.showPopup = false; }),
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
                d => { d.trigger = SkillTrigger.Passive; d.damageTaken = -0.20f; d.showPopup = false; }),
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
                d => { d.trigger = SkillTrigger.Passive; d.damageTaken = -0.15f; d.showPopup = false; }),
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
            int created = 0, iconsSet = 0, noIcon = 0;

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
                    asset.displayName = def.id;
                    asset.description = def.desc;
                    ResetNumbers(asset);
                    def.set(asset);
                }
                if (asset.icon == null && icons != null)
                {
                    var sprite = icons.Find(def.id);
                    if (sprite != null) { asset.icon = sprite; iconsSet++; } else noIcon++;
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
                      ", " + linked + " added to archetypes." + (problems.Count > 0 ? "\n" + string.Join("\n", problems) : ""));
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

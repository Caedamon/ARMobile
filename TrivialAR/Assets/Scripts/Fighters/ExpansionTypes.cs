// File: Assets/Scripts/Fighters/ExpansionTypes.cs
using System;
using System.Collections.Generic;
using UnityEngine;
using Weaponary;

namespace Fighters
{
    /// <summary>The four Expansion Arena classes. They belong to the player (class levels come in Phase F), not to a hero. Saved as numbers: append only.</summary>
    public enum CombatClass { Tank = 0, Dealer = 1, Healer = 2, Controller = 3 }

    /// <summary>Where a hero starts in the Expansion Arena. A starting position and a behavioural anchor, never a rule. Saved as numbers: append only.</summary>
    public enum DeployZone { Close = 0, Mid = 1, Far = 2 }

    /// <summary>
    /// What powers an archetype's class skills (Phase G picks the class skill tree with it). Set per archetype. NOT the same thing as
    /// CreatureTag: the Engineer is Mechanical but still a living human. Unassigned = not decided yet. Saved as numbers: append only.
    /// </summary>
    public enum CombatNature { Unassigned = 0, Physical = 1, Magical = 2, Mechanical = 3, Undead = 4 }

    /// <summary>How an Expansion Arena battle ends (picked per battle). Saved as numbers: append only.</summary>
    public enum ExpansionEncounterType { EndlessExtraction = 0, Extermination = 1, Endurance = 2, Waves = 3 }

    /// <summary>The result of an Expansion Arena battle. Victory, defeat and extraction are three different results.</summary>
    public enum ExpansionOutcome { None = 0, Victory = 1, Defeat = 2, Extracted = 3 }

    public static class ExpansionText
    {
        public static string Label(CombatClass c)
        {
            switch (c)
            {
                case CombatClass.Tank: return "Tank";
                case CombatClass.Dealer: return "Dealer";
                case CombatClass.Healer: return "Healer";
                default: return "Controller";
            }
        }

        public static string Label(DeployZone z)
        {
            switch (z)
            {
                case DeployZone.Close: return "Close";
                case DeployZone.Mid: return "Mid";
                default: return "Far";
            }
        }

        public static string Label(CombatNature n)
        {
            switch (n)
            {
                case CombatNature.Physical: return "Physical";
                case CombatNature.Magical: return "Magical";
                case CombatNature.Mechanical: return "Mechanical";
                case CombatNature.Undead: return "Undead";
                default: return "Nature not set";
            }
        }

        public static string Label(ExpansionEncounterType t)
        {
            switch (t)
            {
                case ExpansionEncounterType.Extermination: return "Extermination";
                case ExpansionEncounterType.Endurance: return "Endurance";
                case ExpansionEncounterType.Waves: return "Waves";
                default: return "Endless (with Extraction)";
            }
        }

        public static string Label(ExpansionOutcome o)
        {
            switch (o)
            {
                case ExpansionOutcome.Victory: return "Victory";
                case ExpansionOutcome.Defeat: return "Defeat";
                case ExpansionOutcome.Extracted: return "Extracted";
                default: return "Unresolved";
            }
        }
    }

    /// <summary>One hero going into the Expansion Arena: who, which class, which zone (and, for test heroes, an optional starting weapon).</summary>
    [Serializable]
    public sealed class ExpansionDeployment
    {
        public FighterData hero;
        public CombatClass combatClass = CombatClass.Tank;
        public DeployZone zone = DeployZone.Close;
        [Tooltip("Optional: equipped instead of the archetype's signature loadout (test heroes).")]
        public WeaponDefinition startingWeapon;
        public bool testHero;
        [Tooltip("Armoury1: the hero's Armoury pieces, resolved from the stash when the battle starts (null = none: the signature loadout, else bare hands).")]
        public WeaponDefinition armouryMain;
        public WeaponDefinition armouryOff;
        public WeaponQuality armouryMainQuality = WeaponQuality.Normal;
        public WeaponQuality armouryOffQuality = WeaponQuality.Normal;
    }

    /// <summary>
    /// The Expansion Arena battle about to be fought (set by the GameController before the arena spawns, read by the ArenaFighterSpawner,
    /// cleared when the battle ends). Nothing here is saved.
    /// </summary>
    public static class ExpansionSession
    {
        public static readonly List<ExpansionDeployment> Team = new List<ExpansionDeployment>();
        public static ExpansionEncounterType Encounter = ExpansionEncounterType.EndlessExtraction;
        /// <summary>A test battle with generated heroes: nothing it does is saved (see GameController.Expansion.cs).</summary>
        public static bool TestMode;
        /// <summary>The last finished battle (for Phase F and for logs). Not saved.</summary>
        public static ExpansionBattleResult LastResult;

        public static bool Active { get { return Team.Count > 0; } }

        public static void Clear()
        {
            Team.Clear();
            TestMode = false;
            Encounter = ExpansionEncounterType.EndlessExtraction;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Clear();
            LastResult = null;
        }
    }

    /// <summary>One deployed hero in a battle result. Taken when the battle STARTS (the starting team), then death and XP are filled in.</summary>
    [Serializable]
    public sealed class ExpansionHeroResult
    {
        public string heroId = "";
        public string displayName = "";
        public string modelId = "";
        public string archetypeId = "";
        public CombatClass combatClass;
        public DeployZone zone;
        public CombatNature nature;
        public int levelAtStart;
        public bool testHero;
        public bool died;                    // fell during the battle (down, out of the fight); what it costs is decided at the end:
        public bool knockedOut;              //   fell, survived the roll: stays in the roster with everything (no XP for this battle)
        public bool diedPermanently;         //   fell, lost the roll: gone for good (grave, as in the Standard Arena)
        public float deathRoll = -1f;        // the 0..1 roll against fallDeathChance (-1 = no own roll: survived, or a full wipe, see wipeRoll)
        public float diedAtSeconds;
        public string killerName = "";
        public int xpGained;
    }

    /// <summary>
    /// What happened in one Expansion Arena battle. Made at the start (so class XP is always counted on the team that STARTED, never on
    /// the survivors) and finished when it resolves. Phase F (player and class levels) reads this; nothing pays class XP yet.
    /// </summary>
    [Serializable]
    public sealed class ExpansionBattleResult
    {
        public ExpansionEncounterType encounterType;
        public int difficulty;                 // 0 = Normal (difficulty levels come later)
        public int encounterTarget;            // Extermination: kills needed; Endurance: seconds to survive; Waves: waves to clear; Endless: 0
        public bool testBattle;
        public List<ExpansionHeroResult> team = new List<ExpansionHeroResult>();
        public int enemiesDefeated;
        public int enemiesSpawned;
        public float durationSeconds;
        public ExpansionOutcome outcome = ExpansionOutcome.None;
        public float wipeRoll = -1f;           // full wipe only: the 0..1 roll against wipeDeathChance (-1 = no wipe)
        public int heroXpTotal;                // XP given to the heroes (placeholder rule until Phase F/H)
        public int playerXpAllocation;         // Phase F: the player's XP for this battle (0 until then)
        public string dateUtc = "";

        public int Survivors { get { int n = 0; foreach (var h in team) if (h != null && !h.died) n++; return n; } }

        public int ClassCount(CombatClass c)
        {
            int n = 0;
            foreach (var h in team) if (h != null && h.combatClass == c) n++;
            return n;
        }

        /// <summary>
        /// Carl's rule for Phase F: the whole allocation goes to the player, and the SAME allocation is split over the classes in proportion
        /// to how many heroes of the STARTING team used each class (Tank, Tank, Healer with 300: Tank 200, Healer 100). Remainders go to the
        /// classes with the biggest fractions, so the parts always add up to the allocation. Index = (int)CombatClass.
        /// </summary>
        public int[] SplitClassXp(int allocation)
        {
            var parts = new int[4];
            int deployed = 0;
            foreach (var h in team) if (h != null) deployed++;
            if (allocation <= 0 || deployed == 0) return parts;

            var frac = new float[4];
            int given = 0;
            for (int c = 0; c < 4; c++)
            {
                float exact = allocation * (float)ClassCount((CombatClass)c) / deployed;
                parts[c] = Mathf.FloorToInt(exact);
                frac[c] = exact - parts[c];
                given += parts[c];
            }
            for (int left = allocation - given; left > 0; left--)
            {
                int best = -1;
                for (int c = 0; c < 4; c++)
                    if (ClassCount((CombatClass)c) > 0 && (best < 0 || frac[c] > frac[best])) best = c;
                if (best < 0) break;
                parts[best]++;
                frac[best] = -1f;
            }
            return parts;
        }
    }
}

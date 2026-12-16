// File: Assets/Scripts/Fighters/ExpansionSettings.cs
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using Weaponary;

namespace Fighters
{
    /// <summary>
    /// Every number of the Expansion Arena in one asset: Assets/Resources/ExpansionSettings.asset (made by
    /// Tools > Kaiju > Expansion > Set Up Expansion Arena). Without the asset the defaults below are used.
    /// Positions are in the ARENA'S OWN (local) space, the same space the Standard Arena uses (fighters at x = -0.6 / +0.6), so they follow
    /// the AR placement, its rotation and its scale. The heroes' side is -x, the enemies come from +x.
    /// </summary>
    [CreateAssetMenu(fileName = "ExpansionSettings", menuName = "Kaiju/Expansion Settings")]
    public sealed class ExpansionSettings : ScriptableObject
    {
        [Header("Availability")]
        [Tooltip("Master switch for release builds. OFF: the Expansion Arena never appears in a release build, whatever the player has done. ON: it appears once the player unlocks it (see Unlock Hero Count). The Editor and Development Builds always have it.")]
        public bool productionEnabled = true;
        [Tooltip("The Expansion Arena unlocks (for good) the first time the living roster holds this many heroes who meet the entry requirement below.")]
        [Min(1)] public int unlockHeroCount = 3;
        [Tooltip("The most heroes the Expansion company (heroes promoted out of the arena roster for good) can hold.")]
        [Min(1)] public int expansionRosterMax = 6;
        [Tooltip("The test heroes switch on the deployment screen (Editor and Development Builds only, never in a release build).")]
        public bool devTools = true;

        [Header("Entry requirement")]
        [Tooltip("A hero needs at least this much in every stat (Might, Ego, Education, Insight) to enter. Test heroes are raised to it.")]
        [Min(0)] public int minStat = 10;
        [Tooltip("A hero needs every skill of their own archetype at the highest rank the talent pages allow. Test heroes are given it.")]
        public bool requireMasteredSkills = true;

        [Header("Waves and pulses")]
        [Tooltip("A WAVE is the whole enemy budget of one stage of the fight: ordinary enemies per wave (the champion and the final boss come on top). The number of entries is the number of waves in the Waves battle. Endless and Endurance use the same list and repeat its last entry after it runs out.")]
        public int[] waveSizes = { 8, 12, 16, 20, 24 };
        [Tooltip("A PULSE is one spawn set within a wave (all of one unit). The first pulse of every wave: between this many ...")]
        [FormerlySerializedAs("firstWaveMin")]
        [Min(1)] public int openingPulseMin = 5;
        [Tooltip("... and this many enemies (random).")]
        [FormerlySerializedAs("firstWaveMax")]
        [Min(1)] public int openingPulseMax = 6;
        [Tooltip("Every later pulse: between this many ...")]
        [FormerlySerializedAs("waveMin")]
        [Min(1)] public int pulseMin = 2;
        [Tooltip("... and this many enemies (random).")]
        [FormerlySerializedAs("waveMax")]
        [Min(1)] public int pulseMax = 3;
        [Tooltip("A later pulse only comes once this many living enemies or fewer are on the field; then the countdown (Pulse Countdown) runs and the pulse spawns when it ends.")]
        [FormerlySerializedAs("reinforcementThreshold")]
        [Min(0)] public int pulseTriggerAlive = 2;
        [Tooltip("NOT USED since the pulse countdown (Carl): a later pulse waits for Pulse Trigger Alive, never for a timer. Kept so the value is not lost.")]
        [Min(1f)] public float pulseInterval = 8f;
        [Tooltip("Seconds of \"New enemies in 5, 4, 3...\" on the HUD before a pulse spawns, once few enough enemies are left.")]
        [Min(0f)] public float pulseCountdown = 5f;
        [Tooltip("Never more enemies than this at once (pending, arriving and fighting together). A due pulse is cut down to fit; the rest stays in the wave.")]
        [FormerlySerializedAs("maxEnemies")]
        [Min(1)] public int maxOnField = 8;
        [Tooltip("Seconds of quiet between one wave being cleared and the next one starting.")]
        [Min(0f)] public float waveBreak = 5f;
        [Tooltip("Seconds between two enemies of the same pulse (so portals do not open on top of each other).")]
        [Min(0f)] public float spawnStagger = 0.25f;
        [Tooltip("Enemy level goes up by one for every this many enemies defeated (0 = never).")]
        [Min(0)] public int escalateEveryKills = 10;
        [Min(0)] public int maxEscalation = 5;
        [Tooltip("Ordinary enemies are at least this many levels below the strongest deployed hero (escalation never lifts them past it).")]
        [Min(0)] public int minLevelsBelow = 5;
        [Tooltip("Ordinary enemies: up to this many levels further down (random).")]
        [Min(0)] public int levelSpread = 2;
        [Tooltip("No ordinary enemy is rolled above this quality (Elite enemies are tough in numbers).")]
        public FighterTier maxEnemyTier = FighterTier.HighQuality;

        [Header("Wave champion")]
        [Tooltip("The last enemy of every wave is its champion: stronger, bigger, smarter. It comes on top of the wave size (in Extermination it is the last of the total).")]
        [FormerlySerializedAs("waveBoss")]
        public bool waveChampion = true;
        [Tooltip("Champion level = the strongest hero's level plus 0 to this many (random).")]
        [Min(0)] public int bossLevelsAbove = 3;
        [Tooltip("No champion is rolled above this quality.")]
        public FighterTier bossMaxTier = FighterTier.Elite;
        [Tooltip("The champion's size compared with an ordinary fighter.")]
        [Range(1f, 1.5f)] public float bossSize = 1.10f;

        [Header("Final boss (Waves battle only)")]
        [Tooltip("After the last wave comes one more: the final boss with its escorts. The battle is won when it is cleared. OFF: won when the last wave is cleared.")]
        public bool finalBoss = true;
        [Tooltip("The boss's level = the strongest hero's level plus this many. Its quality is capped by Boss Max Tier.")]
        [Min(0)] public int finalBossLevelsAbove = 3;
        [Tooltip("The boss's size compared with an ordinary fighter.")]
        [Range(1f, 2f)] public float finalBossSize = 1.25f;
        [Tooltip("Ordinary enemies spawned with the boss (the same unit as each other).")]
        [Min(0)] public int finalBossEscorts = 4;

        [Header("Battle types")]
        public ExpansionEncounterType defaultEncounter = ExpansionEncounterType.EndlessExtraction;
        [Tooltip("Extermination: enemies to defeat. No more than this many are ever spawned (in pulses, like a wave).")]
        [Min(1)] public int exterminationTarget = 30;
        [Tooltip("Endurance: seconds to survive.")]
        [Min(10f)] public float enduranceSeconds = 180f;

        [Header("Arena layout (arena-local units)")]
        public float closeX = -0.20f;
        public float midX = -0.50f;
        public float farX = -0.80f;
        [Tooltip("Half the depth of one zone band (the zone lines are drawn halfway between the zones).")]
        public float zoneHalfDepth = 0.15f;
        [Tooltip("Sideways distance between heroes who share a zone.")]
        public float laneSpacing = 0.22f;
        [Tooltip("Half the width of the battle lane (also the spread of the enemy portals).")]
        public float laneHalfWidth = 0.40f;
        [Tooltip("Where the enemy portals open.")]
        public float entryX = 0.85f;
        [Tooltip("Draw thin lines between the zones on the floor.")]
        public bool showZoneLines = true;
        public Color zoneLineColour = new Color(0.95f, 0.80f, 0.35f, 1f);

        [Header("Leash (hero movement)")]
        [Tooltip("The front line: melee heroes may advance this far towards the enemy side.")]
        public float frontLineX = 0.0f;
        [Tooltip("How far past the front line a melee hero will chase.")]
        public float chaseSlack = 0.25f;
        [Tooltip("An enemy this close to a hero it is attacking 'threatens' that hero: other melee heroes go for it first.")]
        public float threatRadius = 0.35f;
        [Tooltip("An enemy this far behind the Close line has broken through: melee heroes go for it first.")]
        public float breakthroughMargin = 0.05f;
        [Tooltip("An enemy within this many body heights is always fought (self-defence), wherever it is.")]
        public float selfDefenceBodies = 2.0f;
        [Tooltip("Walking speed when going back to the zone, as a share of the normal walk.")]
        [Range(0.2f, 1.5f)] public float returnSpeed = 0.7f;
        [Tooltip("Close enough to the zone anchor to stop walking.")]
        public float homeTolerance = 0.04f;

        [Header("Ranged and magic (Expansion Arena only)")]
        [Tooltip("How each weapon category fights at range here: bows, crossbows and guns (Ranged) shoot Physical projectiles, wands and staves Magical ones. A category not in this list fights in melee. The Standard Arena ignores this list.")]
        public List<RangedProfile> rangedProfiles = DefaultRangedProfiles();
        [Tooltip("Write a '[Ranged] X shot Y for 23 (Magical)' line to the Console for every ranged hit.")]
        public bool logRangedHits = true;

        [Serializable]
        public sealed class StarterItem
        {
            public WeaponDefinition weapon;
            public WeaponQuality quality = WeaponQuality.Low;
        }

        [Header("Armoury (Expansion Arena gear)")]
        [Tooltip("Every single piece the Expansion stash can hold (one-handed and two-handed weapons, shields, books, ranged weapons). Saved items point at these by asset name. Filled by Tools > Kaiju > Expansion > Set Up Expansion Armoury.")]
        public List<WeaponDefinition> armouryWeapons = new List<WeaponDefinition>();
        [Tooltip("Given once, the first time the Expansion Arena is opened, so the stash is never empty before the shop exists.")]
        public List<StarterItem> starterStash = new List<StarterItem>();
        [Tooltip("Extra damage of a hero with their archetype's own weapon (Owner Archetype on the weapon), in the Expansion Arena only. 0.25 = +25%. " +
                 "Applied once to the whole hit, before the target's defences (Weaponary.WeaponAffinity, DamageCalculator.Compute).")]
        [Range(0f, 2f)] public float ownerWeaponBonus = 0.25f;

        /// <summary>An Armoury piece by asset name (the stash keeps names), from armouryWeapons or the starter list; null if unknown.</summary>
        public WeaponDefinition ArmouryWeapon(string assetName)
        {
            var w = ArmouryWeaponAny(assetName);
            return w != null && w.IsStashItem ? w : null;   // a character's own weapon or boss gear is never a stash piece, even if a list still holds it
        }

        /// <summary>The same lookup without the generic-item filter (only to recognise and remove bad stash pieces).</summary>
        public WeaponDefinition ArmouryWeaponAny(string assetName)
        {
            if (string.IsNullOrEmpty(assetName)) return null;
            if (armouryWeapons != null) foreach (var w in armouryWeapons) if (w != null && w.name == assetName) return w;
            if (starterStash != null) foreach (var s in starterStash) if (s != null && s.weapon != null && s.weapon.name == assetName) return s.weapon;
            if (testHeroes != null) foreach (var t in testHeroes) if (t != null && t.startingWeapon != null && t.startingWeapon.name == assetName) return t.startingWeapon;
            return null;
        }

        [Header("Deaths (rolled once, when the battle ends)")]
        [Tooltip("At least one hero still standing at the end: each hero who fell is lost for good with this chance, otherwise knocked out (keeps everything, recovers).")]
        [Range(0f, 1f)] public float fallDeathChance = 0.30f;
        [Tooltip("Whole company down (Defeat): one roll at this chance; on a hit ONE random hero is lost for good, everyone else is knocked out.")]
        [Range(0f, 1f)] public float wipeDeathChance = 0.40f;

        [Header("Loot: drops and blueprints (Loot1)")]
        [Tooltip("Sightings of a weapon on Expansion enemies before it becomes a known blueprint (for the smithy, later).")]
        [Min(1)] public int blueprintSightings = 10;
        [Tooltip("Drop chance of a defeated boss or wave champion.")]
        [Range(0f, 1f)] public float bossDropChance = 1f;
        [Tooltip("Drop chance of a defeated gold (Elite) enemy.")]
        [Range(0f, 1f)] public float goldDropChance = 0.40f;
        [Tooltip("Drop chance of a defeated blue (High quality) enemy.")]
        [Range(0f, 1f)] public float blueDropChance = 0.25f;
        [Tooltip("Drop chance of any other defeated enemy (Normal, Pathetic).")]
        [Range(0f, 1f)] public float otherDropChance = 0f;
        [Tooltip("Quality of a dropped piece: relative weights. Low = the 'crap' ones.")]
        [Min(0f)] public float dropLowWeight = 40f;
        [Min(0f)] public float dropNormalWeight = 40f;
        [Min(0f)] public float dropMagicalWeight = 15f;
        [Min(0f)] public float dropLegendaryWeight = 5f;
        [Tooltip("OFF = the drops of a lost battle are lost with it (victory and extraction keep them).")]
        public bool keepDropsOnDefeat;

        [Header("Enemy health bars (instead of names over the enemies)")]
        [Tooltip("A small health bar over every enemy's head. Enemies never show a name in the Expansion Arena, whether this is on or off; heroes keep theirs.")]
        public bool enemyHealthBars = true;
        [Tooltip("Width of the bar in the fighter's own units (a medium fighter is about 2 tall). It follows the arena's scale and the fighter's size.")]
        [Min(0.1f)] public float enemyBarWidth = 1.1f;
        [Min(0.02f)] public float enemyBarThickness = 0.13f;
        [Tooltip("Empty space between the top of the head and the bar, in the fighter's own units. Bigger = higher.")]
        public float enemyBarGap = 0.25f;
        public Color enemyBarFill = new Color(0.85f, 0.16f, 0.14f, 1f);
        public Color enemyBarBack = new Color(0.06f, 0.05f, 0.07f, 0.85f);
        [Tooltip("Wave champions and the final boss: this many times wider, with their own colour.")]
        [Min(0.1f)] public float championBarWidthMul = 1.4f;
        public Color championBarFill = new Color(1f, 0.72f, 0.18f, 1f);

        [Header("Placeholder rewards (Phase F/H replace these)")]
        [Tooltip("Each surviving hero gets this share of the normal XP for every enemy defeated (victory and extraction only).")]
        [Range(0f, 2f)] public float heroXpPerKill = 0.25f;

        [Serializable]
        public sealed class TestHero
        {
            [Tooltip("A catalog model id (Male_Farmer, Cleric, SpaceRanger ...). Unavailable expansion models work here.")]
            public string modelId = "";
            public FighterTier tier = FighterTier.Normal;
            [Min(1)] public int level = 5;
            public CombatClass combatClass = CombatClass.Tank;
            public DeployZone zone = DeployZone.Close;
            [Tooltip("Empty = the archetype's signature loadout (or a random one).")]
            public WeaponDefinition startingWeapon;
        }

        [Header("Test heroes (development only: nothing they do is saved)")]
        public List<TestHero> testHeroes = new List<TestHero>();

        // ------------------------------------------------------------------
        static ExpansionSettings _current;

        /// <summary>The asset in Resources, or the built-in defaults.</summary>
        public static ExpansionSettings Current
        {
            get
            {
                if (_current == null) _current = Resources.Load<ExpansionSettings>("ExpansionSettings");
                if (_current == null)
                {
                    _current = CreateInstance<ExpansionSettings>();
                    _current.hideFlags = HideFlags.DontSave;
                }
                return _current;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _current = null; }

        /// <summary>Development tools exist only in the Editor and in Development Builds.</summary>
        public static bool IsDevelopmentBuild { get { return Application.isEditor || Debug.isDebugBuild; } }

        public bool DevToolsAvailable { get { return devTools && IsDevelopmentBuild; } }

        /// <summary>Does this build allow the Expansion Arena at all? In a release build the player must also have unlocked it (SaveData.expansionUnlocked, checked by the GameController).</summary>
        public bool ArenaAvailable { get { return productionEnabled || IsDevelopmentBuild; } }

        /// <summary>
        /// May this hero enter the Expansion Arena? Every stat at least minStat and (if requireMasteredSkills) every skill of the archetype at
        /// TalentRules.MaxRankOf, read through TalentRules.RankOf (innate skills count as rank 1 without buying). reason = short player text.
        /// </summary>
        public bool IsEligible(FighterData hero, ArchetypeDefinition arch, out string reason)
        {
            reason = "";
            if (hero == null) { reason = "No hero"; return false; }

            var low = new List<string>();
            if (hero.might < minStat) low.Add("Might " + hero.might);
            if (hero.ego < minStat) low.Add("Ego " + hero.ego);
            if (hero.education < minStat) low.Add("Education " + hero.education);
            if (hero.insight < minStat) low.Add("Insight " + hero.insight);
            if (low.Count > 0)
            {
                reason = "Needs " + minStat + " in every stat (" + string.Join(", ", low.ToArray()) + ")";
                return false;
            }

            int toGo = requireMasteredSkills ? SkillRanksToGo(hero, arch) : 0;
            if (toGo > 0)
            {
                reason = "Needs every skill mastered (" + toGo + " to go)";
                return false;
            }
            return true;
        }

        /// <summary>Ranks still missing before every skill of the archetype is at its highest rank (0 = all mastered, or no skills).</summary>
        static int SkillRanksToGo(FighterData hero, ArchetypeDefinition arch)
        {
            if (arch == null || arch.skills == null) return 0;
            int missing = 0;
            foreach (var s in arch.skills)
            {
                if (s.skill == null) continue;
                missing += Mathf.Max(0, TalentRules.MaxRankOf(s.skill) - TalentRules.RankOf(hero, s));
            }
            return missing;
        }

        /// <summary>
        /// TEST HEROES ONLY: raises every stat to at least minStat (never above ProgressionRules.StatCap) and sets every skill of the
        /// archetype to its highest rank in hero.skillRanks (the same entries TalentRules.Buy writes). No talent points are spent.
        /// </summary>
        public void MakeEligible(FighterData hero, ArchetypeDefinition arch)
        {
            if (hero == null) return;
            int floor = Mathf.Min(minStat, ProgressionRules.StatCap);
            hero.might = Mathf.Max(hero.might, floor);
            hero.ego = Mathf.Max(hero.ego, floor);
            hero.education = Mathf.Max(hero.education, floor);
            hero.insight = Mathf.Max(hero.insight, floor);

            if (arch == null || arch.skills == null) return;
            if (hero.skillRanks == null) hero.skillRanks = new List<SkillRankEntry>();
            foreach (var s in arch.skills)
            {
                if (s.skill == null) continue;
                int max = TalentRules.MaxRankOf(s.skill);
                if (TalentRules.RankOf(hero, s) >= max) continue;
                SkillRankEntry entry = null;
                foreach (var e in hero.skillRanks) if (e != null && e.id == s.skill.Id) { entry = e; break; }
                if (entry == null) { entry = new SkillRankEntry { id = s.skill.Id }; hero.skillRanks.Add(entry); }
                entry.rank = max;
            }
        }

        /// <summary>Waves battle: the number of numbered waves (the final boss wave comes on top) = the length of waveSizes.</summary>
        public int WaveCount { get { return waveSizes != null && waveSizes.Length > 0 ? waveSizes.Length : 1; } }

        /// <summary>Ordinary enemies in wave n (1-based). Past the end of the list the last entry repeats (Endless, Endurance).</summary>
        public int WaveSize(int wave)
        {
            if (waveSizes == null || waveSizes.Length == 0) return 8;
            int i = Mathf.Clamp(wave - 1, 0, waveSizes.Length - 1);
            return Mathf.Max(1, waveSizes[i]);
        }

        /// <summary>The ranged profile for a weapon category, or null (that category fights in melee).</summary>
        public RangedProfile RangedProfileFor(WeaponCategory category)
        {
            if (rangedProfiles == null || category == WeaponCategory.None) return null;
            foreach (var p in rangedProfiles) if (p != null && p.category == category) return p;
            return null;
        }

        /// <summary>The starting ranged profiles (also what Tools > Kaiju > Expansion > Set Up Ranged Combat puts in an empty list).</summary>
        public static List<RangedProfile> DefaultRangedProfiles()
        {
            return new List<RangedProfile>
            {
                new RangedProfile { category = WeaponCategory.Ranged, damageKind = DamageKind.Physical, delivery = AttackDelivery.Projectile,
                                    effectiveRange = 1.1f, minimumRange = 0.22f, projectileSpeed = 3.0f, maxLifetime = 1.5f, releaseAt = 0.35f },
                new RangedProfile { category = WeaponCategory.Wand, damageKind = DamageKind.Magical, delivery = AttackDelivery.Projectile,
                                    effectiveRange = 0.9f, minimumRange = 0.2f, projectileSpeed = 2.0f, maxLifetime = 2f, releaseAt = 0.5f },
                new RangedProfile { category = WeaponCategory.Staff, damageKind = DamageKind.Magical, delivery = AttackDelivery.Projectile,
                                    effectiveRange = 0.9f, minimumRange = 0.2f, projectileSpeed = 1.8f, maxLifetime = 2f, releaseAt = 0.5f, damageMul = 1.15f },
            };
        }

        public float ZoneX(DeployZone z)
        {
            switch (z)
            {
                case DeployZone.Close: return closeX;
                case DeployZone.Mid: return midX;
                default: return farX;
            }
        }
    }
}

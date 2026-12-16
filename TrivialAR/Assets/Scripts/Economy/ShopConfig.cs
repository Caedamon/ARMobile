// File: Assets/Scripts/Economy/ShopConfig.cs
using System.Collections.Generic;
using Fighters;
using UnityEngine;

namespace Economy
{
    /// <summary>
    /// The shop's settings in one asset (Assets/Resources/ShopConfig.asset, made by Tools > Kaiju > Shop > Set Up Shop):
    /// the list of items for sale, how much Gold a fight pays, how many Gems a boss gives, and a few shop rules. Prices and effect strengths are on the item assets.
    /// </summary>
    [CreateAssetMenu(fileName = "ShopConfig", menuName = "Kaiju/Shop Config")]
    public sealed class ShopConfig : ScriptableObject
    {
        public const string ResourceName = "ShopConfig";

        [Header("Items for sale")]
        public List<ShopItemDefinition> catalog = new List<ShopItemDefinition>();
        [Tooltip("The pictures the shop is drawn with (made by the setup tool).")]
        public ShopSkin skin;

        [Header("Gold")]
        [Min(0)] public int startingGold = 0;
        [Min(1)] public int maxGold = 999999999;
        [Tooltip("The most of one item (and quality) a player can carry.")]
        [Min(1)] public int maxStack = 99;
        [Tooltip("Buying something that costs this much or more asks 'Are you sure?' first. 0 = never ask.")]
        [Min(0)] public int confirmAbovePrice = 1000;

        [Header("Gold for a fight (per defeated opponent)")]
        [Tooltip("Gold = (Base + Per Enemy Level x the opponent's level) x the opponent's tier x the level gap x the fight type.")]
        [Min(0f)] public float baseGold = 40f;
        [Min(0f)] public float goldPerEnemyLevel = 6f;
        [Tooltip("Pathetic, Normal, High Quality, Elite.")]
        public float[] tierMultiplier = { 0.6f, 1f, 1.5f, 2.5f };
        [Tooltip("Each level the opponent is above you adds this much (below you: takes it away). Kept between 0.5 and 2.")]
        public float levelGapStep = 0.10f;

        [Header("Fight types (multiplies the Gold)")]
        public float deathMatchFactor = 1f;
        public float duelWinFactor = 0.4f;
        public float duelLossFactor = 0.1f;
        public float bossFactor = 3f;
        [Tooltip("Group fights pay this much for EACH opponent beaten.")]
        public float groupPerFoeFactor = 0.7f;
        public float lastHeroPerFoeFactor = 0.6f;
        [Tooltip("The hero was beaten and has fallen: this share of what a win would have paid. 0 = nothing.")]
        [Range(0f, 1f)] public float defeatFactor = 0.25f;
        [Tooltip("Team fights: the hero went down but the team won: this share of what a win pays.")]
        [Range(0f, 1f)] public float heroFellFactor = 0.5f;

        [Header("The finale (4th fight): a flat reward for winning it")]
        [Tooltip("Winning the Boss fight pays exactly this much Gold (instead of the formula above). 0 = use the formula.")]
        [Min(0)] public int bossGold = 500;
        [Tooltip("Same for the Group Death Match finale.")]
        [Min(0)] public int groupDeathMatchGold = 500;
        [Tooltip("Same for the Last Hero Standing finale.")]
        [Min(0)] public int lastHeroGold = 500;

        [Header("Drops (one roll per defeated opponent, just like the Codex lore fragments)")]
        [Tooltip("Chance that a defeated opponent drops a scroll or tome (0.2 = 20%). Any item in the catalog that is for sale can drop.")]
        [Range(0f, 1f)] public float itemDropChance = 0.20f;
        [Tooltip("Chance that a defeated opponent drops a purse of Gold on top of the fight's pay (0.2 = 20%).")]
        [Range(0f, 1f)] public float goldDropChance = 0.20f;
        [Tooltip("A purse holds this share of that opponent's normal Gold value, between Min and Max (random).")]
        [Min(0f)] public float goldDropMin = 0.5f;
        [Min(0f)] public float goldDropMax = 1.5f;
        [Tooltip("How likely an ordinary item is to be the dropped one (relative; the item's own Drop Weight overrides it, 0 there = never drops).")]
        [Min(0f)] public float itemDropWeight = 10f;
        [Tooltip("The Scroll of Resurrection is the rarest drop of all: keep this far below the other weights.")]
        [Min(0f)] public float resurrectionDropWeight = 0.5f;
        [Tooltip("When an item drops, how its quality is rolled: Normal, Magical, Legendary (relative). Only qualities the item is sold in can drop.")]
        public float[] dropQualityWeights = { 65f, 25f, 10f };

        [Header("Gems (earn-only: never sold for Gold or real money). Index 0 Normal, 1 Hard, 2 Epic.")]
        [Tooltip("How often a finale boss is Normal, Hard or Epic (relative).")]
        public float[] bossDifficultyWeights = { 60f, 30f, 10f };
        [Tooltip("Extra levels a Normal, Hard or Epic boss gets on top of the GameController's Boss Level Bonus.")]
        public int[] bossDifficultyExtraLevels = { 0, 1, 2 };
        [Tooltip("Fewest Gems a boss victory gives, per difficulty.")]
        public int[] bossGemsMin = { 1, 2, 3 };
        [Tooltip("Most Gems a boss victory gives, per difficulty. Every whole number from Min to Max is equally likely.")]
        public int[] bossGemsMax = { 3, 4, 5 };
        [Min(1)] public int maxGems = 999999;

        [Header("Ascension (Gems). Index = the quality a hero ascends FROM: 0 Pathetic, 1 Normal, 2 High Quality, 3 Elite (Legendary: expansion only).")]
        [Tooltip("Attribute points one ascension step gives, to place on the Hero pages. Points that cannot fit under the attribute cap become talent points instead. The Gem price is on each scroll asset.")]
        public int[] ascensionStatPoints = { 5, 7, 8, 7 };

        static int Pick(int[] values, BossDifficulty d, int fallback)
        {
            int i = (int)d;
            if (values == null || values.Length == 0) return fallback;
            return values[Mathf.Clamp(i, 0, values.Length - 1)];
        }

        public int AscensionStatPoints(FighterTier from)
        {
            int i = (int)from;
            if (ascensionStatPoints == null || i < 0 || i >= ascensionStatPoints.Length) return 0;
            return Mathf.Max(0, ascensionStatPoints[i]);
        }

        public BossDifficulty RollBossDifficulty(System.Random rng)
        {
            float total = 0f;
            int n = bossDifficultyWeights != null ? Mathf.Min(3, bossDifficultyWeights.Length) : 0;
            for (int i = 0; i < n; i++) total += Mathf.Max(0f, bossDifficultyWeights[i]);
            if (total <= 0f) return BossDifficulty.Normal;
            double r = rng.NextDouble() * total;
            for (int i = 0; i < n; i++)
            {
                r -= Mathf.Max(0f, bossDifficultyWeights[i]);
                if (r < 0) return (BossDifficulty)i;
            }
            return (BossDifficulty)(n - 1);
        }

        public int BossExtraLevels(BossDifficulty d) { return Mathf.Max(0, Pick(bossDifficultyExtraLevels, d, 0)); }

        public void BossGemRange(BossDifficulty d, out int min, out int max)
        {
            min = Mathf.Max(0, Pick(bossGemsMin, d, 1));
            max = Mathf.Max(min, Pick(bossGemsMax, d, min));
        }

        /// <summary>A random whole number in the difficulty's range, every value equally likely.</summary>
        public int RollBossGems(BossDifficulty d, System.Random rng)
        {
            int min, max;
            BossGemRange(d, out min, out max);
            return rng.Next(min, max + 1);
        }

        public int FinaleGold(FightMode mode)
        {
            switch (mode)
            {
                case FightMode.Boss:            return bossGold;
                case FightMode.GroupDeathMatch: return groupDeathMatchGold;
                case FightMode.LastHero:        return lastHeroGold;
            }
            return 0;
        }

        public float QualityDropWeight(ItemQuality q)
        {
            int i = (int)q;
            if (dropQualityWeights == null || i < 0 || i >= dropQualityWeights.Length) return i == 0 ? 1f : 0f;
            return Mathf.Max(0f, dropQualityWeights[i]);
        }

        // ------------------------------------------------------------------ access
        static ShopConfig _current;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _current = null; }

        public static ShopConfig Current
        {
            get
            {
                if (_current == null)
                {
                    _current = Resources.Load<ShopConfig>(ResourceName);
                    if (_current == null)
                    {
                        Debug.LogWarning("[Shop] No ShopConfig asset found. Run Tools > Kaiju > Shop > Set Up Shop. The shop is empty until then.");
                        _current = CreateInstance<ShopConfig>();
                        _current.hideFlags = HideFlags.HideAndDontSave;
                    }
                }
                return _current;
            }
        }

        public ShopItemDefinition Find(string id)
        {
            if (string.IsNullOrEmpty(id) || catalog == null) return null;
            foreach (var item in catalog) if (item != null && item.Id == id) return item;
            return null;
        }

        /// <summary>First item with this effect (the Resurrection scroll, for example).</summary>
        public ShopItemDefinition FindByEffect(ItemEffectKind kind)
        {
            if (catalog == null) return null;
            foreach (var item in catalog) if (item != null && item.effect == kind) return item;
            return null;
        }

        public float TierMul(FighterTier t)
        {
            int i = (int)t;
            if (tierMultiplier == null || tierMultiplier.Length == 0) return 1f;
            return tierMultiplier[Mathf.Clamp(i, 0, tierMultiplier.Length - 1)];
        }
    }
}

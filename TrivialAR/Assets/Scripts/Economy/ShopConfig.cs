// File: Assets/Scripts/Economy/ShopConfig.cs
using System.Collections.Generic;
using Fighters;
using UnityEngine;

namespace Economy
{
    /// <summary>
    /// The shop's settings in one asset (Assets/Resources/ShopConfig.asset, made by Tools > Kaiju > Shop > Set Up Shop):
    /// the list of items for sale, how much Gold a fight pays, and a few shop rules. Prices and effect strengths are on the item assets.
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

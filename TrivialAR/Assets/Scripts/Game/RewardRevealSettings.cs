// File: Assets/Scripts/Game/RewardRevealSettings.cs
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Sounds, timings and looks of the reward reveal after a fight. One asset: Assets/Resources/RewardRevealSettings.asset
    /// (Tools > Kaiju > Rewards > Set Up Reward Reveal makes it and fills the sounds it can find). Every clip may be empty:
    /// the reveal then simply plays without that sound. Volumes are multiplied by the Effects slider in Settings.
    /// </summary>
    [CreateAssetMenu(fileName = "RewardRevealSettings", menuName = "Kaiju/Reward Reveal Settings")]
    public sealed class RewardRevealSettings : ScriptableObject
    {
        public const string ResourceName = "RewardRevealSettings";

        [Tooltip("OFF: the old result screen comes straight away, without the reveal.")]
        public bool revealEnabled = true;

        [Header("Shared card impact (every card)")]
        [Tooltip("Played once when a reward card slams onto the screen. ARena_Reward_Smash.")]
        public ArenaSoundPool smash = new ArenaSoundPool();
        [Tooltip("Seconds the card takes to fall onto the screen.")]
        public float slamSeconds = 0.22f;
        [Tooltip("How hard the screen shakes when a card lands (reference pixels).")]
        public float slamShake = 18f;
        [Tooltip("Seconds after the smash before the reward's own sound starts.")]
        public float rewardSoundDelay = 0.1f;

        [Header("Experience")]
        [Tooltip("The XP panel appears, just before the tally. ARena_XP_Intro.")]
        public ArenaSoundPool xpIntro = new ArenaSoundPool();
        [Tooltip("OFF (default): short ticks follow the bar as it fills. ON: one fixed-length tally sound instead. Never both.")]
        public bool useFixedTally = false;
        [Tooltip("Repeated while the XP bar fills. ARena_XP_Tick.")]
        public ArenaSoundPool xpTick = new ArenaSoundPool();
        [Tooltip("Seconds between two ticks.")]
        public float xpTickInterval = 0.075f;
        [Tooltip("The ticks rise this much in pitch from the start to the end of the tally.")]
        public float xpTickPitchRise = 0.15f;
        [Tooltip("Fixed-length alternative to the ticks (only with Use Fixed Tally). ARena_XP_Tally.")]
        public ArenaSoundPool xpTally = new ArenaSoundPool();
        [Tooltip("Optional accent when the tally reaches its end by itself (not on a skip). ARena_XP_Tally_End.")]
        public ArenaSoundPool xpTallyEnd = new ArenaSoundPool();
        [Tooltip("The first level gained. ARena_Level_Up_B (A is the alternative).")]
        public ArenaSoundPool levelUp = new ArenaSoundPool();
        [Tooltip("Every further level in the same tally. ARena_Additional_Level_Up.")]
        public ArenaSoundPool additionalLevelUp = new ArenaSoundPool();
        [Tooltip("Seconds the bar takes to fill with the whole gain.")]
        public float xpFillSeconds = 1.6f;
        [Tooltip("Pause on each level-up before the bar fills on.")]
        public float levelUpPause = 0.7f;
        public Color xpBarColour = new Color(0.35f, 0.75f, 1f, 1f);
        public Color levelUpColour = new Color(1f, 0.85f, 0.3f, 1f);

        [Header("Gold")]
        [Tooltip("Coin jingles, overlapping during the shower, picked at random. ARena_Gold_Coin_Drop_A / _B.")]
        public ArenaSoundPool coinDrop = new ArenaSoundPool();
        [Tooltip("How many jingles for how much Gold (in between is interpolated). Defaults: 50 -> 2, 200 -> 5, 500 -> 9, 1000 -> 15.")]
        public int[] jingleGold = { 50, 200, 500, 1000 };
        public int[] jingleCount = { 2, 5, 9, 15 };
        [Tooltip("At most this many jingles sound at once.")]
        public int maxCoinVoices = 4;
        [Tooltip("The last coins land and the counter reaches its amount (only when the shower ends by itself). ARena_Gold_Bag_Finish.")]
        public ArenaSoundPool goldBagFinish = new ArenaSoundPool();
        [Tooltip("Coins drawn for a tiny reward and for a big one (the number grows with the amount, it does not match it).")]
        public int coinsMin = 6;
        public int coinsMax = 36;
        [Tooltip("A reward of this much Gold (or more) gets the most coins and the longest shower.")]
        public int goldForMaxCoins = 1000;
        [Tooltip("Seconds of the shower and the count for a small and for a big reward.")]
        public float goldSecondsMin = 1.0f;
        public float goldSecondsMax = 2.2f;

        [Header("Gems")]
        [Tooltip("Once per Gem actually earned, as it appears. ARena_Gem_Collect.")]
        public ArenaSoundPool gemCollect = new ArenaSoundPool();
        [Tooltip("Seconds between two Gems appearing (0.10 - 0.15 suggested).")]
        public float gemInterval = 0.13f;
        [Tooltip("Each Gem is this much higher in pitch than the one before.")]
        public float gemPitchStep = 0.04f;

        [Header("Items (by quality)")]
        [Tooltip("ARena_Item_Normal.")]
        public ArenaSoundPool itemNormal = new ArenaSoundPool();
        [Tooltip("ARena_Item_Magical_A / _B (both candidates).")]
        public ArenaSoundPool itemMagical = new ArenaSoundPool();
        [Tooltip("ARena_Item_Legendary_B (the designer's choice; A is not to be used).")]
        public ArenaSoundPool itemLegendary = new ArenaSoundPool();
        [Tooltip("Seconds of the quality effect per quality (Normal, Magical, Legendary): higher qualities get a longer, bigger show.")]
        public float[] itemQualitySeconds = { 0.5f, 1.1f, 2.0f };

        [Header("Codex and knowledge")]
        [Tooltip("A newly discovered archetype. ARena_Codex_New_Entry.")]
        public ArenaSoundPool codexNewEntry = new ArenaSoundPool();
        [Tooltip("A lore fragment. ARena_Codex_Lore_Fragment.")]
        public ArenaSoundPool codexLore = new ArenaSoundPool();
        [Tooltip("A stat (bonus / penalty) fragment. ARena_Codex_Stat_Fragment.")]
        public ArenaSoundPool codexStat = new ArenaSoundPool();
        public float codexSeconds = 1.1f;

        [Header("Other rewards")]
        [Tooltip("Fallback for a reward with no sound of its own. ARena_Reward_Other.")]
        public ArenaSoundPool other = new ArenaSoundPool();
        public float otherSeconds = 0.6f;

        [Header("Optional art (empty = simple shapes drawn in code)")]
        public Sprite cardSprite;
        public Sprite coinSprite;
        public Sprite bagSprite;
        public Sprite gemSprite;

        [Header("Text")]
        public string heading = "Spoils of Battle";
        public string tapToReveal = "Tap to reveal";
        public string tapToContinue = "Tap to continue";
        public string tapForSummary = "Tap to see your spoils";

        public ArenaSoundPool ItemPool(int quality)
        {
            return quality >= 2 ? itemLegendary : (quality == 1 ? itemMagical : itemNormal);
        }

        /// <summary>How many coin jingles a Gold reward gets (from the table above, in between interpolated).</summary>
        public int JinglesFor(int gold)
        {
            if (jingleGold == null || jingleCount == null || jingleGold.Length == 0 || jingleCount.Length == 0) return Mathf.Clamp(gold / 70, 1, 15);
            int n = Mathf.Min(jingleGold.Length, jingleCount.Length);
            if (gold <= jingleGold[0]) return Mathf.Max(1, jingleCount[0]);
            for (int i = 1; i < n; i++)
                if (gold <= jingleGold[i])
                {
                    float t = Mathf.InverseLerp(jingleGold[i - 1], jingleGold[i], gold);
                    return Mathf.Max(1, Mathf.RoundToInt(Mathf.Lerp(jingleCount[i - 1], jingleCount[i], t)));
                }
            return Mathf.Max(1, jingleCount[n - 1]);
        }

        public float ItemSeconds(int quality)
        {
            if (itemQualitySeconds == null || itemQualitySeconds.Length == 0) return 0.8f;
            return Mathf.Max(0.1f, itemQualitySeconds[Mathf.Clamp(quality, 0, itemQualitySeconds.Length - 1)]);
        }

        // ------------------------------------------------------------------ access
        static RewardRevealSettings _current;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _current = null; }

        public static RewardRevealSettings Current
        {
            get
            {
                if (_current == null)
                {
                    _current = Resources.Load<RewardRevealSettings>(ResourceName);
                    if (_current == null)
                    {
                        Debug.LogWarning("[Rewards] No RewardRevealSettings asset found. Run Tools > Kaiju > Rewards > Set Up Reward Reveal. Using defaults without sounds.");
                        _current = CreateInstance<RewardRevealSettings>();
                        _current.hideFlags = HideFlags.HideAndDontSave;
                    }
                }
                return _current;
            }
        }
    }
}

// File: Assets/Scripts/Economy/ShopSkin.cs
using UnityEngine;

namespace Economy
{
    /// <summary>
    /// The pictures the shop screens are drawn with (Assets/Resources/ShopSkin.asset, filled by Tools > Kaiju > Shop > Set Up Shop from the
    /// Citadel RPG GUI folder). Swap any sprite here to restyle the shop. A sprite left empty is drawn as a plain coloured box, so the shop still works.
    /// </summary>
    [CreateAssetMenu(fileName = "ShopSkin", menuName = "Kaiju/Shop Skin")]
    public sealed class ShopSkin : ScriptableObject
    {
        [Header("Window")]
        [Tooltip("The big ornate window (merchant_box_merge2). Drawn at 2x.")]
        public Sprite frame;
        public Sprite closeNormal, closePressed;
        [Tooltip("Dark box behind one list entry.")]
        public Sprite row;
        [Tooltip("Square frame around an item picture.")]
        public Sprite slot;

        [Header("Buttons (red)")]
        public Sprite buttonNormal, buttonPressed, buttonDisabled;
        public Sprite buttonWideNormal, buttonWidePressed, buttonWideDisabled;

        [Header("Tabs and quality chips")]
        public Sprite tabNormal, tabSelected;

        [Header("Gold")]
        public Sprite goldBar;
        public Sprite coin;

        [Header("Gems (rendered from the gem models by Tools > Kaiju > Gems > Set Up Gems)")]
        [Tooltip("Small blue gem: Normal bosses, and the Gem readout on the hub.")]
        public Sprite gemSmall;
        [Tooltip("Medium green gem: Hard bosses.")]
        public Sprite gemMedium;
        [Tooltip("Large red gem: Epic bosses.")]
        public Sprite gemLarge;

        public Sprite Gem(BossDifficulty d)
        {
            switch (d)
            {
                case BossDifficulty.Hard: return gemMedium != null ? gemMedium : gemSmall;
                case BossDifficulty.Epic: return gemLarge != null ? gemLarge : gemSmall;
                default:                  return gemSmall;
            }
        }

        [Header("Questions")]
        [Tooltip("The 'Are you sure?' box.")]
        public Sprite dialog;

        [Header("Settings screen icons (Interface/Options)")]
        [Tooltip("Small pixel icons. Music note / crossed note, speaker / crossed speaker, and the two arrows of the 'Shop: 2D / AR' picker.")]
        public Sprite iconMusic, iconMusicOff, iconSound, iconSoundOff, iconArrowLeft, iconArrowRight;

        [Header("Settings window (Citadel)")]
        [Tooltip("The cog beside the Settings title (Small Icons Links/settings_n).")]
        public Sprite iconSettings;
        [Tooltip("Slider bar (Loading Screen/loading_bar_empty_frame) and its fill (loading_bar_fill).")]
        public Sprite sliderTrack, sliderFill;

        [Header("Colours")]
        public Color ink = new Color(0.16f, 0.10f, 0.05f, 1f);
        public Color text = new Color(0.92f, 0.90f, 0.84f, 1f);
        public Color mutedText = new Color(0.66f, 0.64f, 0.58f, 1f);
        public Color gold = new Color(1f, 0.82f, 0.25f, 1f);
        public Color good = new Color(0.55f, 0.90f, 0.45f, 1f);
        public Color bad = new Color(1f, 0.45f, 0.35f, 1f);
    }
}

// File: Assets/Scripts/Economy/ShopUI.Settings.cs
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Economy.ShopWidgets;

namespace Economy
{
    /// <summary>
    /// Two additions drawn over the Settings screen of the GameUI while it is open (the GameUI itself is not touched):
    ///  - a "Shop:  [<]  AR stall  [>]" picker between the sliders and the Close button,
    ///  - the pixel icons from Interface/Options beside "Music" and "Effects" (a crossed icon when the slider is at 0).
    /// Positions are fractions of the screen, the same ones the GameUI uses for its sliders (Music at 0.62, Effects at 0.45, Close at 0.20).
    /// </summary>
    public sealed partial class ShopUI
    {
        const float MusicRowY = 0.62f + 0.03f, EffectsRowY = 0.45f + 0.03f, LookRowY = 0.275f;

        RectTransform _settingsRoot;
        Image _musicIcon, _soundIcon;
        TMP_Text _lookText;
        ShopButton _lookPrev, _lookNext;

        void BuildSettingsOverlay()
        {
            _settingsRoot = NewRect("SettingsOverlay", _launchSafe);
            Stretch(_settingsRoot);

            _musicIcon = SettingsIcon("MusicIcon", _skin.iconMusic, MusicRowY);
            _soundIcon = SettingsIcon("SoundIcon", _skin.iconSound, EffectsRowY);

            var label = Txt(_settingsRoot, "ShopLabel", "Shop", 56f, Color.white, TextAlignmentOptions.Left, FontStyles.Bold);
            Frac(label.rectTransform, 0.10f, LookRowY - 0.04f, 0.38f, LookRowY + 0.04f);

            _lookPrev = ArrowButton("LookPrev", _skin.iconArrowLeft, "<", 0.44f);
            _lookNext = ArrowButton("LookNext", _skin.iconArrowRight, ">", 0.89f);
            _lookPrev.onClick = OnLookArrow;
            _lookNext.onClick = OnLookArrow;

            _lookText = FitTxt(_settingsRoot, "LookText", ShopSettings.Label(ShopSettings.Look), 56f, 28f, _skin.gold, TextAlignmentOptions.Center, FontStyles.Bold);
            AnchorCentre(_lookText.rectTransform, 0.665f, LookRowY, new Vector2(360f, 100f));

            _settingsRoot.gameObject.SetActive(false);
        }

        Image SettingsIcon(string name, Sprite sprite, float y)
        {
            var img = Img(_settingsRoot, name, sprite, new Color(0.7f, 0.75f, 0.78f, 1f), false);
            AnchorCentre(img.rectTransform, 0.055f, y, new Vector2(72f, 72f));
            img.preserveAspect = true;
            return img;
        }

        ShopButton ArrowButton(string name, Sprite sprite, string fallbackLabel, float x)
        {
            var b = Btn(_settingsRoot, name, sprite == null ? fallbackLabel : null, sprite, null, null, 0f, 0f, 100f, 110f, 56f, Color.white, new Color(0.25f, 0.27f, 0.32f));
            AnchorCentre(b.image.rectTransform, x, LookRowY, new Vector2(100f, 110f));
            b.image.preserveAspect = true;
            return b;
        }

        static void Frac(RectTransform rt, float x0, float y0, float x1, float y1)
        {
            rt.anchorMin = new Vector2(x0, y0); rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }

        void OnLookArrow()
        {
            ShopSettings.Toggle();
            RefreshLookText();
        }

        void RefreshLookText()
        {
            if (_lookText != null) _lookText.text = ShopSettings.Label(ShopSettings.Look);
        }

        /// <summary>The GameController says whether the Settings screen is open (the overlay is only shown with it).</summary>
        public void SetSettingsOverlay(bool on)
        {
            if (_settingsRoot == null || _settingsRoot.gameObject.activeSelf == on) return;
            _settingsRoot.gameObject.SetActive(on);
            if (on) { RefreshLookText(); UpdateSettingsOverlay(); }
        }

        void UpdateSettingsOverlay()
        {
            if (_settingsRoot == null || !_settingsRoot.gameObject.activeSelf) return;
            if (_musicIcon != null && _skin.iconMusic != null)
                _musicIcon.sprite = (Game.GameAudio.MusicSlider > 0.001f || _skin.iconMusicOff == null) ? _skin.iconMusic : _skin.iconMusicOff;
            if (_soundIcon != null && _skin.iconSound != null)
                _soundIcon.sprite = (Game.GameAudio.EffectsSlider > 0.001f || _skin.iconSoundOff == null) ? _skin.iconSound : _skin.iconSoundOff;
        }
    }
}

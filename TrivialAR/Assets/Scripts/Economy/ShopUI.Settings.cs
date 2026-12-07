// File: Assets/Scripts/Economy/ShopUI.Settings.cs
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Economy.ShopWidgets;

namespace Economy
{
    /// <summary>
    /// The Settings window. The GameUI still owns the Settings screen (it opens and closes it, and it is what makes the screen modal),
    /// but when the GameController says so the GameUI hides its own old panel and this window is drawn instead, on its own canvas above
    /// every other menu (sorting order 130), with a full-screen backdrop that takes every tap.
    ///
    /// Layout: the ornate Citadel window, tabs along the top (Gameplay, Audio; a tab only exists when it has settings in it, so there is
    /// no Graphics tab until there are graphics settings), and one page per tab:
    ///  - Gameplay: the shop look as two large cards, 2D Shop and AR Stall (the whole card is the button). Saved at once by ShopSettings.
    ///  - Audio: Music and Effects, big sliders with a 180-unit tall touch area. Saved through GameAudio, exactly as before.
    /// The window is scaled down to fit inside the safe area on short or wide screens.
    /// </summary>
    public sealed partial class ShopUI
    {
        /// <summary>The Close button (or the X) of the Settings window was tapped. The GameController closes the GameUI's Settings screen.</summary>
        public event Action SettingsCloseRequested;

        // the window, in the units of the 982 x SetWinH Citadel frame (drawn at 2x)
        const float SetWinH = 1350f;
        const float SetPageY = 380f, SetPageH = 760f;
        const float SetTabY = 236f, SetTabH = 120f;
        const float SetSliderHitH = 180f;
        const int SetTabGameplay = 0, SetTabAudio = 1;

        Canvas _settingsCanvas;
        CanvasScaler _settingsScaler;
        RectTransform _settingsSafe, _settingsRoot, _settingsWindow;

        ShopButton[] _setTabs;
        RectTransform[] _setPages;
        int _setTab = SetTabGameplay;

        SettingsCard _cardFlat, _cardAr;
        SettingsSlider _setMusic, _setEffects;
        SettingsSlider _setDrag;        // the slider being dragged, if any

        sealed class SettingsCard
        {
            public ShopButton button;
            public GameObject glow;
            public Image radioFill;
            public TMP_Text status;
        }

        sealed class SettingsSlider
        {
            public bool music;
            public RectTransform hit, rail, handle;
            public Image fill, icon;
            public TMP_Text value;
        }

        // ------------------------------------------------------------------ build
        void BuildSettingsOverlay()
        {
            _settingsCanvas = MakeCanvas("ShopSettingsCanvas", 130, out _settingsScaler, out _settingsSafe);

            // full-screen backdrop (also under the notch): hides the menus behind and takes every tap that misses the window
            var dim = Img(_settingsCanvas.transform, "Backdrop", null, new Color(0.02f, 0.02f, 0.04f, 0.88f), true);
            Stretch(dim.rectTransform);
            dim.transform.SetAsFirstSibling();

            _settingsRoot = NewRect("Settings", _settingsSafe);
            Stretch(_settingsRoot);

            var frameImg = Img(_settingsRoot, "Window", _skin.frame, new Color(0.13f, 0.11f, 0.10f, 1f), true);
            AnchorCentre(frameImg.rectTransform, 0.5f, 0.5f, new Vector2(FrameW, SetWinH));
            _settingsWindow = frameImg.rectTransform;
            var w = _settingsWindow;

            // title on the pale plate, with the Citadel cog beside it
            if (_skin.iconSettings != null)
            {
                var cog = Img(w, "TitleIcon", _skin.iconSettings, Color.white, false);
                Place(cog.rectTransform, 268f, 46f, 60f, 60f);
                cog.preserveAspect = true;
            }
            var title = FitTxt(w, "Title", "Settings", 60f, 30f, _skin.ink, TextAlignmentOptions.Center, FontStyles.Bold);
            Place(title.rectTransform, 300f, 24f, 434f, 104f);

            // X in the round socket: the picture stays 70 x 70, the touch area around it is 150 x 150
            var closeHit = Btn(w, "CloseArea", null, null, null, null, 869f, 5f, 150f, 150f, 30f, Color.white, Color.clear);
            closeHit.invisible = true;
            closeHit.tapSound = true;
            closeHit.Apply();
            closeHit.onClick = RequestSettingsClose;
            var x = Img(closeHit.transform, "X", _skin.closeNormal, new Color(0.6f, 0.1f, 0.1f, 1f), false);
            AnchorCentre(x.rectTransform, 0.5f, 0.5f, new Vector2(70f, 70f));
            if (_skin.closeNormal == null)
            {
                var xt = FitTxt(x.transform, "Label", "X", 40f, 20f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
                Stretch(xt.rectTransform);
            }

            // tabs (only the ones that have settings: there are no graphics settings yet, so there is no Graphics tab)
            string[] tabNames = { "Gameplay", "Audio" };
            _setTabs = new ShopButton[tabNames.Length];
            _setPages = new RectTransform[tabNames.Length];
            const float gap = 20f;
            float tabW = (InnerW - gap * (tabNames.Length - 1)) / tabNames.Length;
            for (int i = 0; i < tabNames.Length; i++)
            {
                int idx = i;
                var tab = SettingsBtn(w, "Tab" + tabNames[i], tabNames[i], _skin.tabNormal, null, _skin.tabSelected,
                                      InnerX + i * (tabW + gap), SetTabY, tabW, SetTabH, 46f, new Color(0.24f, 0.22f, 0.20f, 1f));
                tab.onClick = () => SelectSettingsTab(idx);
                _setTabs[i] = tab;

                var page = NewRect("Page" + tabNames[i], w);
                Place(page, InnerX, SetPageY, InnerW, SetPageH);
                _setPages[i] = page;
            }

            BuildGameplayPage(_setPages[SetTabGameplay]);
            BuildAudioPage(_setPages[SetTabAudio]);

            // Close
            var close = SettingsBtn(w, "CloseButton", "Close",
                                    _skin.buttonWideNormal != null ? _skin.buttonWideNormal : _skin.buttonNormal,
                                    _skin.buttonWidePressed != null ? _skin.buttonWidePressed : _skin.buttonPressed, null,
                                    (FrameW - 600f) * 0.5f, 1160f, 600f, 130f, 52f, new Color(0.55f, 0.12f, 0.10f, 1f));
            close.disabled = _skin.buttonWideDisabled != null ? _skin.buttonWideDisabled : _skin.buttonDisabled;
            close.onClick = RequestSettingsClose;

            SelectSettingsTab(_setTab);
            _settingsCanvas.gameObject.SetActive(false);
            ApplySafeArea();
        }

        /// <summary>
        /// The one button style of the Settings window: a sliced Citadel sprite with normal, pressed, selected and disabled looks
        /// (a missing sprite is a tinted box), a bold centred label, at least 120 units tall, and the interface tap sound.
        /// </summary>
        ShopButton SettingsBtn(Transform parent, string name, string label, Sprite normal, Sprite pressed, Sprite selected,
                               float x, float y, float w, float h, float fontSize, Color fallback)
        {
            h = Mathf.Max(h, MinTouch);
            var b = Btn(parent, name, label, normal, pressed, null, x, y, w, h, fontSize, _skin.text, fallback);
            b.selectedSprite = selected;
            b.tapSound = true;
            b.Apply();
            return b;
        }

        // ------------------------------------------------------------------ Gameplay: the shop look
        void BuildGameplayPage(RectTransform page)
        {
            var head = FitTxt(page, "Heading", "Shop", 52f, 30f, _skin.gold, TextAlignmentOptions.Left, FontStyles.Bold);
            Place(head.rectTransform, 0f, 0f, InnerW, 64f);
            var sub = FitTxt(page, "Subheading", "Choose how Murray conducts his business.", 34f, 22f, _skin.mutedText, TextAlignmentOptions.Left);
            Place(sub.rectTransform, 0f, 64f, InnerW, 50f);

            const float cardW = 420f, cardH = 600f, cardY = 130f;
            _cardFlat = BuildShopCard(page, "Card2D", ShopLook.Flat, 0f, cardY, cardW, cardH,
                                      "2D Shop", "The shop as a tidy menu. Quick and sensible.");
            _cardAr = BuildShopCard(page, "CardAR", ShopLook.AR, InnerW - cardW, cardY, cardW, cardH,
                                    "AR Stall", "Murray's stall, set up on your own table.");
        }

        SettingsCard BuildShopCard(RectTransform page, string name, ShopLook look, float x, float y, float w, float h, string title, string blurb)
        {
            var card = new SettingsCard();

            // gold edge behind the card, shown when it is the chosen one
            var glow = Img(page, name + "Glow", null, _skin.gold, false);
            Place(glow.rectTransform, x - 8f, y - 8f, w + 16f, h + 16f);
            card.glow = glow.gameObject;

            // the whole card is the button
            card.button = SettingsBtn(page, name, null, _skin.row, null, _skin.tabSelected, x, y, w, h, 40f, new Color(0.14f, 0.13f, 0.12f, 1f));
            card.button.onClick = () => ChooseShopLook(look);
            var c = card.button.transform;

            var art = Img(c, "Art", null, new Color(0.06f, 0.05f, 0.05f, 0.9f), false);
            Place(art.rectTransform, 20f, 24f, w - 40f, 300f);
            if (look == ShopLook.Flat) BuildFlatShopArt(art.rectTransform); else BuildArStallArt(art.rectTransform);

            var t = FitTxt(c, "Title", title, 58f, 32f, _skin.gold, TextAlignmentOptions.Center, FontStyles.Bold);
            Place(t.rectTransform, 20f, 340f, w - 40f, 70f);
            var d = FitTxt(c, "Description", blurb, 34f, 22f, _skin.text, TextAlignmentOptions.Top);
            d.textWrappingMode = TextWrappingModes.Normal;
            Place(d.rectTransform, 24f, 414f, w - 48f, 96f);

            // the selected mark: a small Citadel slot, filled gold when chosen, and a word beside it
            var radio = Img(c, "Radio", _skin.slot, new Color(0.2f, 0.2f, 0.2f, 1f), false);
            Place(radio.rectTransform, 86f, 522f, 52f, 52f);
            card.radioFill = Img(radio.transform, "Fill", null, _skin.gold, false);
            Stretch(card.radioFill.rectTransform);
            card.radioFill.rectTransform.offsetMin = new Vector2(12f, 12f);
            card.radioFill.rectTransform.offsetMax = new Vector2(-12f, -12f);
            card.status = FitTxt(c, "Status", "", 38f, 24f, _skin.text, TextAlignmentOptions.Left, FontStyles.Bold);
            Place(card.status.rectTransform, 152f, 516f, w - 170f, 64f);
            return card;
        }

        // A little shop window: six Citadel slots holding the pictures of the items for sale.
        void BuildFlatShopArt(RectTransform art)
        {
            var bar = Img(art, "Header", _skin.goldBar, new Color(0.45f, 0.36f, 0.22f, 1f), false);
            Place(bar.rectTransform, 30f, 22f, art.sizeDelta.x - 60f, 36f);

            var cfg = ShopConfig.Current;
            int iconIdx = 0;
            const float slot = 92f, gap = 18f;
            float x0 = (art.sizeDelta.x - (3f * slot + 2f * gap)) * 0.5f;
            for (int i = 0; i < 6; i++)
            {
                var s = Img(art, "Slot" + i, _skin.slot, new Color(0.2f, 0.2f, 0.2f, 1f), false);
                Place(s.rectTransform, x0 + (i % 3) * (slot + gap), 76f + (i / 3) * (slot + gap), slot, slot);
                Sprite icon = null;
                if (cfg.catalog != null)
                    while (icon == null && iconIdx < cfg.catalog.Count)
                    {
                        var item = cfg.catalog[iconIdx++];
                        if (item != null) icon = item.icon;
                    }
                if (icon == null) continue;
                var pic = Img(s.transform, "Icon", icon, Color.white, false);
                Stretch(pic.rectTransform);
                pic.rectTransform.offsetMin = new Vector2(12f, 12f);
                pic.rectTransform.offsetMax = new Vector2(-12f, -12f);
                pic.preserveAspect = true;
            }
        }

        // A market stall: a striped awning, Murray's portrait in a Citadel frame, and the counter.
        void BuildArStallArt(RectTransform art)
        {
            float aw = art.sizeDelta.x;
            const int stripes = 6;
            float sw = (aw - 40f) / stripes;
            for (int i = 0; i < stripes; i++)
            {
                var st = Img(art, "Awning" + i, null, i % 2 == 0 ? new Color(0.55f, 0.12f, 0.10f, 1f) : new Color(0.85f, 0.78f, 0.62f, 1f), false);
                Place(st.rectTransform, 20f + i * sw, 18f, sw, 46f);
            }
            var postL = Img(art, "PostL", null, new Color(0.42f, 0.28f, 0.16f, 1f), false);
            Place(postL.rectTransform, 40f, 64f, 14f, 160f);
            var postR = Img(art, "PostR", null, new Color(0.42f, 0.28f, 0.16f, 1f), false);
            Place(postR.rectTransform, aw - 54f, 64f, 14f, 160f);

            var frame = Img(art, "PortraitFrame", _skin.slot, new Color(0.08f, 0.08f, 0.08f, 1f), false);
            Place(frame.rectTransform, (aw - 150f) * 0.5f, 74f, 150f, 150f);
            var data = Game.MerchantDialogue.Current;
            Sprite portrait = data != null ? data.portrait : null;
            var p = Img(frame.transform, "Portrait", portrait, new Color(0.22f, 0.20f, 0.17f, 1f), false);
            Stretch(p.rectTransform);
            p.rectTransform.offsetMin = new Vector2(12f, 12f);
            p.rectTransform.offsetMax = new Vector2(-12f, -12f);
            p.preserveAspect = true;
            if (portrait == null)
            {
                var m = FitTxt(p.transform, "Initial", "M", 80f, 40f, _skin.gold, TextAlignmentOptions.Center, FontStyles.Bold);
                Stretch(m.rectTransform);
            }

            var counter = Img(art, "Counter", null, new Color(0.45f, 0.30f, 0.18f, 1f), false);
            Place(counter.rectTransform, 24f, 216f, aw - 48f, 64f);
            var top = Img(art, "CounterTop", null, new Color(0.62f, 0.44f, 0.26f, 1f), false);
            Place(top.rectTransform, 16f, 210f, aw - 32f, 14f);
        }

        void ChooseShopLook(ShopLook look)
        {
            ShopSettings.Set(look);         // saved at once (PlayerPrefs), and ShopSettings.Changed is raised
            RefreshShopCards();
        }

        void RefreshShopCards()
        {
            bool ar = ShopSettings.IsAr;
            RefreshShopCard(_cardFlat, !ar);
            RefreshShopCard(_cardAr, ar);
        }

        void RefreshShopCard(SettingsCard card, bool chosen)
        {
            if (card == null) return;
            card.glow.SetActive(chosen);
            card.button.selected = chosen;
            card.button.Apply();
            card.radioFill.enabled = chosen;
            card.status.text = chosen ? "Selected" : "Tap to choose";
            card.status.color = chosen ? _skin.gold : _skin.mutedText;
        }

        // ------------------------------------------------------------------ Audio: Music and Effects
        void BuildAudioPage(RectTransform page)
        {
            _setMusic = BuildSettingsSlider(page, "Music", "Music", true, 30f);
            _setEffects = BuildSettingsSlider(page, "Effects", "Effects", false, 350f);

            var hint = FitTxt(page, "Hint", "Let go of Effects to hear a sample.", 32f, 22f, _skin.mutedText, TextAlignmentOptions.Center, FontStyles.Italic);
            Place(hint.rectTransform, 0f, 670f, InnerW, 50f);
        }

        SettingsSlider BuildSettingsSlider(RectTransform page, string name, string label, bool music, float y)
        {
            var s = new SettingsSlider { music = music };

            s.icon = Img(page, name + "Icon", music ? _skin.iconMusic : _skin.iconSound, new Color(0.7f, 0.75f, 0.78f, 1f), false);
            Place(s.icon.rectTransform, 0f, y, 80f, 80f);
            s.icon.preserveAspect = true;
            if (s.icon.sprite == null) s.icon.enabled = false;

            var l = FitTxt(page, name + "Label", label, 56f, 30f, _skin.text, TextAlignmentOptions.Left, FontStyles.Bold);
            Place(l.rectTransform, 100f, y, 480f, 80f);
            s.value = FitTxt(page, name + "Value", "70%", 52f, 30f, _skin.gold, TextAlignmentOptions.Right, FontStyles.Bold);
            Place(s.value.rectTransform, 600f, y, InnerW - 600f, 80f);

            // the touch area: the full width and 180 units tall, so the thumb does not have to find the bar
            var hitImg = Img(page, name + "Slider", null, new Color(1f, 1f, 1f, 0f), true);
            Place(hitImg.rectTransform, 0f, y + 90f, InnerW, SetSliderHitH);
            s.hit = hitImg.rectTransform;

            var bar = Img(s.hit, "Bar", _skin.sliderTrack, new Color(0.10f, 0.10f, 0.11f, 1f), false);
            Place(bar.rectTransform, 0f, (SetSliderHitH - 56f) * 0.5f, InnerW, 56f);

            // the rail is the part of the bar the value maps onto (inside the bar's pointed ends)
            s.rail = NewRect("Rail", bar.transform);
            Stretch(s.rail);
            s.rail.offsetMin = new Vector2(30f, 14f);
            s.rail.offsetMax = new Vector2(-30f, -14f);

            s.fill = Img(s.rail, "Fill", _skin.sliderFill, new Color(0.75f, 0.16f, 0.12f, 1f), false);
            Stretch(s.fill.rectTransform);
            s.fill.type = Image.Type.Filled;
            s.fill.fillMethod = Image.FillMethod.Horizontal;
            s.fill.fillOrigin = (int)Image.OriginHorizontal.Left;

            var h = Img(s.rail, "Handle", _skin.slot, new Color(0.2f, 0.2f, 0.2f, 1f), false);
            h.rectTransform.anchorMin = h.rectTransform.anchorMax = new Vector2(0.7f, 0.5f);
            h.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            h.rectTransform.anchoredPosition = Vector2.zero;
            h.rectTransform.sizeDelta = new Vector2(112f, 112f);
            s.handle = h.rectTransform;
            var knob = Img(h.transform, "Knob", null, _skin.gold, false);
            Stretch(knob.rectTransform);
            knob.rectTransform.offsetMin = new Vector2(22f, 22f);
            knob.rectTransform.offsetMax = new Vector2(-22f, -22f);
            return s;
        }

        void RefreshSettingsSlider(SettingsSlider s)
        {
            if (s == null) return;
            float v = s.music ? Game.GameAudio.MusicSlider : Game.GameAudio.EffectsSlider;
            s.fill.fillAmount = v;
            s.handle.anchorMin = s.handle.anchorMax = new Vector2(v, 0.5f);
            s.handle.anchoredPosition = Vector2.zero;
            float scale = _setDrag == s ? 1.12f : 1f;
            s.handle.localScale = new Vector3(scale, scale, 1f);
            s.value.text = Mathf.RoundToInt(v * 100f) + "%";
            if (s.icon != null && s.icon.enabled)
            {
                Sprite on = s.music ? _skin.iconMusic : _skin.iconSound, off = s.music ? _skin.iconMusicOff : _skin.iconSoundOff;
                s.icon.sprite = (v > 0.001f || off == null) ? on : off;      // a crossed icon at 0
            }
        }

        void SetSliderFromPointer(SettingsSlider s, Vector2 screenPos)
        {
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(s.rail, screenPos, null, out local)) return;
            float v = Mathf.Clamp01(Mathf.InverseLerp(s.rail.rect.xMin, s.rail.rect.xMax, local.x));
            if (s.music) Game.GameAudio.SetMusicSlider(v); else Game.GameAudio.SetEffectsSlider(v);
            RefreshSettingsSlider(s);
        }

        void EndSettingsDrag()
        {
            var was = _setDrag;
            _setDrag = null;
            if (was == null) return;
            Game.GameAudio.SaveNow();
            RefreshSettingsSlider(was);
            if (!was.music) Game.GameAudio.PlayPreview();      // let go of Effects: a sample at the new level (as before)
        }

        // Sliders are dragged from raw touch / mouse input, like the buttons. Runs before HandleInput.
        void HandleSettingsSliders()
        {
            Vector2 pos; bool pressedNow, releasedNow, isDown;
            if (!ReadPointer(out pos, out pressedNow, out releasedNow, out isDown)) { if (_setDrag != null) EndSettingsDrag(); return; }

            if (_setDrag == null)
            {
                if (!pressedNow || _setTab != SetTabAudio) return;
                if (RectTransformUtility.RectangleContainsScreenPoint(_setMusic.hit, pos, null)) _setDrag = _setMusic;
                else if (RectTransformUtility.RectangleContainsScreenPoint(_setEffects.hit, pos, null)) _setDrag = _setEffects;
                if (_setDrag != null) SetSliderFromPointer(_setDrag, pos);
                return;
            }

            SetSliderFromPointer(_setDrag, pos);
            if (releasedNow || !isDown) EndSettingsDrag();
        }

        // ------------------------------------------------------------------ tabs, open, close
        void SelectSettingsTab(int idx)
        {
            if (_setTabs == null || idx < 0 || idx >= _setTabs.Length) return;
            if (_setDrag != null) EndSettingsDrag();
            _setTab = idx;
            for (int i = 0; i < _setTabs.Length; i++)
            {
                _setTabs[i].selected = i == idx;
                _setTabs[i].Apply();
                if (_setTabs[i].label != null) _setTabs[i].label.color = i == idx ? _skin.gold : _skin.text;
                _setPages[i].gameObject.SetActive(i == idx);
            }
            RefreshShopCards();
            RefreshSettingsSlider(_setMusic);
            RefreshSettingsSlider(_setEffects);
        }

        void RequestSettingsClose()
        {
            if (_setDrag != null) EndSettingsDrag();
            Game.GameAudio.SaveNow();
            if (SettingsCloseRequested != null) SettingsCloseRequested();
        }

        /// <summary>The GameController says whether the Settings screen is open (this window is only shown with it). Cheap when nothing changes.</summary>
        public void SetSettingsOverlay(bool on)
        {
            if (_settingsCanvas == null || _settingsCanvas.gameObject.activeSelf == on) return;
            if (!on && _setDrag != null) EndSettingsDrag();
            _settingsCanvas.gameObject.SetActive(on);
            if (on) { SelectSettingsTab(_setTab); FitSettingsWindow(); }
        }

        /// <summary>Whether the Settings window is on screen.</summary>
        public bool SettingsWindowOpen { get { return _settingsCanvas != null && _settingsCanvas.gameObject.activeSelf; } }

        // Scales the window down (never up) so it stays inside the safe area, with a small margin, on any screen shape.
        void FitSettingsWindow()
        {
            if (_settingsWindow == null || _settingsSafe == null) return;
            var r = _settingsSafe.rect;
            if (r.width <= 1f || r.height <= 1f) return;
            float s = Mathf.Min(1f, (r.width - 24f) / FrameW, (r.height - 24f) / SetWinH);
            s = Mathf.Max(0.4f, s);
            if (!Mathf.Approximately(_settingsWindow.localScale.x, s)) _settingsWindow.localScale = new Vector3(s, s, 1f);
        }

        void UpdateSettingsOverlay()
        {
            if (!SettingsWindowOpen) return;
            FitSettingsWindow();
            HandleSettingsSliders();
        }

        // The interface tap (GameEventSounds > Interface > Ui Tap). Silent while that pool is empty.
        static void PlayTapSound()
        {
            Game.GameEventSounds.Current.uiTap.Play();
        }

        static void Frac(RectTransform rt, float x0, float y0, float x1, float y1)
        {
            rt.anchorMin = new Vector2(x0, y0); rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }
    }
}

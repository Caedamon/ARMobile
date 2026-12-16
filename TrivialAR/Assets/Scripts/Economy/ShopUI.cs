// File: Assets/Scripts/Economy/ShopUI.cs
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Economy.ShopWidgets;

namespace Economy
{
    /// <summary>
    /// All the shop screens, drawn in code from the sprites of the ShopSkin: the small launcher (Shop button + Gold) on the hub, the shop window,
    /// the "prepare for battle" window (pick scrolls before a fight), the "bring back a hero" window (Scroll of Resurrection), the on-screen
    /// part of the AR shop (Leave, Gold, the sheet about the scroll you tapped) and the Settings window (tabs, shop cards, volume sliders).
    /// It has its own canvases and its own touch handling, and never touches the GameUI. The GameController opens and closes it.
    /// </summary>
    public sealed partial class ShopUI : MonoBehaviour
    {
        public static ShopUI Instance { get; private set; }

        public enum LauncherMode { None, Hub, Roster }

        /// <summary>The shop window was closed.</summary>
        public event Action ShopClosed;
        /// <summary>"Fight!" on the prepare window.</summary>
        public event Action PrepareConfirmed;
        /// <summary>"Back" on the prepare window.</summary>
        public event Action PrepareCancelled;
        /// <summary>A grave was picked in the resurrection window and confirmed.</summary>
        public event Action<Game.FallenFighter> ResurrectChosen;
        /// <summary>The resurrection window was closed without picking anyone.</summary>
        public event Action ResurrectClosed;
        /// <summary>The "Shop" button on the hub, or the "Resurrect" button on the selection screen, was tapped.</summary>
        public event Action ShopRequested, ResurrectRequested;

        // Window frame measurements, in the units of the 982 x N window (the sprite drawn at 2x)
        const float FrameW = 982f;
        const float InnerX = 56f, InnerW = 870f, InnerTop = 216f;

        enum Panel { None, Shop, Prepare, Resurrect, Ar, Vault, VaultAr, LegendsAr }

        ShopSkin _skin;
        static ShopSkin _blankSkin;

        Canvas _launchCanvas, _panelCanvas;
        CanvasScaler _launchScaler, _panelScaler;
        RectTransform _launchSafe, _panelSafe;
        Rect _lastSafe;

        RectTransform _launchRoot;
        ShopButton _shopButton, _resurrectButton;
        GameObject _goldBar, _gemBar;
        TMP_Text _launchGold, _launchGems;
        LauncherMode _mode;
        bool _resListed, _resUsable;
        int _resCount;

        Panel _open;
        RectTransform _shopRoot, _prepareRoot, _resurrectRoot, _arRoot, _dialogRoot;
        TMP_Text _toast;
        float _toastUntil;

        ShopSkin Skin
        {
            get
            {
                var cfg = ShopConfig.Current;
                if (cfg.skin != null) return cfg.skin;
                if (_blankSkin == null) { _blankSkin = ScriptableObject.CreateInstance<ShopSkin>(); _blankSkin.hideFlags = HideFlags.HideAndDontSave; }
                return _blankSkin;
            }
        }

        public bool IsOpen { get { return _open != Panel.None; } }

        // ------------------------------------------------------------------ setup
        void Awake()
        {
            Instance = this;
            _skin = Skin;
            BuildCanvases();
            BuildLauncher();
            BuildToast();
            BuildSettingsOverlay();
            _launchRoot.gameObject.SetActive(false);
            ShopState.Changed += OnStateChanged;
        }

        void OnDestroy()
        {
            ShopState.Changed -= OnStateChanged;
            if (Instance == this) Instance = null;
        }

        void BuildCanvases()
        {
            _launchCanvas = MakeCanvas("ShopLauncherCanvas", 110, out _launchScaler, out _launchSafe);
            _panelCanvas = MakeCanvas("ShopPanelCanvas", 120, out _panelScaler, out _panelSafe);
            _panelCanvas.gameObject.SetActive(false);
            ApplySafeArea();
        }

        Canvas MakeCanvas(string name, int order, out CanvasScaler scaler, out RectTransform safe)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0f;
            go.AddComponent<GraphicRaycaster>();      // lets UiGuard.IsOverUI see the shop (world taps are ignored while it is on screen)
            safe = NewRect("Safe", go.transform);
            Stretch(safe);
            return canvas;
        }

        void ApplySafeArea()
        {
            _lastSafe = Screen.safeArea;
            if (Screen.width <= 0 || Screen.height <= 0) return;
            Vector2 min = _lastSafe.position, max = _lastSafe.position + _lastSafe.size;
            min.x /= Screen.width; min.y /= Screen.height; max.x /= Screen.width; max.y /= Screen.height;
            foreach (var s in new[] { _launchSafe, _panelSafe, _settingsSafe })
            {
                if (s == null) continue;
                s.anchorMin = min; s.anchorMax = max; s.offsetMin = Vector2.zero; s.offsetMax = Vector2.zero;
            }
        }

        // The layout is made for portrait (1080 x 1920): portrait scales by width, landscape by height (same rule as GameUI).
        void AdaptScalers()
        {
            float target = Screen.width > Screen.height ? 1f : 0f;
            if (_launchScaler != null && !Mathf.Approximately(_launchScaler.matchWidthOrHeight, target)) _launchScaler.matchWidthOrHeight = target;
            if (_panelScaler != null && !Mathf.Approximately(_panelScaler.matchWidthOrHeight, target)) _panelScaler.matchWidthOrHeight = target;
            if (_settingsScaler != null && !Mathf.Approximately(_settingsScaler.matchWidthOrHeight, target)) _settingsScaler.matchWidthOrHeight = target;
        }

        // ------------------------------------------------------------------ the launcher (on the hub and the selection screen)
        void BuildLauncher()
        {
            _launchRoot = NewRect("Launcher", _launchSafe);
            Stretch(_launchRoot);

            // Gold readout above the Shop button (hub only)
            var barImg = Img(_launchRoot, "GoldBar", _skin.goldBar, new Color(0.08f, 0.07f, 0.06f, 0.9f), false);
            AnchorCentre(barImg.rectTransform, 0.16f, 0.69f, new Vector2(290f, 64f));
            _goldBar = barImg.gameObject;
            var coin = Img(barImg.transform, "Coin", _skin.coin, _skin.gold, false);
            Place(coin.rectTransform, 14f, 12f, 32f, 40f);
            _launchGold = FitTxt(barImg.transform, "Gold", "0", 36f, 20f, _skin.gold, TextAlignmentOptions.Right, FontStyles.Bold);
            Place(_launchGold.rectTransform, 54f, 6f, 222f, 52f);

            // Gem readout just above the Gold (hub only). Gems are earn-only: boss victories.
            var gemImg = Img(_launchRoot, "GemBar", _skin.goldBar, new Color(0.08f, 0.07f, 0.06f, 0.9f), false);
            AnchorCentre(gemImg.rectTransform, 0.16f, 0.73f, new Vector2(290f, 64f));
            _gemBar = gemImg.gameObject;
            if (_skin.gemSmall != null)
            {
                var gemIcon = Img(gemImg.transform, "Gem", _skin.gemSmall, Color.white, false);
                gemIcon.preserveAspect = true;
                Place(gemIcon.rectTransform, 8f, 6f, 44f, 52f);
            }
            else
            {
                var gemIcon = Img(gemImg.transform, "Gem", null, BossDifficulties.Colour(BossDifficulty.Normal), false);   // a small diamond
                Place(gemIcon.rectTransform, 16f, 16f, 30f, 30f);
                gemIcon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                gemIcon.rectTransform.anchoredPosition = new Vector2(31f, -32f);   // turned about its own centre
                gemIcon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            }
            _launchGems = FitTxt(gemImg.transform, "Gems", "0", 36f, 20f, BossDifficulties.Colour(BossDifficulty.Normal), TextAlignmentOptions.Right, FontStyles.Bold);
            Place(_launchGems.rectTransform, 54f, 6f, 222f, 52f);

            _shopButton = Btn(_launchRoot, "ShopButton", "Shop", _skin.buttonNormal, _skin.buttonPressed, _skin.buttonDisabled, 0, 0, 240f, 110f, 46f, Color.white, new Color(0.55f, 0.12f, 0.10f));
            AnchorCentre(_shopButton.image.rectTransform, 0.16f, 0.63f, new Vector2(240f, 110f));
            _shopButton.onClick = () => { if (ShopRequested != null) ShopRequested(); };

            _resurrectButton = Btn(_launchRoot, "ResurrectButton", "Resurrect a hero", _skin.buttonWideNormal != null ? _skin.buttonWideNormal : _skin.buttonNormal,
                                   _skin.buttonWidePressed != null ? _skin.buttonWidePressed : _skin.buttonPressed,
                                   _skin.buttonWideDisabled != null ? _skin.buttonWideDisabled : _skin.buttonDisabled,
                                   0, 0, 760f, 110f, 44f, Color.white, new Color(0.55f, 0.12f, 0.10f));
            AnchorCentre(_resurrectButton.image.rectTransform, 0.5f, 0.30f, new Vector2(760f, 110f));
            _resurrectButton.onClick = () => { if (ResurrectRequested != null) ResurrectRequested(); };
            BuildVaultButton();     // "Inventory" under the Shop button (ShopUI.Vault.cs)
            BuildLegendsButton();   // "Hall of Legends" under Inventory (ShopUI.Legends.cs)
            RefreshGoldTexts();
        }

        /// <summary>The GameController tells the launcher what to show. Cheap: it only does something when a value changed.</summary>
        public void SetLauncher(LauncherMode mode, bool resurrectListed, bool resurrectUsable, int scrolls)
        {
            if (mode == _mode && resurrectListed == _resListed && resurrectUsable == _resUsable && scrolls == _resCount) return;
            _mode = mode; _resListed = resurrectListed; _resUsable = resurrectUsable; _resCount = scrolls;
            RefreshLauncher();
        }

        void RefreshLauncher()
        {
            bool visible = _mode != LauncherMode.None && _open == Panel.None;
            _launchRoot.gameObject.SetActive(visible);
            if (!visible) return;
            bool hub = _mode == LauncherMode.Hub;
            _shopButton.gameObject.SetActive(hub);
            if (_vaultButton != null) _vaultButton.gameObject.SetActive(hub);
            if (_legendsButton != null) _legendsButton.gameObject.SetActive(hub);
            _goldBar.SetActive(hub);
            if (_gemBar != null) _gemBar.SetActive(hub);
            bool res = _mode == LauncherMode.Roster && _resListed;
            _resurrectButton.gameObject.SetActive(res);
            if (res)
            {
                _resurrectButton.dimmed = !_resUsable;
                _resurrectButton.label.text = _resUsable ? "Resurrect a hero  (" + _resCount + ")" : "Resurrect a hero  (no scroll)";
                _resurrectButton.Apply();
            }
            RefreshGoldTexts();
        }

        void OnStateChanged() { RefreshGoldTexts(); }

        void RefreshGoldTexts()
        {
            string g = Gold(Wallet.Gold);
            if (_launchGold != null) _launchGold.text = g;
            if (_shopGold != null) _shopGold.text = ShopShowsGems ? GemWallet.Gems.ToString("N0") : g;   // the Ascension tab is paid in Gems
            if (_arGold != null) _arGold.text = g;
            if (_launchGems != null) _launchGems.text = GemWallet.Gems.ToString("N0");
        }

        // ------------------------------------------------------------------ toast (a short message at the top)
        void BuildToast()
        {
            _toast = Txt(_launchSafe, "Toast", "", 42f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            AnchorCentre(_toast.rectTransform, 0.5f, 0.86f, new Vector2(980f, 120f));
            _toast.enableAutoSizing = true; _toast.fontSizeMax = 42f; _toast.fontSizeMin = 24f;
            _toast.gameObject.SetActive(false);
        }

        /// <summary>A line of text that stays a few seconds and fades (for "Scroll of Shielding is active").</summary>
        public void Toast(string text, Color colour, float seconds = 3.5f)
        {
            if (_toast == null) return;
            _toast.text = text; _toast.color = colour;
            _toast.gameObject.SetActive(true);
            _toastUntil = Time.unscaledTime + seconds;
        }

        void UpdateToast()
        {
            if (_toast == null || !_toast.gameObject.activeSelf) return;
            float left = _toastUntil - Time.unscaledTime;
            if (left <= 0f) { _toast.gameObject.SetActive(false); return; }
            var c = _toast.color; c.a = Mathf.Clamp01(left / 0.8f); _toast.color = c;
        }

        // ------------------------------------------------------------------ opening and closing
        public void CloseAll()
        {
            CloseDialog();
            _open = Panel.None;
            _list = null;
            if (_shopRoot != null) _shopRoot.gameObject.SetActive(false);
            if (_prepareRoot != null) _prepareRoot.gameObject.SetActive(false);
            if (_resurrectRoot != null) _resurrectRoot.gameObject.SetActive(false);
            if (_arRoot != null) _arRoot.gameObject.SetActive(false);
            HideVaultPanels();
            HideLegendsPanels();
            if (_panelCanvas != null) _panelCanvas.gameObject.SetActive(false);
            RefreshLauncher();
        }

        void ShowPanel(Panel p, RectTransform root)
        {
            CloseDialog();
            if (_shopRoot != null) _shopRoot.gameObject.SetActive(false);
            if (_prepareRoot != null) _prepareRoot.gameObject.SetActive(false);
            if (_resurrectRoot != null) _resurrectRoot.gameObject.SetActive(false);
            if (_arRoot != null) _arRoot.gameObject.SetActive(false);
            HideVaultPanels();
            HideLegendsPanels();
            _open = p;
            _panelCanvas.gameObject.SetActive(true);
            root.gameObject.SetActive(true);
            RefreshLauncher();
        }

        // ------------------------------------------------------------------ window frame (shared by the three windows)
        /// <summary>Makes a dimmed backdrop and the ornate window with its title and a close button. Returns the window; root is the backdrop.</summary>
        RectTransform BuildFrame(string name, string title, float height, Action onClose, out RectTransform root)
        {
            root = NewRect(name, _panelSafe);
            Stretch(root);
            var dim = Img(root, "Dim", null, new Color(0.02f, 0.02f, 0.04f, 0.72f), true);     // blocks taps behind the window
            Stretch(dim.rectTransform);

            var frameImg = Img(root, "Frame", _skin.frame, new Color(0.13f, 0.11f, 0.10f, 1f), true);
            AnchorCentre(frameImg.rectTransform, 0.5f, 0.5f, new Vector2(FrameW, height));
            var frame = frameImg.rectTransform;

            // the title goes on the pale plate at the top
            var t = FitTxt(frame, "Title", title, 60f, 30f, _skin.ink, TextAlignmentOptions.Center, FontStyles.Bold);
            Place(t.rectTransform, 250f, 24f, 484f, 104f);

            // the close button sits in the round socket at the top right
            var close = Btn(frame, "Close", null, _skin.closeNormal, _skin.closePressed, null, 0, 0, 70f, 70f, 30f, Color.white, new Color(0.7f, 0.1f, 0.1f));
            Place(close.image.rectTransform, 909f, 45f, 70f, 70f);
            close.onClick = onClose;
            if (_skin.closeNormal == null)
            {
                var x = FitTxt(close.transform, "X", "X", 40f, 20f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
                Stretch(x.rectTransform);
            }
            return frame;
        }

        // ------------------------------------------------------------------ a scrolling list
        sealed class ListView
        {
            public RectTransform viewport, content;
            public float offset, contentHeight, viewHeight;

            public void SetContentHeight(float h)
            {
                contentHeight = h;
                content.sizeDelta = new Vector2(content.sizeDelta.x, h);
                ScrollTo(offset);
            }

            public void ScrollTo(float o)
            {
                float max = Mathf.Max(0f, contentHeight - viewHeight);
                offset = Mathf.Clamp(o, 0f, max);
                content.anchoredPosition = new Vector2(0f, offset);
            }
        }

        ListView _list;     // the list of the open window (scrolled by dragging)

        ListView BuildList(RectTransform parent, float x, float y, float w, float h)
        {
            var vp = NewRect("Viewport", parent);
            Place(vp, x, y, w, h);
            vp.gameObject.AddComponent<RectMask2D>();
            var back = Img(vp, "Back", null, new Color(0f, 0f, 0f, 0.28f), true);
            Stretch(back.rectTransform);
            var content = NewRect("Content", vp);
            content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, h);
            return new ListView { viewport = vp, content = content, viewHeight = h };
        }

        static void ClearChildren(RectTransform rt)
        {
            for (int i = rt.childCount - 1; i >= 0; i--)
            {
                var c = rt.GetChild(i).gameObject;
                c.SetActive(false);        // gone at once; Destroy only happens at the end of the frame
                Destroy(c);
            }
        }

        // ------------------------------------------------------------------ "are you sure?"
        void CloseDialog()
        {
            if (_dialogRoot != null) { Destroy(_dialogRoot.gameObject); _dialogRoot = null; }
        }

        void ShowConfirm(string question, string yesLabel, Action yes, Action no = null)
        {
            CloseDialog();
            _dialogRoot = NewRect("Dialog", _panelSafe);
            Stretch(_dialogRoot);
            var dim = Img(_dialogRoot, "Dim", null, new Color(0f, 0f, 0f, 0.6f), true);
            Stretch(dim.rectTransform);

            var box = Img(_dialogRoot, "Box", _skin.dialog, new Color(0.14f, 0.12f, 0.11f, 1f), true);
            AnchorCentre(box.rectTransform, 0.5f, 0.5f, new Vector2(860f, 440f));
            var rt = box.rectTransform;

            var q = FitTxt(rt, "Question", question, 44f, 26f, _skin.text, TextAlignmentOptions.Center, FontStyles.Bold);
            Place(q.rectTransform, 50f, 40f, 760f, 220f);

            var cancel = Btn(rt, "No", "Cancel", _skin.buttonNormal, _skin.buttonPressed, _skin.buttonDisabled, 70f, 295f, 330f, 100f, 42f, Color.white, new Color(0.3f, 0.3f, 0.35f));
            cancel.onClick = () => { CloseDialog(); if (no != null) no(); };
            var ok = Btn(rt, "Yes", yesLabel, _skin.buttonNormal, _skin.buttonPressed, _skin.buttonDisabled, 460f, 295f, 330f, 100f, 42f, Color.white, new Color(0.55f, 0.12f, 0.10f));
            ok.onClick = () => { CloseDialog(); if (yes != null) yes(); };
        }

        // ------------------------------------------------------------------ per-frame
        void Update()
        {
            if (Screen.safeArea != _lastSafe) ApplySafeArea();
            AdaptScalers();
            UpdateToast();
            UpdateSettingsOverlay();
            UpdateMurray();
            HandleInput();
        }

        // ------------------------------------------------------------------ touch and mouse (raw, so it works even where the EventSystem misses touches)
        ShopButton _downButton;
        Vector2 _downPos, _lastPos;
        bool _dragging, _trackList;

        RectTransform ActiveLayer()
        {
            if (_dialogRoot != null) return _dialogRoot;
            if (_open == Panel.Shop) return _shopRoot;
            if (_open == Panel.Prepare) return _prepareRoot;
            if (_open == Panel.Resurrect) return _resurrectRoot;
            if (_open == Panel.Ar) return _arRoot;
            if (_open == Panel.Vault) return _vaultRoot;
            if (_open == Panel.VaultAr) return _vaultArRoot;
            if (_open == Panel.LegendsAr) return _legendsArRoot;
            if (_settingsRoot != null && _settingsRoot.gameObject.activeInHierarchy) return _settingsRoot;
            if (_launchRoot != null && _launchRoot.gameObject.activeInHierarchy) return _launchRoot;
            return null;
        }

        ShopButton ButtonAt(Vector2 pos)
        {
            var layer = ActiveLayer();
            if (layer == null) return null;
            var buttons = layer.GetComponentsInChildren<ShopButton>(false);
            for (int i = buttons.Length - 1; i >= 0; i--)
            {
                var b = buttons[i];
                if (b == null || !b.interactable || b.image == null) continue;
                if (b.clipTo != null && !RectTransformUtility.RectangleContainsScreenPoint(b.clipTo, pos, null)) continue;
                if (RectTransformUtility.RectangleContainsScreenPoint(b.image.rectTransform, pos, null)) return b;
            }
            return null;
        }

        static bool ReadPointer(out Vector2 pos, out bool pressedNow, out bool releasedNow, out bool isDown)
        {
            pos = default(Vector2); pressedNow = releasedNow = isDown = false;
            var ts = Touchscreen.current;
            if (ts != null)
            {
                var press = ts.primaryTouch.press;
                if (press.isPressed || press.wasPressedThisFrame || press.wasReleasedThisFrame)
                {
                    pos = ts.primaryTouch.position.ReadValue();
                    pressedNow = press.wasPressedThisFrame; releasedNow = press.wasReleasedThisFrame; isDown = press.isPressed;
                    return true;
                }
            }
            var mouse = Mouse.current;
            if (mouse != null)
            {
                bool p = mouse.leftButton.wasPressedThisFrame, r = mouse.leftButton.wasReleasedThisFrame, d = mouse.leftButton.isPressed;
                if (p || r || d)
                {
                    pos = mouse.position.ReadValue();
                    pressedNow = p; releasedNow = r; isDown = d;
                    return true;
                }
            }
            return false;
        }

        void HandleInput()
        {
            if (ActiveLayer() == null) { _downButton = null; _dragging = false; return; }

            // mouse wheel over the list
            var mouse = Mouse.current;
            if (mouse != null && _list != null && _dialogRoot == null)
            {
                float wheel = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 0.01f && RectTransformUtility.RectangleContainsScreenPoint(_list.viewport, mouse.position.ReadValue(), null))
                    _list.ScrollTo(_list.offset - Mathf.Sign(wheel) * 90f);
            }

            Vector2 pos; bool pressedNow, releasedNow, isDown;
            if (!ReadPointer(out pos, out pressedNow, out releasedNow, out isDown)) return;

            if (pressedNow)
            {
                _downButton = ButtonAt(pos);
                _downPos = _lastPos = pos;
                _dragging = false;
                _trackList = _list != null && _dialogRoot == null && RectTransformUtility.RectangleContainsScreenPoint(_list.viewport, pos, null);
                if (_downButton != null) _downButton.SetPressed(true);
            }
            else if (isDown && _trackList)
            {
                if (!_dragging && (pos - _downPos).sqrMagnitude > 24f * 24f)
                {
                    _dragging = true;
                    if (_downButton != null) { _downButton.SetPressed(false); _downButton = null; }
                }
                if (_dragging && _list != null)
                {
                    float scale = _panelCanvas != null && _panelCanvas.scaleFactor > 0.01f ? _panelCanvas.scaleFactor : 1f;
                    _list.ScrollTo(_list.offset + (pos.y - _lastPos.y) / scale);      // finger up = list moves up
                }
                _lastPos = pos;
            }

            if (releasedNow)
            {
                var b = _downButton;
                _downButton = null;
                bool wasDrag = _dragging;
                _dragging = false; _trackList = false;
                if (b != null)
                {
                    b.SetPressed(false);
                    if (!wasDrag && b.isActiveAndEnabled && ButtonAt(pos) == b && b.onClick != null)
                    {
                        if (b.tapSound) PlayTapSound();
                        b.onClick();
                    }
                }
            }
        }
    }
}

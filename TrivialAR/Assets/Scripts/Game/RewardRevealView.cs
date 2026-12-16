// File: Assets/Scripts/Game/RewardRevealView.cs
using System;
using System.Collections;
using System.Collections.Generic;
using Economy;
using Fighters;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game
{
    /// <summary>
    /// The reward reveal after a fight: first the hero's experience bar fills (with a level-up for each level gained), then every
    /// reward card slams onto the screen one tap at a time, then a summary of everything. Built in code on its own overlay canvas
    /// (1080 x 1920 reference, like GameUI and ShopUI), made and destroyed by GameController.Rewards.cs.
    ///
    /// Taps (one action per tap, never two):
    ///   something is animating -> it jumps to its end (its sounds stop)
    ///   the current step is finished -> the next card (or the summary, or the end)
    /// It only SHOWS a finished MatchRewards: everything in it was granted and saved before the reveal began.
    /// </summary>
    public sealed class RewardRevealView : MonoBehaviour
    {
        enum Phase { None, XpAnimating, XpDone, CardAnimating, CardDone, Summary, Closing }

        const float CardW = 640f, CardH = 860f;
        const float MinTapGap = 0.12f;   // two taps closer than this count as one (a bouncing finger)

        static readonly Color Dim = new Color(0.02f, 0.02f, 0.04f, 0.82f);
        static readonly Color Panel = new Color(0.06f, 0.06f, 0.09f, 0.92f);
        static readonly Color CardFace = new Color(0.10f, 0.08f, 0.07f, 1f);
        static readonly Color SoftWhite = new Color(0.92f, 0.94f, 0.98f, 1f);
        static readonly Color Parchment = new Color(0.93f, 0.86f, 0.68f, 1f);

        RewardRevealSettings _s;
        MatchRewards _r;
        List<RewardCard> _cards;
        Action _onDone;
        Func<bool> _stillValid;
        Phase _phase = Phase.None;
        int _index = -1;
        Coroutine _anim;
        float _lastTap = -10f;
        bool _done;
        int _gen;        // goes up whenever an animation is cut short or finished: late effects of the old one then do nothing

        // ui
        GameObject _canvasGo;
        CanvasScaler _scaler;
        RectTransform _safe, _shake, _fx;
        TMP_Text _heading, _hint;
        Rect _lastSafe;
        float _shakeTime, _shakeAmp;

        // experience panel
        RectTransform _xpPanel, _xpFill;
        TMP_Text _xpName, _xpLevel, _xpGain, _xpNumbers, _levelUp, _levelLines;
        Image _xpFillImg;

        // cards
        sealed class CardWidget
        {
            public RewardCard data;
            public RectTransform root, body, iconArea, fxLocal, rays;
            public Image border, glow, icon;
            public TMP_Text heading, name, amount, detail;
            public RectTransform bag;     // gold
            public float glowPulse;       // 0 = steady glow
        }
        readonly List<CardWidget> _widgets = new List<CardWidget>();
        CardWidget _current;

        // sound
        AudioSource[] _voices;
        AudioSource[] _coinVoices;
        AudioSource _stinger;
        int _nextVoice;

        // ------------------------------------------------------------------ start / end
        /// <summary>Shows the reveal. onDone runs once, when the player taps past the end. stillValid false (the game left the result) ends it at once.</summary>
        public void Play(MatchRewards rewards, RewardRevealSettings settings, Action onDone, Func<bool> stillValid)
        {
            _r = rewards;
            _s = settings != null ? settings : RewardRevealSettings.Current;
            _onDone = onDone;
            _stillValid = stillValid;
            _cards = rewards.Ordered();
            BuildAudio();
            BuildCanvas();
            StartCoroutine(Begin());
        }

        IEnumerator Begin()
        {
            yield return null;   // let the canvas lay itself out, so the sizes below are real
            Canvas.ForceUpdateCanvases();
            Stinger(_r.outcome);   // 1. the match outcome cue
            if (_r.HasXp) _anim = StartCoroutine(AnimateXp());
            else if (_cards.Count > 0) RevealNext();
            else Close();
        }

        void OnDestroy()
        {
            if (_canvasGo != null) Destroy(_canvasGo);
        }

        void Close()
        {
            if (_phase == Phase.Closing) return;
            _phase = Phase.Closing;
            StopAnim();
            StartCoroutine(CloseWhenReleased());
        }

        // Wait for the finger to come up, then one more frame: the tap that closes the reveal must not also press the
        // Continue button of the result screen that appears under it.
        IEnumerator CloseWhenReleased()
        {
            float waited = 0f;
            while (PointerHeld() && waited < 2f) { waited += Time.unscaledDeltaTime; yield return null; }
            yield return null;
            Finish();
        }

        void Finish()
        {
            if (_done) return;
            _done = true;
            StopSounds();
            var cb = _onDone;
            _onDone = null;
            Destroy(gameObject);
            if (cb != null) cb();
        }

        // ------------------------------------------------------------------ input
        void Update()
        {
            if (_done) return;
            if (_stillValid != null && !_stillValid()) { _onDone = null; Finish(); return; }   // the game moved on without us

            if (Screen.safeArea != _lastSafe) ApplySafeArea();
            if (_scaler != null) _scaler.matchWidthOrHeight = Screen.width > Screen.height ? 1f : 0f;
            UpdateShake();
            UpdateIdleEffects();

            if (_phase == Phase.None || _phase == Phase.Closing) return;
            Vector2 pos;
            if (!AR.ARStagePlacer.TryGetTap(out pos)) return;
            if (Time.unscaledTime - _lastTap < MinTapGap) return;
            _lastTap = Time.unscaledTime;
            OnTap();
        }

        void OnTap()
        {
            switch (_phase)
            {
                case Phase.XpAnimating:
                    StopAnim();
                    ShowXpFinal();
                    break;
                case Phase.XpDone:
                    if (_cards.Count > 0) RevealNext(); else Close();
                    break;
                case Phase.CardAnimating:
                    StopAnim();
                    ShowCardFinal(_current);
                    break;
                case Phase.CardDone:
                    if (_index + 1 < _cards.Count) RevealNext();
                    else if (_cards.Count >= 2) ShowSummary();
                    else Close();
                    break;
                case Phase.Summary:
                    Close();
                    break;
            }
        }

        static bool PointerHeld()
        {
            var ts = Touchscreen.current;
            if (ts != null && ts.primaryTouch.press.isPressed) return true;
            var m = Mouse.current;
            return m != null && m.leftButton.isPressed;
        }

        void StopAnim()
        {
            _gen++;
            if (_anim != null) { StopCoroutine(_anim); _anim = null; }
            StopSounds();
            ClearChildren(_fx);
            if (_current != null) ClearChildren(_current.fxLocal);
            _shakeTime = 0f;
            if (_shake != null) _shake.anchoredPosition = Vector2.zero;
        }

        // ------------------------------------------------------------------ experience
        IEnumerator AnimateXp()
        {
            _phase = Phase.XpAnimating;
            SetHint("");
            _xpPanel.gameObject.SetActive(true);
            Sfx(_s.xpIntro);

            int level = _r.levelBefore, xp = _r.xpBefore;
            SetXpBar(level, xp);
            _xpGain.text = "+0 XP";
            _levelUp.gameObject.SetActive(false);
            _levelLines.text = "";

            // the panel drops in
            yield return Tween(0.25f, t =>
            {
                float k = EaseOutBack(t);
                _xpPanel.localScale = new Vector3(1f, Mathf.Lerp(0.2f, 1f, k), 1f);
            });
            _xpPanel.localScale = Vector3.one;

            if (_s.useFixedTally) Sfx(_s.xpTally);   // a fixed tally, or the ticks below: never both
            float nextTick = 0f;

            int remaining = _r.xpGained, shown = 0, levelsShown = 0;
            float perXp = Mathf.Max(0.3f, _s.xpFillSeconds) / Mathf.Max(1, _r.xpGained);
            int guard = 0;
            while (remaining > 0 && guard++ < 100)
            {
                int need = ProgressionRules.XpToNext(level);
                int take = Mathf.Min(remaining, Mathf.Max(0, need - xp));
                int from = xp, shownFrom = shown;
                float secs = Mathf.Max(0.2f, take * perXp);
                int lv = level;
                yield return Tween(secs, t =>
                {
                    float k = 1f - (1f - t) * (1f - t);
                    int now = from + Mathf.RoundToInt(take * k);
                    SetXpBar(lv, now);
                    int sum = shownFrom + Mathf.RoundToInt(take * k);
                    _xpGain.text = "+" + sum.ToString("N0") + " XP";
                    if (!_s.useFixedTally && t < 1f && Time.unscaledTime >= nextTick)
                    {
                        nextTick = Time.unscaledTime + Mathf.Max(0.02f, _s.xpTickInterval);
                        Sfx(_s.xpTick, 1f + _s.xpTickPitchRise * sum / Mathf.Max(1f, _r.xpGained));
                    }
                });
                xp += take; shown += take; remaining -= take;

                if (xp >= need)
                {
                    // level up
                    level++; xp = 0; levelsShown++;
                    SetXpBar(level - 1, need);
                    Stinger(levelsShown == 1 ? _s.levelUp : _s.additionalLevelUp);   // the first level, then each further one
                    _levelUp.gameObject.SetActive(true);
                    _levelUp.text = levelsShown > 1 ? "LEVEL UP! x" + levelsShown : "LEVEL UP!";
                    _xpLevel.text = "Level " + level;
                    Flash(_s.levelUpColour, 0.35f);
                    Sparkles(_xpPanel, _s.levelUpColour, 14, 300f);
                    Shake(_s.slamShake * 0.5f, 0.25f);
                    yield return Tween(0.3f, t => _levelUp.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.8f, 1f, EaseOutBack(t)));
                    yield return Wait(Mathf.Max(0f, _s.levelUpPause - 0.3f));
                    SetXpBar(level, 0);
                }
            }
            _anim = null;
            Sfx(_s.xpTallyEnd);   // only when the tally ends by itself
            ShowXpFinal();
        }

        // The end state of the experience stage, straight from the saved numbers (so skipping can never show anything else).
        void ShowXpFinal()
        {
            _phase = Phase.XpDone;
            _xpPanel.gameObject.SetActive(true);
            _xpPanel.localScale = Vector3.one;
            SetXpBar(_r.levelAfter, _r.xpAfter);
            _xpGain.text = "+" + _r.xpGained.ToString("N0") + " XP";
            int gained = _r.LevelsGained;
            _levelUp.gameObject.SetActive(gained > 0);
            _levelUp.rectTransform.localScale = Vector3.one;
            if (gained > 0) _levelUp.text = gained > 1 ? "LEVEL UP! x" + gained : "LEVEL UP!";
            _levelLines.text = _r.levelUpLines.Count > 0 ? string.Join("    ", _r.levelUpLines.ToArray()) : "";
            SetHint(_cards.Count > 0 ? _s.tapToReveal : _s.tapToContinue);
        }

        void SetXpBar(int level, int xp)
        {
            int need = Mathf.Max(1, ProgressionRules.XpToNext(level));
            float f = Mathf.Clamp01(xp / (float)need);
            _xpFill.anchorMax = new Vector2(f, 1f);
            _xpFill.offsetMax = Vector2.zero;
            _xpNumbers.text = Mathf.Min(xp, need).ToString("N0") + " / " + need.ToString("N0");
            _xpLevel.text = "Level " + level;
        }

        // ------------------------------------------------------------------ cards
        void RevealNext()
        {
            StopAnim();
            if (_current != null) MoveToShelf();
            _index++;
            if (_index >= _cards.Count) { Close(); return; }
            _current = BuildCard(_cards[_index]);
            _widgets.Add(_current);
            LayoutShelf();
            _anim = StartCoroutine(AnimateCard(_current));
        }

        IEnumerator AnimateCard(CardWidget w)
        {
            _phase = Phase.CardAnimating;
            SetHint("");
            Vector2 centre = CurrentCardCentre();
            float scale = CurrentCardScale();
            float tilt = UnityEngine.Random.Range(-9f, 9f);
            w.root.anchoredPosition = centre;
            SetContentVisible(w, false);

            // 1. the slam: falls from big and see-through onto the table, then the smash
            var cg = w.root.GetComponent<CanvasGroup>();
            yield return Tween(Mathf.Max(0.05f, _s.slamSeconds), t =>
            {
                float k = t * t;   // accelerating, like a fall
                w.root.localScale = Vector3.one * scale * Mathf.Lerp(2.4f, 1f, k);
                w.root.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(tilt * 2.5f, tilt * 0.3f, k));
                cg.alpha = Mathf.Clamp01(t * 3f);
            });
            Sfx(_s.smash);   // the shared impact, once per card (never for single coins or Gems)
            Shake(_s.slamShake, 0.3f);
            Ring(w.root.anchoredPosition, w.data.accent, CardW * scale * 1.4f);
            yield return Tween(0.15f, t =>
            {
                w.root.localScale = Vector3.one * scale * (1f + 0.06f * Mathf.Sin(t * Mathf.PI));
                w.root.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(tilt * 0.3f, 0f, t));
            });
            w.root.localScale = Vector3.one * scale;
            w.root.localRotation = Quaternion.identity;

            // 2. the reward's own moment
            w.heading.gameObject.SetActive(true);
            w.name.gameObject.SetActive(true);
            switch (w.data.kind)
            {
                case RewardKind.Gold:  yield return GoldEffect(w); break;
                case RewardKind.Gems:  yield return GemEffect(w); break;
                case RewardKind.Item:  yield return ItemEffect(w); break;
                case RewardKind.Codex: yield return CodexEffect(w); break;
                default:               yield return OtherEffect(w); break;
            }
            _anim = null;
            ShowCardFinal(w);
        }

        // The finished card: every number final, transient effects gone, persistent looks (glow, rays) on.
        void ShowCardFinal(CardWidget w)
        {
            if (w == null) return;
            _phase = Phase.CardDone;
            _gen++;
            ClearChildren(w.fxLocal);
            w.root.anchoredPosition = CurrentCardCentre();
            w.root.localScale = Vector3.one * CurrentCardScale();
            w.root.localRotation = Quaternion.identity;
            w.root.GetComponent<CanvasGroup>().alpha = 1f;
            SetContentVisible(w, true);
            w.amount.text = AmountText(w.data);
            if (w.bag != null) w.bag.localScale = Vector3.one;
            if (w.icon != null) { w.icon.rectTransform.localScale = Vector3.one; w.icon.rectTransform.localRotation = Quaternion.identity; }
            if (w.data.kind == RewardKind.Gems) FillGemRow(w, w.data.amount, true);
            if (w.data.kind == RewardKind.Codex) SetCodexOpen(w, 1f);
            if (w.rays != null) w.rays.gameObject.SetActive(true);
            if (w.glow != null) w.glow.gameObject.SetActive(true);

            bool last = _index + 1 >= _cards.Count;
            SetHint(!last ? _s.tapToReveal : (_cards.Count >= 2 ? _s.tapForSummary : _s.tapToContinue));
        }

        // ---- gold: coins rain into a money bag while the counter runs up
        IEnumerator GoldEffect(CardWidget w)
        {
            float big = Mathf.Clamp01(w.data.amount / (float)Mathf.Max(1, _s.goldForMaxCoins));
            int coins = Mathf.RoundToInt(Mathf.Lerp(_s.coinsMin, _s.coinsMax, big));
            float secs = Mathf.Lerp(_s.goldSecondsMin, _s.goldSecondsMax, big);
            // overlapping coin jingles: more for more Gold, not one per coin; at most maxCoinVoices at once
            int jingles = _s.JinglesFor(w.data.amount);
            for (int j = 0; j < jingles; j++)
                StartCoroutine(SfxLater(_s.coinDrop, _s.rewardSoundDelay + (j == 0 ? 0f : UnityEngine.Random.Range(0f, secs * 0.85f)), 1f, true));

            // coins: each falls from above the card into the bag's mouth
            var mouth = new Vector2(200f, -235f);   // in the icon area (400 x 400, top-left origin)
            int gen = _gen;
            for (int i = 0; i < coins; i++)
                StartCoroutine(FallingCoin(w, mouth, UnityEngine.Random.Range(0f, secs * 0.8f), gen));

            yield return Tween(secs, t =>
            {
                float k = 1f - Mathf.Pow(1f - t, 3f);
                w.amount.text = "+" + ShopWidgets.Gold(Mathf.RoundToInt(w.data.amount * k));
                w.amount.gameObject.SetActive(true);
                w.bag.localScale = Vector3.one * (1f + 0.04f * Mathf.Sin(t * 40f) * (1f - t));
            });
            w.amount.text = AmountText(w.data);
            Sfx(_s.goldBagFinish);
            Sparkles(w.root, w.data.accent, 10 + Mathf.RoundToInt(10 * big), 260f);
            yield return Tween(0.25f, t => w.amount.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.35f, 1f, EaseOutBack(t)));
        }

        IEnumerator FallingCoin(CardWidget w, Vector2 mouth, float delay, int gen)
        {
            float waited = 0f;
            while (waited < delay) { waited += Time.unscaledDeltaTime; yield return null; }
            if (gen != _gen || w.fxLocal == null) yield break;
            var coin = MakeCoin(w.fxLocal, UnityEngine.Random.Range(40f, 58f));
            var start = new Vector2(mouth.x + UnityEngine.Random.Range(-170f, 170f), UnityEngine.Random.Range(60f, 200f));
            var end = new Vector2(mouth.x + UnityEngine.Random.Range(-40f, 40f), mouth.y);
            float spin = UnityEngine.Random.Range(-720f, 720f);
            float dur = UnityEngine.Random.Range(0.35f, 0.55f);
            for (float t = 0f; t < dur; t += Time.unscaledDeltaTime)
            {
                if (coin == null || gen != _gen) yield break;
                float k = t / dur;
                coin.anchoredPosition = new Vector2(Mathf.Lerp(start.x, end.x, k), Mathf.Lerp(start.y, end.y, k * k));
                coin.localRotation = Quaternion.Euler(0f, 0f, spin * k);
                coin.localScale = new Vector3(Mathf.Abs(Mathf.Cos(k * 9f)) * 0.7f + 0.3f, 1f, 1f);   // tumbling
                yield return null;
            }
            if (coin != null) Destroy(coin.gameObject);
            if (gen == _gen && w.bag != null) w.bag.localScale = Vector3.one * 1.06f;   // the bag bumps as the coin goes in
        }

        // ---- gems: one gem after another, each with a crystalline chime and a burst of sparkles
        IEnumerator GemEffect(CardWidget w)
        {
            int n = Mathf.Max(1, w.data.amount);
            FillGemRow(w, n, false);
            Flash(w.data.accent, 0.25f);
            for (int i = 0; i < n; i++)
            {
                var gem = w.iconArea.Find("Gem" + i) as RectTransform;
                if (gem == null) continue;
                gem.gameObject.SetActive(true);
                Sfx(_s.gemCollect, 1f + _s.gemPitchStep * i);   // once per Gem actually earned, a little higher each time
                w.amount.text = "+" + (i + 1);
                w.amount.gameObject.SetActive(true);
                Sparkles(w.root, w.data.accent, 8, 220f);
                int idx = i;
                yield return Tween(Mathf.Max(0.1f, _s.gemInterval), t =>
                {
                    var g = w.iconArea.Find("Gem" + idx);
                    if (g != null) g.localScale = Vector3.one * Mathf.Lerp(0f, 1f, EaseOutBack(t));
                });
            }
            Shake(_s.slamShake * 0.4f, 0.2f);
            yield return Wait(0.25f);
        }

        // ---- items: the icon pops; the better the quality, the bigger the show
        IEnumerator ItemEffect(CardWidget w)
        {
            int q = Mathf.Clamp(w.data.quality, 0, 2);
            float secs = _s.ItemSeconds(q);
            StartCoroutine(SfxLater(_s.ItemPool(q), _s.rewardSoundDelay, 1f, false));
            if (q >= 1 && w.glow != null) w.glow.gameObject.SetActive(true);
            if (q >= 2)
            {
                if (w.rays != null) w.rays.gameObject.SetActive(true);
                Flash(Color.white, 0.5f);
                Shake(_s.slamShake * 1.2f, 0.5f);
            }
            if (q >= 1) Sparkles(w.root, w.data.accent, q == 2 ? 36 : 14, q == 2 ? 520f : 300f);

            yield return Tween(Mathf.Min(0.5f, secs), t =>
            {
                if (w.icon != null) w.icon.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.2f, 1f, EaseOutBack(t));
                w.amount.gameObject.SetActive(true);
                w.amount.text = AmountText(w.data);
            });
            if (q >= 2)
            {
                // a second, later burst so a Legendary keeps on giving
                yield return Wait(secs * 0.35f);
                Sparkles(w.root, new Color(1f, 1f, 1f, 1f), 20, 420f);
                Shake(_s.slamShake * 0.5f, 0.25f);
            }
            yield return Wait(Mathf.Max(0f, secs - 0.5f - (q >= 2 ? secs * 0.35f : 0f)));
        }

        // ---- codex: the little book opens and the words come in
        IEnumerator CodexEffect(CardWidget w)
        {
            var codexPool = w.data.codexKind == CodexGainKind.Lore ? _s.codexLore
                          : w.data.codexKind == CodexGainKind.Modifier ? _s.codexStat : _s.codexNewEntry;
            StartCoroutine(SfxLater(codexPool, _s.rewardSoundDelay, 1f, false));
            float secs = Mathf.Max(0.3f, _s.codexSeconds);
            yield return Tween(secs * 0.45f, t => SetCodexOpen(w, EaseOutBack(t)));
            Sparkles(w.iconArea, w.data.accent, 10, 200f);
            string full = w.data.detail ?? "";
            w.detail.gameObject.SetActive(true);
            yield return Tween(secs * 0.55f, t =>
            {
                int n = Mathf.RoundToInt(full.Length * t);
                w.detail.text = full.Substring(0, Mathf.Clamp(n, 0, full.Length));
            });
            w.detail.text = full;
        }

        IEnumerator OtherEffect(CardWidget w)
        {
            StartCoroutine(SfxLater(_s.other, _s.rewardSoundDelay, 1f, false));
            Sparkles(w.root, w.data.accent, 10, 260f);
            yield return Tween(Mathf.Max(0.1f, _s.otherSeconds), t =>
            {
                if (w.icon != null) w.icon.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.2f, 1f, EaseOutBack(t));
            });
        }

        static string AmountText(RewardCard c)
        {
            switch (c.kind)
            {
                case RewardKind.Gold: return "+" + ShopWidgets.Gold(c.amount);
                case RewardKind.Gems: return "+" + c.amount;
                case RewardKind.Item: return "x" + Mathf.Max(1, c.amount);
                case RewardKind.Codex: return "";
                default: return c.amount > 0 ? "+" + c.amount.ToString("N0") : "";
            }
        }

        // Before the effect only the frame is seen; the effect brings in the rest. The final state shows everything.
        void SetContentVisible(CardWidget w, bool on)
        {
            w.heading.gameObject.SetActive(on);
            w.name.gameObject.SetActive(on);
            w.amount.gameObject.SetActive(on && !string.IsNullOrEmpty(AmountText(w.data)));
            w.amount.rectTransform.localScale = Vector3.one;
            w.detail.gameObject.SetActive(on);
            if (on) w.detail.text = w.data.detail ?? "";
            if (!on)
            {
                if (w.icon != null) w.icon.rectTransform.localScale = w.data.kind == RewardKind.Item || w.data.kind == RewardKind.Other ? Vector3.zero : Vector3.one;
                if (w.data.kind == RewardKind.Gems) FillGemRow(w, w.data.amount, false);
                if (w.data.kind == RewardKind.Codex) SetCodexOpen(w, 0f);
                if (w.rays != null) w.rays.gameObject.SetActive(false);
                if (w.glow != null) w.glow.gameObject.SetActive(false);
            }
        }

        // ------------------------------------------------------------------ shelf and summary
        void MoveToShelf()
        {
            var w = _current;
            _current = null;
            if (w == null) return;
            ShowCardFinal(w);   // make sure nothing is half-way
            if (w.rays != null) w.rays.gameObject.SetActive(false);
        }

        // Earlier cards sit small in a row along the bottom, newest on the right; as many as fit.
        void LayoutShelf()
        {
            float W = _safe.rect.width, H = _safe.rect.height;
            var shelf = new List<CardWidget>();
            foreach (var w in _widgets) if (w != _current) shelf.Add(w);
            float s = Mathf.Min(0.24f, (H * 0.16f) / CardH);
            float cw = CardW * s + 14f;
            int fit = Mathf.Max(1, Mathf.FloorToInt((W - 40f) / cw));
            int first = Mathf.Max(0, shelf.Count - fit);
            int shown = shelf.Count - first;
            float x0 = W * 0.5f - (shown - 1) * cw * 0.5f;
            for (int i = 0; i < shelf.Count; i++)
            {
                var w = shelf[i];
                bool on = i >= first;
                w.root.gameObject.SetActive(on);
                if (!on) continue;
                w.root.anchoredPosition = new Vector2(x0 + (i - first) * cw, -H * 0.865f);
                w.root.localScale = Vector3.one * s;
                w.root.localRotation = Quaternion.identity;
            }
        }

        void ShowSummary()
        {
            StopAnim();
            if (_current != null) { ShowCardFinal(_current); if (_current.rays != null) _current.rays.gameObject.SetActive(false); }
            _current = null;
            _phase = Phase.Summary;
            _heading.text = _s.heading;

            float W = _safe.rect.width, H = _safe.rect.height;
            float top = _r.HasXp ? H * 0.30f : H * 0.12f, bottom = H * 0.93f;
            int n = _widgets.Count;
            int cols = n <= 4 ? 2 : (n <= 9 ? 3 : 4);
            int rows = Mathf.CeilToInt(n / (float)cols);
            float s = Mathf.Min((W - 60f) / (cols * CardW * 1.08f), (bottom - top) / (rows * CardH * 1.08f));
            s = Mathf.Min(s, 0.45f);
            float cw = CardW * s * 1.08f, ch = CardH * s * 1.08f;
            for (int i = 0; i < n; i++)
            {
                int r = i / cols, c = i % cols;
                int inRow = Mathf.Min(cols, n - r * cols);
                float x0 = W * 0.5f - (inRow - 1) * cw * 0.5f;
                var w = _widgets[i];
                w.root.gameObject.SetActive(true);
                w.root.anchoredPosition = new Vector2(x0 + c * cw, -(top + ch * 0.5f + r * ch));
                w.root.localScale = Vector3.one * s;
                w.root.localRotation = Quaternion.identity;
            }
            SetHint(_s.tapToContinue);
        }

        Vector2 CurrentCardCentre()
        {
            float H = _safe.rect.height, W = _safe.rect.width;
            float y = _r.HasXp ? H * 0.52f : H * 0.44f;
            return new Vector2(W * 0.5f, -y);
        }

        float CurrentCardScale()
        {
            float H = _safe.rect.height, W = _safe.rect.width;
            float room = _r.HasXp ? H * 0.50f : H * 0.62f;
            return Mathf.Min(1f, room / CardH, (W - 80f) / CardW);
        }

        // ------------------------------------------------------------------ building
        void BuildCanvas()
        {
            _canvasGo = new GameObject("RewardReveal_Canvas");
            _canvasGo.transform.SetParent(transform, false);
            var canvas = _canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 150;   // over GameUI (100), under the boss intro (5000)
            _scaler = _canvasGo.AddComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _scaler.referenceResolution = new Vector2(1080f, 1920f);
            _scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            _scaler.matchWidthOrHeight = Screen.width > Screen.height ? 1f : 0f;
            _canvasGo.AddComponent<GraphicRaycaster>();

            var dim = ShopWidgets.Img(_canvasGo.transform, "Dim", null, Dim, true);   // blocks taps to anything underneath
            ShopWidgets.Stretch(dim.rectTransform);

            _shake = ShopWidgets.NewRect("Shake", _canvasGo.transform);
            ShopWidgets.Stretch(_shake);
            _safe = ShopWidgets.NewRect("SafeArea", _shake);
            ApplySafeArea();

            _heading = ShopWidgets.FitTxt(_safe, "Heading", _s.heading, 72f, 40f, new Color(1f, 0.85f, 0.4f, 1f), TextAlignmentOptions.Center, FontStyles.Bold);
            TopBand(_heading.rectTransform, 0.015f, 0.075f);

            BuildXpPanel();

            _hint = ShopWidgets.FitTxt(_safe, "Hint", "", 44f, 28f, SoftWhite, TextAlignmentOptions.Center, FontStyles.Italic);
            TopBand(_hint.rectTransform, 0.935f, 0.985f);

            _fx = ShopWidgets.NewRect("Effects", _safe);
            ShopWidgets.Stretch(_fx);
        }

        void BuildXpPanel()
        {
            var bg = ShopWidgets.Img(_safe, "XpPanel", null, Panel, false);
            _xpPanel = bg.rectTransform;
            _xpPanel.anchorMin = new Vector2(0.5f, 1f); _xpPanel.anchorMax = new Vector2(0.5f, 1f);
            _xpPanel.pivot = new Vector2(0.5f, 1f);
            _xpPanel.sizeDelta = new Vector2(960f, 300f);
            _xpPanel.anchoredPosition = new Vector2(0f, -170f);

            var line = ShopWidgets.Img(_xpPanel, "Accent", null, _s.xpBarColour, false);
            ShopWidgets.Place(line.rectTransform, 0f, 0f, 960f, 6f);

            _xpName = ShopWidgets.FitTxt(_xpPanel, "Hero", _r.heroName, 52f, 30f, Color.white, TextAlignmentOptions.Left, FontStyles.Bold);
            ShopWidgets.Place(_xpName.rectTransform, 34f, 20f, 560f, 66f);
            _xpLevel = ShopWidgets.FitTxt(_xpPanel, "Level", "", 48f, 30f, _s.levelUpColour, TextAlignmentOptions.Right, FontStyles.Bold);
            ShopWidgets.Place(_xpLevel.rectTransform, 600f, 20f, 326f, 66f);

            var back = ShopWidgets.Img(_xpPanel, "BarBack", null, new Color(1f, 1f, 1f, 0.12f), false);
            ShopWidgets.Place(back.rectTransform, 34f, 98f, 892f, 50f);
            _xpFillImg = ShopWidgets.Img(back.rectTransform, "Fill", null, _s.xpBarColour, false);
            _xpFill = _xpFillImg.rectTransform;
            _xpFill.anchorMin = Vector2.zero; _xpFill.anchorMax = new Vector2(0f, 1f);
            _xpFill.offsetMin = Vector2.zero; _xpFill.offsetMax = Vector2.zero;
            _xpNumbers = ShopWidgets.FitTxt(back.rectTransform, "Numbers", "", 34f, 20f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            ShopWidgets.Stretch(_xpNumbers.rectTransform);

            _xpGain = ShopWidgets.FitTxt(_xpPanel, "Gain", "", 70f, 36f, _s.xpBarColour, TextAlignmentOptions.Left, FontStyles.Bold);
            ShopWidgets.Place(_xpGain.rectTransform, 34f, 160f, 430f, 84f);
            _levelUp = ShopWidgets.FitTxt(_xpPanel, "LevelUp", "LEVEL UP!", 70f, 36f, _s.levelUpColour, TextAlignmentOptions.Right, FontStyles.Bold);
            ShopWidgets.Place(_levelUp.rectTransform, 470f, 160f, 456f, 84f);
            _levelUp.rectTransform.pivot = new Vector2(0.75f, 0.5f);
            _levelUp.gameObject.SetActive(false);
            _levelLines = ShopWidgets.FitTxt(_xpPanel, "LevelLines", "", 34f, 20f, SoftWhite, TextAlignmentOptions.Center);
            ShopWidgets.Place(_levelLines.rectTransform, 34f, 246f, 892f, 46f);

            _xpPanel.gameObject.SetActive(false);
        }

        CardWidget BuildCard(RewardCard c)
        {
            var w = new CardWidget { data = c };
            w.root = ShopWidgets.NewRect("Card " + c.kind, _safe);
            w.root.anchorMin = new Vector2(0f, 1f); w.root.anchorMax = new Vector2(0f, 1f);
            w.root.pivot = new Vector2(0.5f, 0.5f);
            w.root.sizeDelta = new Vector2(CardW, CardH);
            w.root.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            _fx.SetAsLastSibling();

            // behind the card: rays (Legendary) and a glow (Magical and up)
            if (c.kind == RewardKind.Item && c.quality >= 2)
            {
                w.rays = ShopWidgets.NewRect("Rays", w.root);
                ShopWidgets.AnchorCentre(w.rays, 0.5f, 0.5f, Vector2.zero);
                for (int i = 0; i < 12; i++)
                {
                    var ray = ShopWidgets.Img(w.rays, "Ray" + i, null, new Color(c.accent.r, c.accent.g, c.accent.b, 0.22f), false);
                    ShopWidgets.AnchorCentre(ray.rectTransform, 0.5f, 0.5f, new Vector2(70f, 1500f));
                    ray.rectTransform.localRotation = Quaternion.Euler(0f, 0f, i * 15f);
                }
                w.rays.gameObject.SetActive(false);
            }
            if (c.kind == RewardKind.Gems || (c.kind == RewardKind.Item && c.quality >= 1))
            {
                w.glow = Shape(w.root, "Glow", GlowSprite(), new Color(c.accent.r, c.accent.g, c.accent.b, 0.85f));
                ShopWidgets.AnchorCentre(w.glow.rectTransform, 0.5f, 0.5f, new Vector2(CardW * 1.7f, CardH * 1.5f));
                w.glow.gameObject.SetActive(false);
                w.glowPulse = 1f;
            }

            w.border = ShopWidgets.Img(w.root, "Border", _s.cardSprite, c.accent, false);
            ShopWidgets.Stretch(w.border.rectTransform);
            var face = ShopWidgets.Img(w.root, "Face", null, CardFace, false);
            ShopWidgets.Stretch(face.rectTransform);
            face.rectTransform.offsetMin = new Vector2(10f, 10f); face.rectTransform.offsetMax = new Vector2(-10f, -10f);
            if (_s.cardSprite != null) face.color = new Color(0f, 0f, 0f, 0f);   // a real card sprite draws its own face
            w.body = face.rectTransform;

            w.heading = ShopWidgets.FitTxt(w.root, "Heading", c.heading, 44f, 24f, c.accent, TextAlignmentOptions.Center, FontStyles.Bold);
            ShopWidgets.Place(w.heading.rectTransform, 30f, 26f, CardW - 60f, 60f);

            w.iconArea = ShopWidgets.NewRect("Icon", w.root);
            ShopWidgets.Place(w.iconArea, (CardW - 400f) * 0.5f, 100f, 400f, 400f);
            BuildIcon(w);

            w.name = ShopWidgets.FitTxt(w.root, "Name", c.name, 60f, 30f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            ShopWidgets.Place(w.name.rectTransform, 30f, 510f, CardW - 60f, 90f);
            w.amount = ShopWidgets.FitTxt(w.root, "Amount", AmountText(c), 100f, 40f, c.accent, TextAlignmentOptions.Center, FontStyles.Bold);
            ShopWidgets.Place(w.amount.rectTransform, 30f, 600f, CardW - 60f, 110f);
            w.detail = ShopWidgets.FitTxt(w.root, "Detail", c.detail ?? "", 38f, 22f, SoftWhite, TextAlignmentOptions.Center);
            w.detail.overflowMode = TextOverflowModes.Truncate;
            if (c.kind == RewardKind.Codex)
                ShopWidgets.Place(w.detail.rectTransform, 30f, 610f, CardW - 60f, 230f);   // no number: the words get the room
            else
                ShopWidgets.Place(w.detail.rectTransform, 30f, 715f, CardW - 60f, 130f);

            w.fxLocal = ShopWidgets.NewRect("Fx", w.iconArea);
            ShopWidgets.Place(w.fxLocal, 0f, 0f, 400f, 400f);
            return w;
        }

        void BuildIcon(CardWidget w)
        {
            var a = w.iconArea;
            var c = w.data;
            switch (c.kind)
            {
                case RewardKind.Gold:
                {
                    w.bag = ShopWidgets.NewRect("Bag", a);
                    ShopWidgets.Place(w.bag, 50f, 150f, 300f, 250f);
                    w.bag.pivot = new Vector2(0.5f, 0f);
                    w.bag.anchoredPosition = new Vector2(200f, -400f);
                    if (_s.bagSprite != null)
                    {
                        var img = ShopWidgets.Img(w.bag, "Sprite", _s.bagSprite, Color.white, false);
                        img.preserveAspect = true;
                        ShopWidgets.Stretch(img.rectTransform);
                    }
                    else
                    {
                        var brown = new Color(0.50f, 0.32f, 0.15f, 1f);
                        var body = Shape(w.bag, "Body", CircleSprite(), brown);
                        ShopWidgets.Place(body.rectTransform, 10f, 50f, 280f, 200f);
                        var neck = ShopWidgets.Img(w.bag, "Neck", null, brown * 0.85f, false);
                        neck.color = new Color(neck.color.r, neck.color.g, neck.color.b, 1f);
                        ShopWidgets.Place(neck.rectTransform, 95f, 22f, 110f, 50f);
                        var tie = ShopWidgets.Img(w.bag, "Tie", null, new Color(0.95f, 0.75f, 0.25f, 1f), false);
                        ShopWidgets.Place(tie.rectTransform, 85f, 58f, 130f, 14f);
                        var emblem = Shape(w.bag, "Emblem", CircleSprite(), new Color(1f, 0.82f, 0.3f, 1f));
                        ShopWidgets.Place(emblem.rectTransform, 110f, 110f, 80f, 80f);
                    }
                    break;
                }
                case RewardKind.Gems:
                    FillGemRow(w, c.amount, false);
                    break;
                case RewardKind.Codex:
                {
                    var book = ShopWidgets.NewRect("Book", a);
                    ShopWidgets.Place(book, 20f, 60f, 360f, 280f);
                    for (int side = 0; side < 2; side++)
                    {
                        var page = ShopWidgets.Img(book, side == 0 ? "Left" : "Right", null, Parchment, false);
                        ShopWidgets.Place(page.rectTransform, side == 0 ? 0f : 186f, 0f, 174f, 280f);
                        page.rectTransform.pivot = new Vector2(side == 0 ? 1f : 0f, 1f);
                        page.rectTransform.anchoredPosition = new Vector2(side == 0 ? 174f : 186f, 0f);
                        for (int l = 0; l < 7; l++)
                        {
                            var ln = ShopWidgets.Img(page.rectTransform, "Line" + l, null, new Color(0.35f, 0.25f, 0.15f, 0.55f), false);
                            ShopWidgets.Place(ln.rectTransform, 18f, 34f + l * 34f, l == 6 ? 80f : 138f, 6f);
                        }
                    }
                    var spine = ShopWidgets.Img(book, "Spine", null, new Color(0.35f, 0.18f, 0.10f, 1f), false);
                    ShopWidgets.Place(spine.rectTransform, 172f, -6f, 16f, 292f);
                    break;
                }
                default:
                {
                    if (c.icon != null)
                    {
                        w.icon = ShopWidgets.Img(a, "Picture", c.icon, Color.white, false);
                        w.icon.preserveAspect = true;
                        w.icon.type = Image.Type.Simple;
                    }
                    else w.icon = Shape(a, "Picture", CircleSprite(), c.accent);
                    ShopWidgets.AnchorCentre(w.icon.rectTransform, 0.5f, 0.5f, new Vector2(360f, 360f));
                    break;
                }
            }
        }

        // The gems in a row (at most 5 drawn; more are counted only). Made once, shown one by one.
        void FillGemRow(CardWidget w, int amount, bool allVisible)
        {
            int n = Mathf.Clamp(amount, 1, 5);
            float size = n <= 3 ? 130f : 90f;
            float gap = size * 1.1f;
            for (int i = 0; i < n; i++)
            {
                var t = w.iconArea.Find("Gem" + i) as RectTransform;
                if (t == null)
                {
                    t = ShopWidgets.NewRect("Gem" + i, w.iconArea);
                    t.anchorMin = t.anchorMax = new Vector2(0f, 1f);
                    t.pivot = new Vector2(0.5f, 0.5f);
                    t.sizeDelta = new Vector2(size, size * 1.3f);
                    float x = 200f + (i - (n - 1) * 0.5f) * gap;
                    float y = -200f - ((i % 2 == 0) ? 0f : 30f);
                    t.anchoredPosition = new Vector2(x, y);
                    var gemPic = w.data.icon != null ? w.data.icon : _s.gemSprite;   // the boss difficulty's gem, else the reveal's own
                    if (gemPic != null)
                    {
                        var img = ShopWidgets.Img(t, "Sprite", gemPic, Color.white, false);
                        img.preserveAspect = true;
                        ShopWidgets.Stretch(img.rectTransform);
                    }
                    else
                    {
                        // a diamond: a square turned 45 degrees inside a box that is taller than wide
                        var squash = ShopWidgets.NewRect("Shape", t);
                        ShopWidgets.AnchorCentre(squash, 0.5f, 0.5f, new Vector2(size * 0.72f, size * 0.72f));
                        squash.localScale = new Vector3(1f, 1.3f, 1f);
                        var outer = ShopWidgets.Img(squash, "Outer", null, w.data.accent, false);
                        ShopWidgets.Stretch(outer.rectTransform);
                        outer.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                        var inner = ShopWidgets.Img(squash, "Inner", null, Color.Lerp(w.data.accent, Color.white, 0.55f), false);
                        ShopWidgets.AnchorCentre(inner.rectTransform, 0.42f, 0.58f, new Vector2(size * 0.3f, size * 0.3f));
                        inner.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                    }
                }
                t.gameObject.SetActive(allVisible);
                t.localScale = Vector3.one;
            }
        }

        static void SetCodexOpen(CardWidget w, float k)
        {
            var book = w.iconArea.Find("Book");
            if (book == null) return;
            for (int i = 0; i < book.childCount; i++)
            {
                var ch = book.GetChild(i);
                if (ch.name == "Left" || ch.name == "Right") ch.localScale = new Vector3(Mathf.Max(0.02f, k), 1f, 1f);
            }
        }

        void ApplySafeArea()
        {
            if (_safe == null) return;
            _lastSafe = Screen.safeArea;
            if (Screen.width <= 0 || Screen.height <= 0) { ShopWidgets.Stretch(_safe); return; }
            Vector2 min = _lastSafe.position, max = _lastSafe.position + _lastSafe.size;
            min.x /= Screen.width; min.y /= Screen.height;
            max.x /= Screen.width; max.y /= Screen.height;
            _safe.anchorMin = min; _safe.anchorMax = max;
            _safe.offsetMin = Vector2.zero; _safe.offsetMax = Vector2.zero;
        }

        // a full-width band between y0 and y1 (fractions from the top)
        static void TopBand(RectTransform rt, float y0, float y1)
        {
            rt.anchorMin = new Vector2(0.04f, 1f - y1);
            rt.anchorMax = new Vector2(0.96f, 1f - y0);
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }

        void SetHint(string s)
        {
            if (_hint == null) return;
            _hint.text = s ?? "";
        }

        // ------------------------------------------------------------------ effects
        void UpdateIdleEffects()
        {
            float now = Time.unscaledTime;
            foreach (var w in _widgets)
            {
                if (w.rays != null && w.rays.gameObject.activeInHierarchy) w.rays.localRotation = Quaternion.Euler(0f, 0f, now * 20f);
                if (w.glow != null && w.glow.gameObject.activeInHierarchy && w.glowPulse > 0f)
                {
                    var c = w.glow.color;
                    c.a = 0.55f + 0.3f * Mathf.Sin(now * 3f);
                    w.glow.color = c;
                }
            }
            if (_hint != null && !string.IsNullOrEmpty(_hint.text)) _hint.alpha = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(now * 2.2f));
        }

        void Shake(float amount, float seconds)
        {
            if (amount <= 0f) return;
            _shakeAmp = Mathf.Max(_shakeTime > 0f ? _shakeAmp : 0f, amount);
            _shakeTime = Mathf.Max(_shakeTime, seconds);
        }

        void UpdateShake()
        {
            if (_shake == null) return;
            if (_shakeTime <= 0f) { _shake.anchoredPosition = Vector2.zero; return; }
            _shakeTime -= Time.unscaledDeltaTime;
            float a = _shakeAmp * Mathf.Clamp01(_shakeTime * 4f);
            _shake.anchoredPosition = new Vector2(UnityEngine.Random.Range(-a, a), UnityEngine.Random.Range(-a, a));
        }

        void Flash(Color c, float seconds)
        {
            var img = ShopWidgets.Img(_fx, "Flash", null, new Color(c.r, c.g, c.b, 0.6f), false);
            ShopWidgets.Stretch(img.rectTransform);
            img.rectTransform.offsetMin = new Vector2(-200f, -200f); img.rectTransform.offsetMax = new Vector2(200f, 200f);
            StartCoroutine(FadeAndDie(img, 0.6f, seconds, 1f));
        }

        // an expanding ring where a card lands
        void Ring(Vector2 at, Color c, float size)
        {
            var img = Shape(_fx, "Ring", GlowSprite(), new Color(c.r, c.g, c.b, 0.7f));
            img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0f, 1f);
            img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            img.rectTransform.anchoredPosition = at;
            img.rectTransform.sizeDelta = new Vector2(size, size);
            StartCoroutine(FadeAndDie(img, 0.7f, 0.45f, 1.8f));
        }

        // small bright specks flying out from the middle of 'around'
        void Sparkles(RectTransform around, Color c, int count, float reach)
        {
            if (around == null) return;
            Vector3 centreWorld = around.TransformPoint(around.rect.center);
            Vector2 centre = _fx.InverseTransformPoint(centreWorld);
            for (int i = 0; i < count; i++)
            {
                var img = Shape(_fx, "Spark", i % 3 == 0 ? null : CircleSprite(), Color.Lerp(c, Color.white, UnityEngine.Random.value * 0.6f));
                var rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                float s = UnityEngine.Random.Range(10f, 26f);
                rt.sizeDelta = new Vector2(s, s);
                rt.localRotation = Quaternion.Euler(0f, 0f, 45f);
                rt.localPosition = centre;
                float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * UnityEngine.Random.Range(reach * 0.4f, reach);
                StartCoroutine(FlyAndDie(rt, img, centre, centre + dir, UnityEngine.Random.Range(0.4f, 0.8f)));
            }
        }

        IEnumerator FlyAndDie(RectTransform rt, Image img, Vector2 from, Vector2 to, float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                if (rt == null) yield break;
                float k = t / seconds;
                rt.localPosition = Vector2.Lerp(from, to, 1f - (1f - k) * (1f - k));
                var col = img.color; col.a = 1f - k; img.color = col;
                yield return null;
            }
            if (rt != null) Destroy(rt.gameObject);
        }

        IEnumerator FadeAndDie(Image img, float alpha, float seconds, float grow)
        {
            var rt = img.rectTransform;
            Vector2 size = rt.sizeDelta;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                if (img == null) yield break;
                float k = t / seconds;
                var col = img.color; col.a = alpha * (1f - k); img.color = col;
                if (grow != 1f) rt.sizeDelta = size * Mathf.Lerp(1f, grow, k);
                yield return null;
            }
            if (img != null) Destroy(img.gameObject);
        }

        RectTransform MakeCoin(Transform parent, float size)
        {
            Image img;
            if (_s.coinSprite != null) img = ShopWidgets.Img(parent, "Coin", _s.coinSprite, Color.white, false);
            else
            {
                img = Shape(parent, "Coin", CircleSprite(), new Color(0.98f, 0.78f, 0.22f, 1f));
                var inner = Shape(img.transform, "Inner", CircleSprite(), new Color(0.85f, 0.6f, 0.12f, 1f));
                ShopWidgets.AnchorCentre(inner.rectTransform, 0.5f, 0.5f, new Vector2(size * 0.6f, size * 0.6f));
            }
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            return rt;
        }

        // ShopWidgets.Img paints a picture white; these shapes are white pictures that need their colour
        static Image Shape(Transform parent, string name, Sprite sprite, Color colour)
        {
            var img = ShopWidgets.Img(parent, name, sprite, colour, false);
            img.color = colour;
            return img;
        }

        static void ClearChildren(Transform t)
        {
            if (t == null) return;
            for (int i = t.childCount - 1; i >= 0; i--) Destroy(t.GetChild(i).gameObject);
        }

        // ------------------------------------------------------------------ sound (own 2D sources so a skip stops only this sequence)
        void BuildAudio()
        {
            _voices = NewSources(8);
            _coinVoices = NewSources(Mathf.Clamp(_s.maxCoinVoices, 1, 8));
            _stinger = NewSources(1)[0];
        }

        AudioSource[] NewSources(int n)
        {
            var list = new AudioSource[n];
            for (int i = 0; i < n; i++)
            {
                var a = gameObject.AddComponent<AudioSource>();
                a.playOnAwake = false;
                a.spatialBlend = 0f;   // screen UI, not tied to the arena
                list[i] = a;
            }
            return list;
        }

        // One clip of the pool, with its small random pitch and volume (set fresh every time). A missing clip is silent.
        // Loudness follows the Effects slider (GameAudio).
        void Sfx(ArenaSoundPool pool, float pitchMul = 1f) { PlayOn(_voices, pool, pitchMul, true); }

        // Musical cues (outcome, level-ups): a new one stops the one before, so they never pile up.
        void Stinger(ArenaSoundPool pool)
        {
            if (pool == null || _stinger == null || !pool.HasAny) return;
            _stinger.Stop();
            PlayOn(new[] { _stinger }, pool, 1f, true);
        }

        void PlayOn(AudioSource[] sources, ArenaSoundPool pool, float pitchMul, bool steal)
        {
            if (pool == null || sources == null) return;
            var clip = pool.Pick();
            if (clip == null) return;
            float v = Mathf.Clamp01(pool.RandomVolume() * GameAudio.EffectsGain);
            if (v <= 0.0005f) return;
            AudioSource src = null;
            foreach (var x in sources) if (x != null && !x.isPlaying) { src = x; break; }
            if (src == null)
            {
                if (!steal) return;   // all busy (coin jingles): skip this one rather than cut another
                src = sources[_nextVoice % sources.Length];
                _nextVoice++;
            }
            src.Stop();
            src.clip = clip;
            src.volume = v;
            src.pitch = pool.RandomPitch() * pitchMul;
            src.Play();
        }

        // A sound that belongs to the current animation, a moment later. Cancelled if the animation is skipped or ends first.
        IEnumerator SfxLater(ArenaSoundPool pool, float delay, float pitchMul, bool coin)
        {
            int gen = _gen;
            for (float t = 0f; t < delay; t += Time.unscaledDeltaTime) yield return null;
            if (gen != _gen || _done) yield break;
            if (coin) PlayOn(_coinVoices, pool, pitchMul, false);
            else Sfx(pool, pitchMul);
        }

        void StopSounds()
        {
            if (_voices != null) foreach (var a in _voices) if (a != null) a.Stop();
            if (_coinVoices != null) foreach (var a in _coinVoices) if (a != null) a.Stop();
            if (_stinger != null) _stinger.Stop();
        }

        // ------------------------------------------------------------------ little helpers
        static IEnumerator Tween(float seconds, Action<float> step)
        {
            seconds = Mathf.Max(0.0001f, seconds);
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                step(Mathf.Clamp01(t / seconds));
                yield return null;
            }
            step(1f);
        }

        static IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
        }

        static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        static Sprite _circle, _glow;

        static Sprite CircleSprite()
        {
            if (_circle == null) _circle = MakeRadial(64, false);
            return _circle;
        }

        static Sprite GlowSprite()
        {
            if (_glow == null) _glow = MakeRadial(64, true);
            return _glow;
        }

        // soft = a glow that fades to the edge; otherwise a solid disc with a smooth rim
        static Sprite MakeRadial(int size, bool soft)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.hideFlags = HideFlags.DontSave;
            float r = size * 0.5f;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - r, dy = y + 0.5f - r;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / r;
                    float a = soft ? Mathf.Pow(Mathf.Clamp01(1f - d), 2f) : Mathf.Clamp01((1f - d) * r * 0.5f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sp.hideFlags = HideFlags.DontSave;
            return sp;
        }
    }
}

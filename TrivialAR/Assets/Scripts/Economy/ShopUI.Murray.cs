// File: Assets/Scripts/Economy/ShopUI.Murray.cs
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Economy.ShopWidgets;

namespace Economy
{
    /// <summary>
    /// Murray in the 2D shop: his portrait, his name and title, and a dialogue box under the tabs. What he says comes from Game.MerchantTalk (the AR stall
    /// uses the same one); this file only draws it, types it out letter by letter and asks for an idle remark now and then.
    /// </summary>
    public sealed partial class ShopUI
    {
        const float MurrayStripH = 330f;     // about twice the first version: a real portrait and a dialogue box that can be read
        const float CharsPerSecond = 70f;
        const float IdleMin = 12f, IdleMax = 20f;

        Game.MerchantTalk _talk;
        TMP_Text _murrayLine, _murrayName, _murrayTitle, _murrayInitial;
        Image _murrayPortrait;
        float _lineShownAt, _nextIdleAt;
        bool _lineActive;

        void BuildMurrayStrip(RectTransform frame, float y)
        {
            var strip = Img(frame, "MurrayStrip", _skin.row, new Color(0.16f, 0.15f, 0.15f, 1f), false);
            Place(strip.rectTransform, InnerX, y, InnerW, MurrayStripH - 12f);
            var s = strip.rectTransform;

            // the portrait: 292 x 292 (it was 160 x 160)
            var frameImg = Img(s, "PortraitFrame", _skin.slot, new Color(0.08f, 0.08f, 0.08f, 1f), false);
            Place(frameImg.rectTransform, 14f, 13f, 292f, 292f);
            if (_skin.slot != null) frameImg.color = Color.Lerp(Color.white, _skin.gold, 0.9f);

            _murrayPortrait = Img(frameImg.transform, "Portrait", null, new Color(0.22f, 0.20f, 0.17f, 1f), false);
            Place(_murrayPortrait.rectTransform, 22f, 22f, 248f, 248f);
            _murrayPortrait.preserveAspect = true;
            _murrayInitial = Txt(_murrayPortrait.transform, "Initial", "M", 160f, _skin.gold, TextAlignmentOptions.Center, FontStyles.Bold);
            Stretch(_murrayInitial.rectTransform);

            // the text column: x 326 .. 854
            _murrayName = FitTxt(s, "MerchantName", "Murray", 56f, 30f, _skin.gold, TextAlignmentOptions.Left, FontStyles.Bold);
            Place(_murrayName.rectTransform, 326f, 10f, 528f, 66f);
            _murrayTitle = FitTxt(s, "MerchantTitle", "", 28f, 18f, _skin.mutedText, TextAlignmentOptions.Left, FontStyles.Italic);
            Place(_murrayTitle.rectTransform, 326f, 76f, 528f, 40f);

            // what he says: big (up to 40) and it only shrinks to 26 for a very long line
            _murrayLine = FitTxt(s, "MerchantLine", "", 40f, 26f, _skin.text, TextAlignmentOptions.TopLeft);
            _murrayLine.textWrappingMode = TextWrappingModes.Normal;
            _murrayLine.overflowMode = TextOverflowModes.Truncate;
            Place(_murrayLine.rectTransform, 326f, 120f, 528f, 190f);
        }

        /// <summary>Called when the shop window opens: a fresh visit with Murray.</summary>
        void StartMurrayVisit()
        {
            _talk = new Game.MerchantTalk(ShopStock.GoldItems());          // scrolls and books: he has opinions about all of it (the AR stall gives him the same list)
            if (_murrayName != null) _murrayName.text = _talk.MerchantName;
            if (_murrayTitle != null) _murrayTitle.text = _talk.Title;
            if (_murrayPortrait != null)
            {
                bool has = _talk.Portrait != null;
                _murrayPortrait.sprite = has ? _talk.Portrait : null;
                _murrayPortrait.color = has ? Color.white : new Color(0.22f, 0.20f, 0.17f, 1f);
                if (_murrayInitial != null)
                {
                    _murrayInitial.gameObject.SetActive(!has);
                    _murrayInitial.text = string.IsNullOrEmpty(_talk.MerchantName) ? "M" : _talk.MerchantName.Substring(0, 1);
                }
            }
            MurraySay(_talk.Open());
        }

        /// <summary>Someone hears Murray: the 2D shop window is open, or the AR stall is (there the line goes to the shopkeeper's bubble).</summary>
        bool MurrayListening { get { return _talk != null || _open == Panel.Ar; } }

        /// <summary>Murray says something (typed out letter by letter). A null or empty line is ignored. In the AR shop the stall's shopkeeper says it instead.</summary>
        void MurraySay(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            if (_open == Panel.Ar) { if (ArMurraySays != null) ArMurraySays(line); return; }
            if (_murrayLine == null) return;
            _murrayLine.text = line;
            _murrayLine.maxVisibleCharacters = 0;
            _lineShownAt = Time.unscaledTime;
            _lineActive = true;
            _nextIdleAt = Time.unscaledTime + line.Length / CharsPerSecond + Random.Range(IdleMin, IdleMax);
        }

        void UpdateMurray()
        {
            if (_murrayLine == null || _open != Panel.Shop) return;

            if (_lineActive)
            {
                int shown = Mathf.FloorToInt((Time.unscaledTime - _lineShownAt) * CharsPerSecond);
                int total = _murrayLine.text != null ? _murrayLine.text.Length : 0;
                if (shown >= total) { _murrayLine.maxVisibleCharacters = 99999; _lineActive = false; }
                else _murrayLine.maxVisibleCharacters = shown;
            }
            else if (_talk != null && _dialogRoot == null && Time.unscaledTime >= _nextIdleAt)
            {
                MurraySay(_talk.Idle());
            }
        }

        /// <summary>His goodbye, as a toast over the hub (the window is already gone).</summary>
        void MurrayGoodbye()
        {
            if (_talk == null) return;
            string line = _talk.Close();
            if (!string.IsNullOrEmpty(line)) Toast(_talk.MerchantName + ": " + line, _skin.gold, 4.5f);
            _talk = null;
        }
    }
}

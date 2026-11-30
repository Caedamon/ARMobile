// File: Assets/Scripts/Economy/ShopUI.Prepare.cs
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using static Economy.ShopWidgets;

namespace Economy
{
    /// <summary>The "prepare for battle" window: pick the scrolls to read before the fight. They are used up when the fight begins.</summary>
    public sealed partial class ShopUI
    {
        const float PrepFrameH = 1500f, PrepRowH = 210f;

        ListView _prepList;
        TMP_Text _prepSummary;

        /// <summary>Opens the window with every fight scroll the player owns. (The GameController only calls this when there is at least one.)</summary>
        public void ShowPrepare()
        {
            if (_prepareRoot == null) BuildPrepare();
            ScrollEffects.Validate();
            _list = _prepList;
            _list.ScrollTo(0f);
            ShowPanel(Panel.Prepare, _prepareRoot);
            RefreshPrepare();
        }

        void BuildPrepare()
        {
            var frame = BuildFrame("PrepareWindow", "Prepare", PrepFrameH, CancelPrepare, out _prepareRoot);

            var hint = FitTxt(frame, "Hint", "Pick scrolls for this fight. A scroll is used up when the fight begins, and its effect ends with the fight.",
                              30f, 20f, _skin.text, TextAlignmentOptions.Center);
            Place(hint.rectTransform, InnerX + 10f, InnerTop + 4f, InnerW - 20f, 96f);

            _prepList = BuildList(frame, InnerX, InnerTop + 112f, InnerW, 800f);

            _prepSummary = FitTxt(frame, "Summary", "", 32f, 20f, _skin.gold, TextAlignmentOptions.Center, FontStyles.Bold);
            Place(_prepSummary.rectTransform, InnerX, InnerTop + 930f, InnerW, 80f);

            var wideN = _skin.buttonWideNormal != null ? _skin.buttonWideNormal : _skin.buttonNormal;
            var wideP = _skin.buttonWidePressed != null ? _skin.buttonWidePressed : _skin.buttonPressed;
            var wideD = _skin.buttonWideDisabled != null ? _skin.buttonWideDisabled : _skin.buttonDisabled;
            var back = Btn(frame, "Back", "Back", _skin.buttonNormal, _skin.buttonPressed, _skin.buttonDisabled, InnerX + 10f, InnerTop + 1030f, 360f, 110f, 46f, Color.white, new Color(0.3f, 0.3f, 0.35f));
            back.onClick = CancelPrepare;
            var go = Btn(frame, "Fight", "Fight!", wideN, wideP, wideD, InnerX + 410f, InnerTop + 1030f, 440f, 110f, 54f, Color.white, new Color(0.55f, 0.12f, 0.10f));
            go.onClick = ConfirmPrepare;

            _prepareRoot.gameObject.SetActive(false);
        }

        void CancelPrepare()
        {
            CloseAll();
            if (PrepareCancelled != null) PrepareCancelled();
        }

        void ConfirmPrepare()
        {
            ScrollEffects.Validate();
            CloseAll();
            if (PrepareConfirmed != null) PrepareConfirmed();
        }

        void RefreshPrepare()
        {
            if (_prepareRoot == null) return;
            ScrollEffects.Validate();
            float keep = _prepList.offset;
            ClearChildren(_prepList.content);
            float y = RowGap;

            var owned = Inventory.All(i => i.use == ItemUse.BeforeEncounter);
            if (owned.Count == 0)
            {
                var t = Txt(_prepList.content, "Note", "You have no scrolls to read.", 36f, _skin.mutedText, TextAlignmentOptions.Center);
                Place(t.rectTransform, 20f, y + 80f, InnerW - 40f, 120f);
                y += 300f;
            }
            foreach (var o in owned) y = AddPrepareRow(o, y);

            _prepList.SetContentHeight(y);
            _prepList.ScrollTo(keep);

            var names = new List<string>();
            foreach (var a in ScrollEffects.ArmedList) if (a.item != null) names.Add(a.item.FullName(a.quality));
            _prepSummary.text = names.Count == 0 ? "No scrolls picked." : "Ready:  " + string.Join(",  ", names.ToArray());
        }

        float AddPrepareRow(Inventory.Owned o, float y)
        {
            bool ready = ScrollEffects.IsArmed(o.item, o.quality);
            var qc = ItemQualities.Colour(o.quality);

            var row = Img(_prepList.content, "Row_" + o.item.Id + "_" + (int)o.quality, _skin.row, new Color(0.16f, 0.15f, 0.15f, 1f), false);
            Place(row.rectTransform, 6f, y, InnerW - 12f, PrepRowH);
            var r = row.rectTransform;

            AddSlot(r, o.item, qc, 20f, 30f, 150f);

            var name = FitTxt(r, "Name", o.item.FullName(o.quality), 38f, 22f, qc, TextAlignmentOptions.Left, FontStyles.Bold);
            Place(name.rectTransform, 190f, 14f, 450f, 50f);
            var desc = FitTxt(r, "Desc", o.item.Describe(o.quality), 26f, 18f, _skin.text, TextAlignmentOptions.TopLeft);
            Place(desc.rectTransform, 190f, 66f, 450f, 96f);
            var have = FitTxt(r, "Have", "You own " + o.count, 24f, 16f, _skin.mutedText, TextAlignmentOptions.Left);
            Place(have.rectTransform, 190f, 164f, 450f, 36f);

            var b = Btn(r, "Toggle", ready ? "Ready" : "Use", _skin.buttonNormal, _skin.buttonPressed, _skin.buttonDisabled,
                        650f, 62f, 190f, 86f, 42f, ready ? _skin.good : Color.white, ready ? new Color(0.20f, 0.45f, 0.22f) : new Color(0.55f, 0.12f, 0.10f));
            b.clipTo = _prepList.viewport;
            var item = o.item; var quality = o.quality;
            b.onClick = () => { ScrollEffects.Toggle(item, quality); RefreshPrepare(); };    // picking one replaces a picked scroll with the same effect
            return y + PrepRowH + RowGap;
        }
    }
}

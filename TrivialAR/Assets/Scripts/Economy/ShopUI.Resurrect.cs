// File: Assets/Scripts/Economy/ShopUI.Resurrect.cs
using System;
using System.Collections.Generic;
using Fighters;
using Game;
using TMPro;
using UnityEngine;
using static Economy.ShopWidgets;

namespace Economy
{
    /// <summary>The "bring back a hero" window (Scroll of Resurrection): the fallen heroes, and a button to return one.</summary>
    public sealed partial class ShopUI
    {
        const float ResFrameH = 1500f, ResRowH = 230f;

        ListView _resList;
        List<FallenFighter> _graves = new List<FallenFighter>();

        public void ShowResurrect(List<FallenFighter> graves)
        {
            _graves = graves ?? new List<FallenFighter>();
            if (_resurrectRoot == null) BuildResurrect();
            _list = _resList;
            _list.ScrollTo(0f);
            ShowPanel(Panel.Resurrect, _resurrectRoot);
            RefreshResurrect();
        }

        /// <summary>
        /// A Yes / Cancel question over the 3D Book (Resurrect on a memorial, "Take the field" on the Reserve page). Only the question box is shown,
        /// not a shop window; the panel canvas is put away again afterwards unless a shop window was already open.
        /// </summary>
        public void ConfirmOverBook(string question, string yesLabel, Action yes, Action no)
        {
            if (_panelCanvas == null) { if (no != null) no(); return; }
            _panelCanvas.gameObject.SetActive(true);
            ShowConfirm(question, yesLabel, () => { EndConfirmOverBook(); if (yes != null) yes(); }, () => { EndConfirmOverBook(); if (no != null) no(); });
        }

        void EndConfirmOverBook()
        {
            if (_open == Panel.None && _panelCanvas != null) _panelCanvas.gameObject.SetActive(false);
        }

        void BuildResurrect()
        {
            var frame = BuildFrame("ResurrectWindow", "The Fallen", ResFrameH, CloseResurrect, out _resurrectRoot);
            var hint = FitTxt(frame, "Hint", "Choose a fallen hero to bring back. He returns with everything he had earned, and the scroll is used up.",
                              30f, 20f, _skin.text, TextAlignmentOptions.Center);
            Place(hint.rectTransform, InnerX + 10f, InnerTop + 4f, InnerW - 20f, 96f);
            _resList = BuildList(frame, InnerX, InnerTop + 112f, InnerW, ResFrameH - InnerTop - 112f - 70f);
            _resurrectRoot.gameObject.SetActive(false);
        }

        void CloseResurrect()
        {
            CloseAll();
            if (ResurrectClosed != null) ResurrectClosed();
        }

        void RefreshResurrect()
        {
            if (_resurrectRoot == null) return;
            ClearChildren(_resList.content);
            float y = RowGap;
            if (_graves.Count == 0)
            {
                var t = Txt(_resList.content, "Note", "Nobody has fallen yet.", 36f, _skin.mutedText, TextAlignmentOptions.Center);
                Place(t.rectTransform, 20f, y + 80f, InnerW - 40f, 120f);
                y += 300f;
            }
            // the most recent grave first
            for (int i = _graves.Count - 1; i >= 0; i--) y = AddGraveRow(_graves[i], y);
            _resList.SetContentHeight(y);
        }

        float AddGraveRow(FallenFighter g, float y)
        {
            var tint = FighterTiers.Tint(g.tier);
            var row = Img(_resList.content, "Grave_" + y, _skin.row, new Color(0.16f, 0.15f, 0.15f, 1f), false);
            Place(row.rectTransform, 6f, y, InnerW - 12f, ResRowH);
            var r = row.rectTransform;

            var name = FitTxt(r, "Name", g.displayName, 42f, 24f, tint, TextAlignmentOptions.Left, FontStyles.Bold);
            Place(name.rectTransform, 24f, 14f, 600f, 54f);
            var line = FitTxt(r, "Line", FighterTiers.Label(g.tier) + "  -  Level " + g.level + "  -  " + g.wins + (g.wins == 1 ? " win" : " wins"), 28f, 18f, _skin.text, TextAlignmentOptions.Left);
            Place(line.rectTransform, 24f, 72f, 600f, 40f);
            string killer = string.IsNullOrEmpty(g.killerName) ? "Fell in battle." : "Fell to " + g.killerName + (g.killerLevel > 0 ? " (level " + g.killerLevel + ")" : "") + ".";
            var how = FitTxt(r, "How", killer, 26f, 16f, _skin.mutedText, TextAlignmentOptions.Left);
            Place(how.rectTransform, 24f, 114f, 600f, 36f);
            var rec = FitTxt(r, "Record", g.hasSnapshot ? "Returns exactly as he fell." : "An old grave: his stats are rebuilt for his level.", 24f, 16f, _skin.mutedText, TextAlignmentOptions.Left, FontStyles.Italic);
            Place(rec.rectTransform, 24f, 156f, 600f, 36f);

            var b = Btn(r, "Return", "Return", _skin.buttonNormal, _skin.buttonPressed, _skin.buttonDisabled, 640f, 70f, 200f, 90f, 42f, Color.white, new Color(0.55f, 0.12f, 0.10f));
            b.clipTo = _resList.viewport;
            var grave = g;
            b.onClick = () => ShowConfirm("Bring back " + grave.displayName + " (level " + grave.level + ")?\nOne Scroll of Resurrection is used up.", "Resurrect", () =>
            {
                CloseAll();
                if (ResurrectChosen != null) ResurrectChosen(grave);
            });
            return y + ResRowH + RowGap;
        }
    }
}

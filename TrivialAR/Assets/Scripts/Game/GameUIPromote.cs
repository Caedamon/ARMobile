// File: Assets/Scripts/Game/GameUIPromote.cs
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game
{
    /// <summary>The Promote screen as the GameController describes it.</summary>
    public sealed class ExpansionPromoteView
    {
        public string[] rows = new string[0];     // one line per arena-roster hero
        public bool[] ready = new bool[0];        // may this one be promoted?
        public int selected = -1;
        public string company = "";               // "Expansion company: 2 / 6"
        public string murray = "";
        public string hint = "";
        public bool confirming;
        public string question = "";
    }

    /// <summary>
    /// Roster1: the Promote screen, reached from the Expansion deployment screen. Lists the arena-roster heroes; a ready one can be sent to
    /// the Expansion company for good, after one Yes / Cancel question. Built in code on the 1080 x 1920 canvas. Part of GameUI.
    /// </summary>
    public sealed partial class GameUI
    {
        public const int PromoteRows = 4;    // SaveData.RosterMax

        GameObject _promPanel, _promConfirm;
        TMP_Text _promCompany, _promMurray, _promHint, _promQuestion;
        readonly Button[] _promRow = new Button[PromoteRows];
        readonly TMP_Text[] _promRowLabel = new TMP_Text[PromoteRows];

        void BuildPromotePanel()
        {
            if (_promPanel != null || _safe == null) return;
            _promPanel = NewPanel("ExpansionPromotePanel", ExpPanelColour, true);
            var rt = _promPanel.transform;
            TMP_Text l;

            var title = NewText(rt, "PromTitle", "Promote to the Expansion", 64f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            Anchor(title.rectTransform, 0.5f, 0.945f, new Vector2(1000f, 100f));
            _promMurray = NewText(rt, "PromMurray", "", 30f, ExpAmber, TextAlignmentOptions.Center, FontStyles.Italic);
            Anchor(_promMurray.rectTransform, 0.5f, 0.885f, new Vector2(1000f, 110f));
            _promCompany = NewText(rt, "PromCompany", "", 36f, SoftWhite, TextAlignmentOptions.Center, FontStyles.Bold);
            Anchor(_promCompany.rectTransform, 0.5f, 0.82f, new Vector2(1000f, 60f));

            for (int i = 0; i < PromoteRows; i++)
            {
                int row = i;
                _promRow[i] = NewButton(rt, "PromRow" + i, "", 0.5f, 0.73f - i * 0.1f, new Vector2(980f, 170f), ExpSlotColour, out _promRowLabel[i]);
                _promRowLabel[i].fontSize = 32f;
                _promRowLabel[i].fontStyle = FontStyles.Normal;
                _promRowLabel[i].enableAutoSizing = true;
                _promRowLabel[i].fontSizeMin = 22f;
                _promRowLabel[i].fontSizeMax = 32f;
                Wire(_promRow[i], () => ExpCommand(ExpansionCmd.PromotePick, 0, row));
            }

            _promHint = NewText(rt, "PromHint", "", 30f, ExpAmber, TextAlignmentOptions.Center);
            Anchor(_promHint.rectTransform, 0.5f, 0.31f, new Vector2(1000f, 80f));
            _promHint.enableAutoSizing = true;
            _promHint.fontSizeMin = 22f;
            _promHint.fontSizeMax = 30f;

            // the question (hidden until a ready hero is tapped)
            var box = NewImage(rt, "PromConfirm", ExpSlotColour, true);
            Anchor(box.rectTransform, 0.5f, 0.2f, new Vector2(1000f, 300f));
            _promConfirm = box.gameObject;
            _promQuestion = NewText(box.transform, "Question", "", 32f, Color.white, TextAlignmentOptions.Center);
            Anchor(_promQuestion.rectTransform, 0.5f, 0.68f, new Vector2(940f, 170f));
            _promQuestion.enableAutoSizing = true;
            _promQuestion.fontSizeMin = 22f;
            _promQuestion.fontSizeMax = 32f;
            var yes = NewButton(box.transform, "PromYes", "Promote", 0.7f, 0.2f, new Vector2(380f, 100f), Green, out l);
            Wire(yes, () => ExpCommand(ExpansionCmd.PromoteYes, 0, 0));
            var no = NewButton(box.transform, "PromNo", "Cancel", 0.3f, 0.2f, new Vector2(380f, 100f), Grey, out l);
            Wire(no, () => ExpCommand(ExpansionCmd.PromoteNo, 0, 0));

            var back = NewButton(rt, "PromBack", "Back", 0.5f, 0.045f, new Vector2(400f, 110f), Grey, out l);
            Wire(back, () => ExpCommand(ExpansionCmd.PromoteBack, 0, 0));
            _promPanel.SetActive(false);
        }

        /// <summary>Shows (or refreshes) the Promote screen. The deployment screen is hidden while it is open.</summary>
        public void ShowExpansionPromote(ExpansionPromoteView v)
        {
            BuildPromotePanel();
            if (_promPanel == null || v == null) return;
            HideCampPanel();
            if (_expPanel != null) _expPanel.SetActive(false);
            _promPanel.SetActive(true);
            _promPanel.transform.SetAsLastSibling();

            _promMurray.text = v.murray ?? "";
            _promCompany.text = v.company ?? "";
            for (int i = 0; i < PromoteRows; i++)
            {
                bool on = v.rows != null && i < v.rows.Length;
                _promRow[i].gameObject.SetActive(on);
                if (!on) continue;
                bool ok = v.ready != null && i < v.ready.Length && v.ready[i];
                _promRowLabel[i].text = v.rows[i];
                _promRowLabel[i].color = ok ? Color.white : Grey;
                _promRow[i].image.color = i == v.selected ? ExpZoneOn : ExpSlotColour;
            }
            _promHint.text = v.hint ?? "";
            _promConfirm.SetActive(v.confirming);
            _promQuestion.text = v.question ?? "";
        }

        /// <summary>Closes the Promote screen (from HideExpansionPanels, and when going back to the deployment screen).</summary>
        public void HidePromotePanel()
        {
            if (_promPanel != null) _promPanel.SetActive(false);
        }
    }
}

// File: Assets/Scripts/Game/GameUIArmoury.cs
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game
{
    /// <summary>The Expansion Armoury screen as the GameController describes it.</summary>
    public sealed class ExpansionGearView
    {
        public string heroName = "";
        public string heroInfo = "";
        public string mainLabel = "";
        public string offLabel = "";
        public bool mainFilled, offFilled, offLocked;
        public int selectedSlot = -1;          // -1 none, 0 main hand, 1 off hand
        public string listTitle = "";
        public string[] items = new string[0]; // this page of the list
        public string pageLabel = "";
        public bool canPrevPage, canNextPage;
        public string hint = "";
        public string murray = "";
    }

    /// <summary>
    /// The Expansion Armoury (Armoury1), built in code on the 1080 x 1920 canvas the first time it is opened, from the deployment screen:
    /// one hero at a time, the main and off hand, and the stash pieces that fit the chosen hand. Part of GameUI (a partial class).
    /// </summary>
    public sealed partial class GameUI
    {
        public const int GearRows = 4;    // Camp1: four rows, so the middle of the screen stays clear for the preview

        GameObject _gearPanel;
        TMP_Text _gearHero, _gearHeroInfo, _gearMain, _gearOff, _gearListTitle, _gearPage, _gearHint, _gearMurray;
        Button _gearMainButton, _gearOffButton, _gearMainClear, _gearOffClear, _gearPagePrev, _gearPageNext;
        readonly Button[] _gearRow = new Button[GearRows];
        readonly TMP_Text[] _gearRowLabel = new TMP_Text[GearRows];

        void BuildGearPanel()
        {
            if (_gearPanel != null || _safe == null) return;
            // Camp1: see-through in the middle, so the hero being fitted can be seen on the table; the controls sit on two strips
            _gearPanel = NewPanel("ExpansionArmouryPanel", new Color(0f, 0f, 0f, 0f), false);
            var rt = _gearPanel.transform;
            TMP_Text l;
            var topStrip = NewImage(rt, "GearTopStrip", ExpPanelColour, true);
            Anchor(topStrip.rectTransform, 0.5f, 0.85f, new Vector2(1080f, 580f));
            var bottomStrip = NewImage(rt, "GearBottomStrip", ExpPanelColour, true);
            Anchor(bottomStrip.rectTransform, 0.5f, 0.19f, new Vector2(1080f, 730f));

            var title = NewText(rt, "GearTitle", "Armoury", 60f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            Anchor(title.rectTransform, 0.5f, 0.965f, new Vector2(1000f, 80f));
            _gearMurray = NewText(rt, "GearMurray", "", 26f, ExpAmber, TextAlignmentOptions.Center, FontStyles.Italic);
            Anchor(_gearMurray.rectTransform, 0.5f, 0.925f, new Vector2(1000f, 70f));
            _gearMurray.enableAutoSizing = true;
            _gearMurray.fontSizeMin = 20f;
            _gearMurray.fontSizeMax = 26f;

            // hero
            var hPrev = NewButton(rt, "GearHeroPrev", "<", 0.08f, 0.865f, new Vector2(120f, 100f), Grey, out l);
            Wire(hPrev, () => ExpCommand(ExpansionCmd.GearHero, 0, -1));
            var hNext = NewButton(rt, "GearHeroNext", ">", 0.92f, 0.865f, new Vector2(120f, 100f), Grey, out l);
            Wire(hNext, () => ExpCommand(ExpansionCmd.GearHero, 0, 1));
            _gearHero = NewText(rt, "GearHero", "", 42f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            Anchor(_gearHero.rectTransform, 0.5f, 0.875f, new Vector2(760f, 60f));
            _gearHeroInfo = NewText(rt, "GearHeroInfo", "", 26f, SoftWhite, TextAlignmentOptions.Center);
            Anchor(_gearHeroInfo.rectTransform, 0.5f, 0.847f, new Vector2(760f, 44f));

            // the two hands: tap to choose, Unequip to empty
            _gearMainButton = NewButton(rt, "GearMain", "", 0.40f, 0.795f, new Vector2(780f, 100f), ExpSlotColour, out _gearMain);
            _gearMain.fontSize = 32f;
            Wire(_gearMainButton, () => ExpCommand(ExpansionCmd.GearSlot, 0, 0));
            _gearMainClear = NewButton(rt, "GearMainClear", "Unequip", 0.885f, 0.795f, new Vector2(210f, 100f), Grey, out l);
            l.fontSize = 32f;
            Wire(_gearMainClear, () => ExpCommand(ExpansionCmd.GearUnequip, 0, 0));
            _gearOffButton = NewButton(rt, "GearOff", "", 0.40f, 0.735f, new Vector2(780f, 100f), ExpSlotColour, out _gearOff);
            _gearOff.fontSize = 32f;
            Wire(_gearOffButton, () => ExpCommand(ExpansionCmd.GearSlot, 1, 0));
            _gearOffClear = NewButton(rt, "GearOffClear", "Unequip", 0.885f, 0.735f, new Vector2(210f, 100f), Grey, out l);
            l.fontSize = 32f;
            Wire(_gearOffClear, () => ExpCommand(ExpansionCmd.GearUnequip, 1, 0));

            // the stash pieces that fit the chosen hand
            _gearListTitle = NewText(rt, "GearListTitle", "", 32f, ExpAmber, TextAlignmentOptions.Center, FontStyles.Bold);
            Anchor(_gearListTitle.rectTransform, 0.5f, 0.355f, new Vector2(1000f, 50f));
            for (int i = 0; i < GearRows; i++)
            {
                int row = i;
                _gearRow[i] = NewButton(rt, "GearRow" + i, "", 0.5f, 0.31f - i * 0.048f, new Vector2(960f, 84f), ExpSlotColour, out _gearRowLabel[i]);
                _gearRowLabel[i].fontSize = 30f;
                _gearRowLabel[i].fontStyle = FontStyles.Normal;
                Wire(_gearRow[i], () => ExpCommand(ExpansionCmd.GearPick, 0, row));
            }
            _gearPagePrev = NewButton(rt, "GearPagePrev", "<", 0.2f, 0.118f, new Vector2(130f, 70f), Grey, out l);
            Wire(_gearPagePrev, () => ExpCommand(ExpansionCmd.GearPage, 0, -1));
            _gearPageNext = NewButton(rt, "GearPageNext", ">", 0.8f, 0.118f, new Vector2(130f, 70f), Grey, out l);
            Wire(_gearPageNext, () => ExpCommand(ExpansionCmd.GearPage, 0, 1));
            _gearPage = NewText(rt, "GearPage", "", 30f, SoftWhite, TextAlignmentOptions.Center);
            Anchor(_gearPage.rectTransform, 0.5f, 0.118f, new Vector2(500f, 60f));

            _gearHint = NewText(rt, "GearHint", "", 28f, ExpAmber, TextAlignmentOptions.Center);
            Anchor(_gearHint.rectTransform, 0.5f, 0.08f, new Vector2(1000f, 50f));
            _gearHint.enableAutoSizing = true;
            _gearHint.fontSizeMin = 20f;
            _gearHint.fontSizeMax = 28f;
            var back = NewButton(rt, "GearBack", "Back", 0.5f, 0.035f, new Vector2(400f, 90f), Grey, out l);
            Wire(back, () => ExpCommand(ExpansionCmd.GearBack, 0, 0));

            _gearPanel.SetActive(false);
        }

        /// <summary>Shows (or refreshes) the Armoury. The deployment screen is hidden while it is open.</summary>
        public void ShowExpansionArmoury(ExpansionGearView v)
        {
            BuildGearPanel();
            if (_gearPanel == null || v == null) return;
            HideCampPanel();
            if (_expPanel != null) _expPanel.SetActive(false);
            _gearPanel.SetActive(true);
            _gearPanel.transform.SetAsLastSibling();

            _gearMurray.text = v.murray ?? "";
            _gearHero.text = v.heroName;
            _gearHeroInfo.text = v.heroInfo;
            _gearMain.text = v.mainLabel;
            _gearOff.text = v.offLabel;
            _gearMainButton.image.color = v.selectedSlot == 0 ? ExpZoneOn : ExpSlotColour;
            _gearOffButton.image.color = v.selectedSlot == 1 ? ExpZoneOn : ExpSlotColour;
            _gearOff.color = v.offLocked ? Grey : Color.white;
            _gearMainClear.gameObject.SetActive(v.mainFilled);
            _gearOffClear.gameObject.SetActive(v.offFilled);

            _gearListTitle.text = v.listTitle ?? "";
            for (int i = 0; i < GearRows; i++)
            {
                bool on = v.items != null && i < v.items.Length;
                _gearRow[i].gameObject.SetActive(on);
                if (on) _gearRowLabel[i].text = v.items[i];
            }
            _gearPage.text = v.pageLabel ?? "";
            _gearPagePrev.gameObject.SetActive(v.canPrevPage);
            _gearPageNext.gameObject.SetActive(v.canNextPage);
            _gearHint.text = v.hint ?? "";
        }

        /// <summary>Closes the Armoury (called from HideExpansionPanels and when going back to the deployment screen).</summary>
        public void HideGearPanel()
        {
            if (_gearPanel != null) _gearPanel.SetActive(false);
        }
    }
}

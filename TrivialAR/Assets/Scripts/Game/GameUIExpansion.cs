// File: Assets/Scripts/Game/GameUIExpansion.cs
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game
{
    /// <summary>What a button of the Expansion Arena screens asks for (slot = 0..2 where it matters, value = -1/+1 or a zone).</summary>
    public enum ExpansionCmd { Hero, Class, Zone, Encounter, TestHeroes, Deploy, Back, Extract, Armoury, GearHero, GearSlot, GearPick, GearUnequip, GearPage, GearBack, Promote, PromotePick, PromoteYes, PromoteNo, PromoteBack, CampDeploy, CampArmoury, CampPromote, CampBack, CampLearnBlueprints }

    /// <summary>One slot of the deployment screen, as the GameController describes it.</summary>
    public sealed class ExpansionSlotView
    {
        public bool empty;
        public string name = "";
        public string info = "";
        public string className = "";
        public int zone;
    }

    /// <summary>
    /// The Expansion Arena screens, built in code on the 1080 x 1920 canvas the first time they are needed (older GameUI prefabs get them
    /// too): the hub button, the deployment screen (three slots: hero, class, zone; the battle type; Deploy / Back; the test heroes switch
    /// in development builds) and the battle readout with the Extract button.
    /// </summary>
    public sealed partial class GameUI
    {
        public event Action ExpansionClicked;
        public event Action<ExpansionCmd, int, int> ExpansionCommand;

        static readonly Color ExpPanelColour = new Color(0.03f, 0.04f, 0.07f, 0.88f);
        static readonly Color ExpSlotColour = new Color(0.12f, 0.14f, 0.20f, 1f);
        static readonly Color ExpPurple = new Color(0.36f, 0.20f, 0.52f, 1f);
        static readonly Color ExpAmber = new Color(1f, 0.72f, 0.30f, 1f);
        static readonly Color ExpZoneOn = new Color(0.78f, 0.58f, 0.18f, 1f);

        Button _expHubButton;
        TMP_Text _expHubLabel;
        GameObject _expPanel;
        TMP_Text _expEncounter, _expEncounterInfo, _expHint, _expTestLabel;
        Button _expTestButton, _expDeployButton;
        readonly TMP_Text[] _expName = new TMP_Text[3];
        readonly TMP_Text[] _expInfo = new TMP_Text[3];
        readonly TMP_Text[] _expClass = new TMP_Text[3];
        readonly Button[,] _expZone = new Button[3, 3];
        readonly GameObject[] _expControls = new GameObject[3];
        GameObject _expHud;
        TMP_Text _expHudText;
        Button _expExtract;

        /// <summary>The hub's Expansion Arena button. visible false hides it (release builds until it is switched on).</summary>
        public void SetExpansionButton(bool visible, string label)
        {
            if (_expHubButton == null)
            {
                if (_hubPanel == null) return;
                _expHubButton = NewButton(_hubPanel.transform, "ExpansionButton", "Expansion Arena", 0.5f, 0.065f, new Vector2(760f, 100f), ExpPurple, out _expHubLabel);
                _expHubLabel.fontSize = 40f;
                Wire(_expHubButton, () => Raise(ExpansionClicked));
            }
            _expHubButton.gameObject.SetActive(visible);
            if (_expHubLabel != null) _expHubLabel.text = label;
        }

        void ExpCommand(ExpansionCmd c, int slot, int value)
        {
            Raise(() => { if (ExpansionCommand != null) ExpansionCommand(c, slot, value); });
        }

        void BuildExpansionPanel()
        {
            if (_expPanel != null || _safe == null) return;
            _expPanel = NewPanel("ExpansionPanel", ExpPanelColour, true);
            var rt = _expPanel.transform;
            TMP_Text l;

            var title = NewText(rt, "ExpTitle", "Expansion Arena", 72f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            Anchor(title.rectTransform, 0.5f, 0.945f, new Vector2(1000f, 100f));
            var sub = NewText(rt, "ExpSub", "Deploy your company: anyone, any class, anywhere.", 34f, SoftWhite, TextAlignmentOptions.Center);
            Anchor(sub.rectTransform, 0.5f, 0.905f, new Vector2(1000f, 60f));

            // battle type
            var encPrev = NewButton(rt, "ExpEncPrev", "<", 0.12f, 0.855f, new Vector2(130f, 100f), Grey, out l);
            Wire(encPrev, () => ExpCommand(ExpansionCmd.Encounter, 0, -1));
            var encNext = NewButton(rt, "ExpEncNext", ">", 0.88f, 0.855f, new Vector2(130f, 100f), Grey, out l);
            Wire(encNext, () => ExpCommand(ExpansionCmd.Encounter, 0, 1));
            _expEncounter = NewText(rt, "ExpEncounter", "", 46f, ExpAmber, TextAlignmentOptions.Center, FontStyles.Bold);
            Anchor(_expEncounter.rectTransform, 0.5f, 0.855f, new Vector2(700f, 90f));
            _expEncounterInfo = NewText(rt, "ExpEncounterInfo", "", 30f, SoftWhite, TextAlignmentOptions.Center);
            Anchor(_expEncounterInfo.rectTransform, 0.5f, 0.815f, new Vector2(1000f, 60f));

            // three slots
            float[] ys = { 0.68f, 0.505f, 0.33f };
            for (int i = 0; i < 3; i++) BuildExpansionSlot(rt, i, ys[i]);

            // test heroes switch (development only), hint, Deploy and Back
            // Camp1: Armoury and Promote moved to the camp screen
            _expTestButton = NewButton(rt, "ExpTestButton", "Test heroes: off", 0.5f, 0.205f, new Vector2(620f, 90f), Grey, out _expTestLabel);
            _expTestLabel.fontSize = 36f;
            Wire(_expTestButton, () => ExpCommand(ExpansionCmd.TestHeroes, 0, 0));
            _expHint = NewText(rt, "ExpHint", "", 30f, ExpAmber, TextAlignmentOptions.Center);
            Anchor(_expHint.rectTransform, 0.5f, 0.157f, new Vector2(1000f, 76f));
            _expHint.enableAutoSizing = true;   // Roster1: longer hints (empty company) shrink to fit
            _expHint.fontSizeMin = 22f;
            _expHint.fontSizeMax = 30f;

            var back = NewButton(rt, "ExpBack", "Back", 0.2f, 0.085f, new Vector2(300f, 130f), Grey, out l);
            Wire(back, () => ExpCommand(ExpansionCmd.Back, 0, 0));
            _expDeployButton = NewButton(rt, "ExpDeploy", "Deploy", 0.66f, 0.085f, new Vector2(560f, 130f), Green, out l);
            Wire(_expDeployButton, () => ExpCommand(ExpansionCmd.Deploy, 0, 0));

            _expPanel.SetActive(false);
        }

        void BuildExpansionSlot(Transform parent, int i, float y)
        {
            TMP_Text l;
            var card = NewImage(parent, "ExpSlot" + i, ExpSlotColour, false);
            Anchor(card.rectTransform, 0.5f, y, new Vector2(1000f, 300f));
            var ct = card.transform;

            var prev = NewButton(ct, "HeroPrev", "<", 0.07f, 0.74f, new Vector2(110f, 110f), Grey, out l);
            Wire(prev, () => ExpCommand(ExpansionCmd.Hero, i, -1));
            var next = NewButton(ct, "HeroNext", ">", 0.93f, 0.74f, new Vector2(110f, 110f), Grey, out l);
            Wire(next, () => ExpCommand(ExpansionCmd.Hero, i, 1));
            _expName[i] = NewText(ct, "Name", "", 44f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            Anchor(_expName[i].rectTransform, 0.5f, 0.80f, new Vector2(720f, 70f));
            _expInfo[i] = NewText(ct, "Info", "", 28f, SoftWhite, TextAlignmentOptions.Center);
            Anchor(_expInfo[i].rectTransform, 0.5f, 0.555f, new Vector2(760f, 80f));   // two lines: who, then the Armoury gear
            _expInfo[i].enableAutoSizing = true;
            _expInfo[i].fontSizeMin = 20f;
            _expInfo[i].fontSizeMax = 28f;

            // class and zone controls (hidden for an empty slot)
            var controls = NewRect("Controls", ct);
            Stretch(controls);
            _expControls[i] = controls.gameObject;
            var cPrev = NewButton(controls, "ClassPrev", "<", 0.07f, 0.25f, new Vector2(100f, 100f), Grey, out l);
            Wire(cPrev, () => ExpCommand(ExpansionCmd.Class, i, -1));
            var cNext = NewButton(controls, "ClassNext", ">", 0.41f, 0.25f, new Vector2(100f, 100f), Grey, out l);
            Wire(cNext, () => ExpCommand(ExpansionCmd.Class, i, 1));
            _expClass[i] = NewText(controls, "Class", "", 38f, ExpAmber, TextAlignmentOptions.Center, FontStyles.Bold);
            Anchor(_expClass[i].rectTransform, 0.24f, 0.25f, new Vector2(240f, 80f));

            string[] zones = { "Close", "Mid", "Far" };
            float[] xs = { 0.60f, 0.765f, 0.93f };
            for (int z = 0; z < 3; z++)
            {
                int zone = z;
                var b = NewButton(controls, "Zone" + z, zones[z], xs[z], 0.25f, new Vector2(150f, 100f), Grey, out l);
                l.fontSize = 36f;
                Wire(b, () => ExpCommand(ExpansionCmd.Zone, i, zone));
                _expZone[i, z] = b;
            }
        }

        /// <summary>Shows (or refreshes) the deployment screen.</summary>
        public void ShowExpansionDeploy(string encounter, string encounterInfo, ExpansionSlotView[] slots, bool testAvailable, bool testOn, string hint, bool canDeploy)
        {
            BuildExpansionPanel();
            if (_expPanel == null) return;
            HideCampPanel();
            _expPanel.SetActive(true);
            _expPanel.transform.SetAsLastSibling();

            _expEncounter.text = encounter;
            _expEncounterInfo.text = encounterInfo;
            for (int i = 0; i < 3; i++)
            {
                var v = slots != null && i < slots.Length ? slots[i] : null;
                bool empty = v == null || v.empty;
                _expName[i].text = empty ? "Empty" : v.name;
                _expName[i].color = empty ? Grey : Color.white;
                _expInfo[i].text = empty ? "Use < and > to choose a hero" : v.info;
                _expControls[i].SetActive(!empty);
                if (empty) continue;
                _expClass[i].text = v.className;
                for (int z = 0; z < 3; z++) _expZone[i, z].image.color = z == v.zone ? ExpZoneOn : Grey;
            }
            _expTestButton.gameObject.SetActive(testAvailable);
            _expTestLabel.text = testOn ? "Test heroes: ON" : "Test heroes: off";
            _expTestButton.image.color = testOn ? ExpZoneOn : Grey;
            _expHint.text = hint ?? "";
            _expDeployButton.image.color = canDeploy ? Green : Grey;
        }

        /// <summary>The battle readout (top of the bottom strip) and the Extract button (Endless battles only).</summary>
        public void ShowExpansionHud(bool on, bool extract)
        {
            if (on && _expHud == null && _safe != null)
            {
                var strip = NewImage(_safe, "ExpansionHud", Strip, false);
                Anchor(strip.rectTransform, 0.5f, 0.165f, new Vector2(900f, 150f));   // three lines: wave, enemies left, countdown
                _expHud = strip.gameObject;
                _expHudText = NewText(strip.transform, "Text", "", 34f, SoftWhite, TextAlignmentOptions.Center, FontStyles.Bold);
                Stretch(_expHudText.rectTransform);
                TMP_Text l;
                _expExtract = NewButton(_safe, "ExpansionExtract", "Extract", 0.5f, 0.07f, new Vector2(520f, 120f), ExpPurple, out l);
                Wire(_expExtract, () => ExpCommand(ExpansionCmd.Extract, 0, 0));
            }
            if (_expHud != null) { _expHud.SetActive(on); if (on) _expHud.transform.SetAsLastSibling(); }
            if (_expExtract != null) { _expExtract.gameObject.SetActive(on && extract); if (on && extract) _expExtract.transform.SetAsLastSibling(); }
        }

        public void SetExpansionHudText(string text)
        {
            if (_expHudText != null) _expHudText.text = text;
        }

        /// <summary>Called from HideAll: the deployment screen and the battle readout go with every other screen.</summary>
        void HideExpansionPanels()
        {
            if (_expPanel != null) _expPanel.SetActive(false);
            if (_expHud != null) _expHud.SetActive(false);
            if (_expExtract != null) _expExtract.gameObject.SetActive(false);
            HideGearPanel();
            HidePromotePanel();
            HideCampPanel();
        }
    }
}

// File: Assets/Scripts/Game/GameUICamp.cs
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game
{
    /// <summary>
    /// Camp1: the Expansion camp's buttons over the camp stage (the company idling on the table). The middle of the screen stays clear so the
    /// table can be seen: a title strip at the top, Deploy and the other buttons at the bottom. Built in code on the 1080 x 1920 canvas. Part
    /// of GameUI.
    /// </summary>
    public sealed partial class GameUI
    {
        GameObject _campPanel;
        TMP_Text _campCompany, _campMurray;
        Button _campDeploy;
        GameObject _campDevBlueprints;   // Misc3: dev builds only

        void BuildCampPanel()
        {
            if (_campPanel != null || _safe == null) return;
            _campPanel = NewPanel("ExpansionCampPanel", new Color(0f, 0f, 0f, 0f), false);   // see-through: the table shows
            var rt = _campPanel.transform;
            TMP_Text l;

            var top = NewImage(rt, "CampTop", Strip, false);
            Anchor(top.rectTransform, 0.5f, 0.915f, new Vector2(1040f, 250f));
            var title = NewText(top.transform, "CampTitle", "Expansion Camp", 60f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            Anchor(title.rectTransform, 0.5f, 0.8f, new Vector2(1000f, 80f));
            _campCompany = NewText(top.transform, "CampCompany", "", 34f, SoftWhite, TextAlignmentOptions.Center);
            Anchor(_campCompany.rectTransform, 0.5f, 0.52f, new Vector2(1000f, 50f));
            _campMurray = NewText(top.transform, "CampMurray", "", 28f, ExpAmber, TextAlignmentOptions.Center, FontStyles.Italic);
            Anchor(_campMurray.rectTransform, 0.5f, 0.2f, new Vector2(1000f, 80f));
            _campMurray.enableAutoSizing = true;
            _campMurray.fontSizeMin = 20f;
            _campMurray.fontSizeMax = 28f;

            _campDeploy = NewButton(rt, "CampDeploy", "Deploy", 0.5f, 0.175f, new Vector2(620f, 130f), Green, out l);
            Wire(_campDeploy, () => ExpCommand(ExpansionCmd.CampDeploy, 0, 0));
            var armoury = NewButton(rt, "CampArmoury", "Armoury", 0.19f, 0.07f, new Vector2(310f, 110f), ExpPurple, out l);
            l.fontSize = 38f;
            Wire(armoury, () => ExpCommand(ExpansionCmd.CampArmoury, 0, 0));
            var promote = NewButton(rt, "CampPromote", "Promote", 0.5f, 0.07f, new Vector2(310f, 110f), ExpPurple, out l);
            l.fontSize = 38f;
            Wire(promote, () => ExpCommand(ExpansionCmd.CampPromote, 0, 0));
            var back = NewButton(rt, "CampBack", "Back", 0.81f, 0.07f, new Vector2(310f, 110f), Grey, out l);
            l.fontSize = 38f;
            Wire(back, () => ExpCommand(ExpansionCmd.CampBack, 0, 0));
            // Misc3: a testing button, only where ExpansionSettings.DevToolsAvailable (never in a release build)
            var dev = NewButton(rt, "CampDevBlueprints", "Dev: learn all blueprints", 0.5f, 0.255f, new Vector2(520f, 72f), Grey, out l);
            l.fontSize = 28f;
            Wire(dev, () => ExpCommand(ExpansionCmd.CampLearnBlueprints, 0, 0));
            _campDevBlueprints = dev.gameObject;
            _campPanel.SetActive(false);
        }

        /// <summary>Shows (or refreshes) the camp buttons. Every other Expansion screen is hidden.</summary>
        public void ShowExpansionCamp(string company, string murray, bool canDeploy, bool devTools = false)
        {
            BuildCampPanel();
            if (_campPanel == null) return;
            if (_expPanel != null) _expPanel.SetActive(false);
            HideGearPanel();
            HidePromotePanel();
            _campPanel.SetActive(true);
            _campPanel.transform.SetAsLastSibling();
            _campCompany.text = company ?? "";
            _campMurray.text = murray ?? "";
            _campDeploy.image.color = canDeploy ? Green : Grey;
            if (_campDevBlueprints != null) _campDevBlueprints.SetActive(devTools);
        }

        /// <summary>Hides the camp buttons (another Expansion screen opens, or from HideExpansionPanels).</summary>
        public void HideCampPanel()
        {
            if (_campPanel != null) _campPanel.SetActive(false);
        }
    }
}

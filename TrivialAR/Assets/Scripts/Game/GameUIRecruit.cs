using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game
{
    /// <summary>
    /// The "Recruit more" button on the hub, under the hero: it opens the fighter selection screen to add one more hero to the roster
    /// (the active hero stays). While recruiting, the selection screen's Roster button reads "Back" (GameUIRosterToggle.cs).
    /// Built in code under the hub panel the first time it is needed, so older GameUI prefabs get it too.
    /// </summary>
    public sealed partial class GameUI
    {
        /// <summary>The Recruit more button on the hub was pressed.</summary>
        public event Action RecruitClicked;

        Button _recruitButton;
        TMP_Text _recruitLabel;
        bool _recruitMode;             // the selection screen was opened from the hub to recruit

        /// <summary>Label and look of the hub's Recruit button. usable false: greyed, but still tappable so the game can say why.</summary>
        public void SetRecruitButton(string label, bool usable)
        {
            if (_recruitButton == null)
            {
                if (_hubPanel == null) return;
                var found = _hubPanel.transform.Find("RecruitButton");
                if (found != null)
                {
                    _recruitButton = found.GetComponent<Button>();
                    if (_recruitButton != null) _recruitLabel = _recruitButton.GetComponentInChildren<TMP_Text>(true);
                }
                if (_recruitButton == null)
                {
                    // the Duel / Group buttons that used to sit here are switched off by AddScheduleUi
                    _recruitButton = NewButton(_hubPanel.transform, "RecruitButton", "Recruit more", 0.5f, 0.145f, new Vector2(760f, 110f), Blue, out _recruitLabel);
                    _recruitLabel.fontSize = 42f;
                }
                Wire(_recruitButton, () => Raise(RecruitClicked));
            }
            if (_recruitLabel != null) _recruitLabel.text = label;
            _recruitButton.image.color = usable ? Blue : Grey;
        }

        /// <summary>On: the selection screen adds a hero to the roster (heading, hint and a Back button). Off: the normal selection.</summary>
        public void SetRecruitMode(bool on)
        {
            _recruitMode = on;
            RefreshRosterToggle();
        }
    }
}

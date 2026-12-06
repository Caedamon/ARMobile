using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game
{
    /// <summary>
    /// The Roster button at the bottom of the fighter selection screen: it swaps the circle between the new recruits and the waiting
    /// heroes of your roster, and then reads "Pick new hero" to swap back. Hidden while a fighter's card is open (Back sits there).
    /// Built in code under the roster panel the first time it is needed, so older GameUI prefabs get it too.
    /// </summary>
    public sealed partial class GameUI
    {
        /// <summary>The Roster / Pick new hero button was pressed.</summary>
        public event Action RosterToggleClicked;

        static readonly Color RosterOnColour = new Color(0.45f, 0.30f, 0.12f, 1f);

        Button _rosterToggleButton;
        TMP_Text _rosterToggleLabel;
        bool _rosterToggleShowing;     // the roster heroes are in the circle
        int _rosterToggleHeroes;       // waiting heroes in the roster
        bool _rosterToggleHidden;      // a card is open

        /// <summary>showingRoster: the roster heroes stand in the circle. heroes: how many are waiting.</summary>
        public void SetRosterToggle(bool showingRoster, int heroes)
        {
            _rosterToggleShowing = showingRoster;
            _rosterToggleHeroes = heroes;
            RefreshRosterToggle();
        }

        /// <summary>The label of the Pick button under the card ("Pick this fighter" / "Make active").</summary>
        public void SetPickLabel(string text)
        {
            if (_pickButton == null) return;
            var label = _pickButton.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = text;
        }

        void SetRosterToggleHidden(bool hidden)
        {
            _rosterToggleHidden = hidden;
            RefreshRosterToggle();
        }

        void RefreshRosterToggle()
        {
            if (_rosterToggleButton == null)
            {
                if (_rosterPanel == null) return;
                _rosterToggleButton = NewButton(_rosterPanel.transform, "RosterToggleButton", "Roster", 0.5f, 0.075f, new Vector2(760f, 110f), Blue, out _rosterToggleLabel);
                Wire(_rosterToggleButton, () => Raise(RosterToggleClicked));
            }

            _rosterToggleButton.gameObject.SetActive(!_rosterToggleHidden);
            if (_recruitMode)
            {
                // recruiting from the hub (GameUIRecruit.cs): the button takes you back to the hub instead
                _rosterToggleButton.interactable = true;
                _rosterToggleButton.image.color = Grey;
                _rosterToggleLabel.text = "Back";
            }
            else
            {
                _rosterToggleButton.interactable = _rosterToggleShowing || _rosterToggleHeroes > 0;
                _rosterToggleButton.image.color = _rosterToggleShowing ? RosterOnColour : (_rosterToggleHeroes > 0 ? Blue : Grey);
                _rosterToggleLabel.text = _rosterToggleShowing ? "Pick new hero"
                                        : (_rosterToggleHeroes > 0 ? "Roster  (" + _rosterToggleHeroes + ")" : "Roster  (empty)");
            }

            // the screen's own heading follows the circle
            if (_rosterPanel != null)
            {
                var header = _rosterPanel.transform.Find("Header");
                var htext = header != null ? header.GetComponent<TMP_Text>() : null;
                if (htext != null) htext.text = _recruitMode ? "Recruit a hero" : (_rosterToggleShowing ? "Your roster" : "Choose your fighter");
                var hint = _rosterPanel.transform.Find("Hint");
                var hinttext = hint != null ? hint.GetComponent<TMP_Text>() : null;
                if (hinttext != null) hinttext.text = _recruitMode ? "Tap one to inspect them. Your hero keeps the field"
                                                   : (_rosterToggleShowing ? "Tap a hero to inspect them" : "Tap a fighter to inspect them");
            }
        }
    }
}

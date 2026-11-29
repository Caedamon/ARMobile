// File: Assets/Scripts/Game/GameUIEndMatch.cs
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game
{
    /// <summary>
    /// The "End match" button at the bottom of the screen: shown while a fight goes on after the hero has fallen
    /// (Last Hero Standing), so you can keep watching or skip to the result. Built in code the first time it is needed.
    /// </summary>
    public sealed partial class GameUI
    {
        /// <summary>The "End match" button was pressed.</summary>
        public event Action EndMatchClicked;

        Button _endMatchButton;

        public void ShowEndMatch(bool on)
        {
            if (on && _endMatchButton == null && _safe != null)
            {
                TMP_Text label;
                _endMatchButton = NewButton(_safe, "EndMatchButton", "End match", 0.5f, 0.07f, new Vector2(520f, 120f), new Color(0.62f, 0.20f, 0.20f, 1f), out label);
                Wire(_endMatchButton, () => Raise(EndMatchClicked));
            }
            if (_endMatchButton == null) return;
            _endMatchButton.gameObject.SetActive(on);
            if (on) _endMatchButton.transform.SetAsLastSibling();
        }
    }
}

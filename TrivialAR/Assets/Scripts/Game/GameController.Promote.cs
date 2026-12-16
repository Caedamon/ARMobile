// File: Assets/Scripts/Game/GameController.Promote.cs
using System.Collections.Generic;
using Fighters;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Roster1 (Carl): a hero who meets the Expansion entry requirement can be PROMOTED, one way, out of the arena roster (active hero and
    /// waiting heroes) into the Expansion company (SaveData.expansionRoster). From then on they fight only in the Expansion Arena and never
    /// appear on a Standard screen. No grave, no death record: they simply change company. Opened from the deployment screen.
    /// </summary>
    public sealed partial class GameController
    {
        int _promSelected = -1;
        bool _promConfirming;
        readonly List<FighterData> _promHeroes = new List<FighterData>();

        void OnPromoteCommand(ExpansionCmd cmd, int slot, int value)
        {
            switch (cmd)
            {
                case ExpansionCmd.Promote:
                    if (_expTestMode) return;
                    _promSelected = -1;
                    _promConfirming = false;
                    break;
                case ExpansionCmd.PromoteBack:
                    _promConfirming = false;
                    _ui.HidePromotePanel();
                    FillSlotsFromRoster();      // the company may have changed
                    EnterExpansionCamp();       // Camp1: back to the camp, rebuilt (new arrivals take a spot)
                    return;
                case ExpansionCmd.PromotePick:
                    _promSelected = value;
                    _promConfirming = value >= 0 && value < _promHeroes.Count && ExpHeroReady(_promHeroes[value]) && !PromoteCompanyFull();
                    break;
                case ExpansionCmd.PromoteNo:
                    _promConfirming = false;
                    _promSelected = -1;
                    break;
                case ExpansionCmd.PromoteYes:
                    if (_promConfirming && _promSelected >= 0 && _promSelected < _promHeroes.Count)
                    {
                        var hero = _promHeroes[_promSelected];
                        _promConfirming = false;
                        _promSelected = -1;
                        if (!PromoteHero(hero)) return;      // the arena roster is empty now: off to the fighter selection
                    }
                    break;
            }
            ShowPromote();
        }

        bool PromoteCompanyFull()
        {
            return ExpRosterHeroes().Count >= Mathf.Max(1, ExpSettings.expansionRosterMax);
        }

        void ShowPromote()
        {
            var s = ExpSettings;
            _promHeroes.Clear();
            _promHeroes.AddRange(ExpArenaRoster());

            var v = new ExpansionPromoteView();
            var rows = new List<string>();
            var ready = new List<bool>();
            for (int i = 0; i < _promHeroes.Count && i < GameUI.PromoteRows; i++)
            {
                var h = _promHeroes[i];
                var arch = catalog != null ? catalog.ArchetypeOf(h.modelId) : null;
                string why;
                bool ok = s.IsEligible(h, arch, out why);
                rows.Add("<b>" + h.displayName + "</b>" + (h == FighterSession.PlayerFighter ? "  (active)" : "") +
                         "\nLevel " + h.level + "  " + FighterTiers.Label(h.tier) + " " + (arch != null ? arch.displayName : h.modelId) +
                         "\n" + (ok ? "Ready for the Expansion" : "Not ready: " + why));
                ready.Add(ok);
            }
            v.rows = rows.ToArray();
            v.ready = ready.ToArray();
            v.selected = _promSelected;
            int max = Mathf.Max(1, s.expansionRosterMax);
            v.company = "Expansion company: " + ExpRosterHeroes().Count + " / " + max;
            v.murray = "\"Promotion is permanent. I find that is what makes it worth anything.\"";

            if (PromoteCompanyFull()) v.hint = "Your Expansion company is full (" + max + " heroes).";
            else if (_promHeroes.Count == 0) v.hint = "Your arena roster is empty.";
            else if (_promSelected >= 0 && !_promConfirming) v.hint = "Only a hero who is ready can be promoted.";
            else if (!_promConfirming) v.hint = "Tap a ready hero to promote them.";

            if (_promConfirming && _promSelected >= 0 && _promSelected < _promHeroes.Count)
            {
                var h = _promHeroes[_promSelected];
                v.confirming = true;
                v.question = "Promote " + h.displayName + " to the Expansion company?\nThey leave your arena roster for good." +
                             (h == FighterSession.PlayerFighter ? " Another hero takes the field." : "") +
                             "\n<i>" + MerchantDialogue.Current.merchantName + ": \"They will not be coming back to the pits, you understand.\"</i>";
            }
            _ui.ShowExpansionPromote(v);
        }

        /// <summary>
        /// Moves one arena-roster hero into the Expansion company and saves. The active hero: the first waiting hero takes over and the fight
        /// schedule starts again (as when the active hero changes after a death); with nobody left, the fighter selection (no tombstone).
        /// Returns false when it went to the fighter selection.
        /// </summary>
        bool PromoteHero(FighterData hero)
        {
            if (_save == null || hero == null || !ExpHeroReady(hero) || PromoteCompanyFull()) return true;
            if (_save.reserve == null) _save.reserve = new List<FighterData>();
            if (_save.expansionRoster == null) _save.expansionRoster = new List<FighterData>();

            bool wasActive = hero == FighterSession.PlayerFighter || hero == _save.fighter;
            if (!wasActive) RemoveFromReserve(hero);
            _save.expansionRoster.Add(hero);

            if (wasActive)
            {
                FighterData next = null;
                foreach (var w in _save.reserve) if (w != null) { next = w; break; }
                _save.run = new RunState();      // the schedule ends with the active hero, as after a death
                if (next != null)
                {
                    _save.reserve.Remove(next);
                    FighterSession.PlayerFighter = next;
                    _save.hasFighter = true;
                    _save.fighter = next;
                    CodexRecruitHero();
                }
                else
                {
                    FighterSession.PlayerFighter = null;
                    _save.hasFighter = false;
                    _save.fighter = new FighterData();
                }
            }
            SaveSystem.Save(_save);
            Debug.Log("[Expansion] Promoted " + hero.displayName + " to the Expansion company (" + _save.expansionRoster.Count + " heroes)." +
                      (wasActive ? (FighterSession.PlayerFighter != null ? " " + FighterSession.PlayerFighter.displayName + " takes the field." : " The arena roster is empty.") : ""));

            if (FighterSession.PlayerFighter == null)
            {
                // nobody left in the arena: choose a new fighter (as after a death, but with no tombstone)
                _ui.HideAll();
                EnterRoster();
                if (_shopUi != null)
                    _shopUi.Toast(MerchantDialogue.Current.merchantName + ": " + hero.displayName + " has gone on to greater things. The pits, however, still want feeding.", new Color(0.78f, 0.62f, 1f, 1f), 5f);
                return false;
            }
            if (_shopUi != null)
                _shopUi.Toast(hero.displayName + " joins the Expansion company." + (wasActive ? " " + FighterSession.PlayerFighter.displayName + " takes the field." : ""), new Color(0.78f, 0.62f, 1f, 1f), 4f);
            return true;
        }
    }
}

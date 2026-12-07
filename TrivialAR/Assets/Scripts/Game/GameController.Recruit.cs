using System.Collections.Generic;
using Economy;
using Fighters;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// "Recruit more" on the hub: the fighter selection screen opens with three new recruits; the one you pick joins the roster as a
    /// waiting hero (make them active from the Roster page of the Book), and the active hero stays where they are. Back returns to the hub.
    /// The price depends on how many living heroes you already have (recruitCost); the roster holds at most SaveData.RosterMax.
    /// </summary>
    public sealed partial class GameController
    {
        [Header("Recruiting")]
        [Tooltip("Gold for one more hero, by the number of living heroes you already have: entry 0 when you have 1, entry 1 when you have 2, and so on (the last entry is used beyond that). 0 = free. The roster holds at most SaveData.RosterMax heroes.")]
        [SerializeField] int[] recruitCost = { 0, 500, 1500 };

        bool _recruiting;   // the selection screen was opened from the hub to add a hero to the roster

        static readonly Color RecruitGoldColour = new Color(1f, 0.82f, 0.25f, 1f);

        int RecruitCost()
        {
            if (recruitCost == null || recruitCost.Length == 0) return 0;
            int i = Mathf.Clamp(RosterCount() - 1, 0, recruitCost.Length - 1);
            return Mathf.Max(0, recruitCost[i]);
        }

        static string RecruitCostText(int cost) { return cost <= 0 ? "free" : cost.ToString("N0") + " Gold"; }

        string RecruitPickLabel() { return "Recruit  (" + RecruitCostText(RecruitCost()) + ")"; }

        // Called from ShowHubUi: the label follows the roster size and the price.
        void RefreshRecruitButton()
        {
            if (_ui == null) return;
            bool full = RosterCount() >= SaveData.RosterMax;
            int cost = RecruitCost();
            string label = full ? "Roster full  (" + SaveData.RosterMax + " heroes)" : "Recruit more  (" + RecruitCostText(cost) + ")";
            _ui.SetRecruitButton(label, !full && Wallet.CanAfford(cost));
        }

        void OnRecruitMore()
        {
            if (_state != GameState.Hub || _shopBusy || _ui.ModalOpen || FighterSession.PlayerFighter == null) return;
            if (RosterCount() >= SaveData.RosterMax)
            {
                if (_shopUi != null) _shopUi.Toast("Your roster is full (" + SaveData.RosterMax + " heroes). There is no room for another.", new Color(1f, 0.45f, 0.35f, 1f), 4f);
                return;
            }
            int cost = RecruitCost();
            if (!Wallet.CanAfford(cost))
            {
                if (_shopUi != null)
                    _shopUi.Toast(MerchantDialogue.Current.merchantName + ": Heroes, I regret to say, do not volunteer. " + cost.ToString("N0") +
                                  " Gold buys one's undying loyalty; you have " + Wallet.Gold.ToString("N0") + ".", RecruitGoldColour, 4.5f);
                return;
            }
            EnterRoster(true);
        }

        // The pick of the recruiting screen: pay, add to the roster as a waiting hero, back to the hub.
        void RecruitChosen(FighterData chosen)
        {
            if (chosen == null) return;
            if (RosterCount() >= SaveData.RosterMax) { CancelRecruit(); return; }
            int cost = RecruitCost();
            if (!Wallet.TrySpend(cost))
            {
                if (_shopUi != null) _shopUi.Toast("Not enough Gold: " + RecruitCostText(cost) + " needed.", new Color(1f, 0.45f, 0.35f, 1f));
                return;
            }

            if (_save == null) _save = new SaveData();
            if (_save.reserve == null) _save.reserve = new List<FighterData>();
            _save.reserve.Add(chosen);
            SaveSystem.Save(_save);
            Sounds.heroRecruit.Play();

            var lib = CodexLib;   // a recruited archetype is a discovered one
            if (lib != null && CodexRewards.Recruit(Codex, lib, chosen.modelId)) CodexStore.Save(Codex);

            if (debugLogs) Debug.Log("[Game] Recruited into the roster: " + chosen.Summary() + (cost > 0 ? "  (" + cost + " Gold)" : "  (free)"));
            _recruiting = false;
            _ui.SetRecruitMode(false);
            EnterHub();
            if (_shopUi != null)
                _shopUi.Toast(chosen.displayName + " joins your roster. Make them active from the Roster page of the Book.", RecruitGoldColour, 4.5f);
        }

        // Back on the recruiting screen: nothing is bought.
        void CancelRecruit()
        {
            _recruiting = false;
            ClearCandidateSelection();
            _ui.SetRecruitMode(false);
            EnterHub();
        }
    }
}

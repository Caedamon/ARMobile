// File: Assets/Scripts/Game/GameController.Shop.cs
using Economy;
using Fighters;
using UnityEngine;
using System.Collections.Generic;

namespace Game
{
    /// <summary>
    /// The shop's connection to the game loop (GameController is a partial class so this lives in its own file):
    ///  - the Shop button on the hub and the Resurrect button on the fighter selection screen (ShopUI shows them),
    ///  - the "prepare for battle" window between picking a fight and the fight (only when the player owns fight scrolls),
    ///  - using up the picked scrolls when the fight begins and taking their effects off when it ends,
    ///  - the Gold a fight pays, shown on the result screen.
    /// </summary>
    public sealed partial class GameController
    {
        [Header("Shop")]
        [Tooltip("ON: a New Game also empties the Gold and the scrolls (handy while testing). OFF: Gold and scrolls belong to the player and survive new games and dead heroes.")]
        [SerializeField] bool newGameResetsShop = false;

        ShopUI _shopUi;
        bool _shopBusy;                 // a shop window is open: the launcher is hidden and the normal screens are off
        string _goldLine;               // "+120 Gold" for the result screen of the fight that just ended
        FightMode _pendingMode;
        FightCard _pendingCard;
        GameState _pendingFrom;

        // ------------------------------------------------------------------ set up
        void ShopInit()
        {
            var go = new GameObject("ShopUI");
            go.transform.SetParent(transform, false);
            _shopUi = go.AddComponent<ShopUI>();
            _shopUi.ShopRequested += OnShopRequested;
            _shopUi.ShopClosed += OnShopClosed;
            _shopUi.PrepareConfirmed += OnPrepareConfirmed;
            _shopUi.PrepareCancelled += OnPrepareCancelled;
            _shopUi.ResurrectRequested += OnResurrectRequested;
            _shopUi.ResurrectChosen += OnResurrectChosen;
            _shopUi.ResurrectClosed += OnResurrectClosed;
        }

        void ShopShutdown()
        {
            ScrollEffects.EndEncounter();
            ScrollEffects.ClearArmed();
            if (_shopUi == null) return;
            _shopUi.ShopRequested -= OnShopRequested;
            _shopUi.ShopClosed -= OnShopClosed;
            _shopUi.PrepareConfirmed -= OnPrepareConfirmed;
            _shopUi.PrepareCancelled -= OnPrepareCancelled;
            _shopUi.ResurrectRequested -= OnResurrectRequested;
            _shopUi.ResurrectChosen -= OnResurrectChosen;
            _shopUi.ResurrectClosed -= OnResurrectClosed;
        }

        void ShopOnNewGame()
        {
            ScrollEffects.ClearArmed();
            if (newGameResetsShop) ShopState.ResetAll();
        }

        // Which launcher button to show: Shop on the hub, Resurrect on the selection screen.
        void LateUpdate()
        {
            if (_shopUi == null) return;
            var mode = ShopUI.LauncherMode.None;
            bool listed = false, usable = false;
            int scrolls = 0;
            if (!_shopBusy)
            {
                if (_state == GameState.Hub && !_ui.ModalOpen) mode = ShopUI.LauncherMode.Hub;
                else if (_state == GameState.Roster)
                {
                    mode = ShopUI.LauncherMode.Roster;
                    scrolls = Resurrection.ScrollsOwned;
                    listed = Resurrection.HasCandidates(_save);
                    usable = scrolls > 0;
                }
            }
            _shopUi.SetLauncher(mode, listed, usable, scrolls);
        }

        // ------------------------------------------------------------------ the shop (hub)
        void OnShopRequested()
        {
            if (_state != GameState.Hub || _shopBusy) return;
            _shopBusy = true;
            _ui.HideAll();
            _shopUi.OpenShop();
        }

        void OnShopClosed()
        {
            _shopBusy = false;
            if (_state == GameState.Hub) ShowHubUi(FighterSession.PlayerFighter);
        }

        // ------------------------------------------------------------------ before a fight
        // Every fight starts here. With fight scrolls in the bag the "prepare" window comes first; without any it goes straight to the fight.
        void BeginFight(FightMode mode, FightCard card = null)
        {
            if (_shopUi != null && !_shopBusy && Inventory.HasAny(ItemUse.BeforeEncounter))
            {
                _pendingMode = mode;
                _pendingCard = card;
                _pendingFrom = _state;
                _shopBusy = true;
                _ui.HideAll();
                _shopUi.ShowPrepare();
                return;
            }
            ScrollEffects.ClearArmed();
            EnterFight(mode, card);
        }

        void OnPrepareConfirmed()
        {
            _shopBusy = false;
            EnterFight(_pendingMode, _pendingCard);
        }

        void OnPrepareCancelled()
        {
            _shopBusy = false;
            ScrollEffects.ClearArmed();
            FighterSession.EnemyFighter = null;      // the opponent of a schedule card was set before the window opened
            if (_pendingFrom == GameState.Schedule) EnterSchedule();
            else ShowHubUi(FighterSession.PlayerFighter);
        }

        // The arena is up: the picked scrolls are used up and put on the hero.
        void ShopOnFightStart()
        {
            if (_shopUi == null || _arena == null || _arena.Player == null) { ScrollEffects.ClearArmed(); return; }
            var used = ScrollEffects.BeginEncounter(_arena.Player.gameObject);
            if (used.Count > 0)
                _shopUi.Toast("Scroll read:  " + string.Join(",  ", used.ToArray()), new Color(1f, 0.82f, 0.25f, 1f));
        }

        // ------------------------------------------------------------------ after a fight
        // Called first thing in EnterResult: the scroll effects come off and the fight pays Gold.
        void ShopOnFightEnd(FighterData hero, bool won, bool heroFell)
        {
            ScrollEffects.EndEncounter();
            _goldLine = null;
            int gold = GoldRewards.ForFight(_mode, hero, FightFoes(), won, heroFell);
            if (gold > 0)
            {
                Wallet.Add(gold, "fight");
                _goldLine = "+" + gold.ToString("N0") + " Gold";
            }
        }

        // Everybody the hero fought: the foes of a group card, or the one opponent.
        List<FighterData> FightFoes()
        {
            var list = new List<FighterData>();
            if (_card != null && _card.IsGroup && _card.foes != null && _card.foes.Count > 0) list.AddRange(_card.foes);
            else if (_card != null && _card.enemy != null && !_card.IsGroup) list.Add(_card.enemy);
            else if (_lastEnemy != null) list.Add(_lastEnemy);
            return list;
        }

        string GoldSuffix() { return string.IsNullOrEmpty(_goldLine) ? "" : "\n" + _goldLine; }

        // ------------------------------------------------------------------ Scroll of Resurrection (fighter selection screen)
        void OnResurrectRequested()
        {
            if (_state != GameState.Roster || _shopBusy || _shopUi == null) return;
            if (Resurrection.ScrollsOwned <= 0)
            {
                _shopUi.Toast("You need a Scroll of Resurrection. The shop is on the hub.", Color.white);
                return;
            }
            var graves = Resurrection.Candidates(_save);
            if (graves.Count == 0) { _shopUi.Toast("Nobody can be brought back.", Color.white); return; }

            ClearCandidateSelection();
            _shopBusy = true;
            _ui.HideAll();
            _shopUi.ShowResurrect(graves);
        }

        void OnResurrectClosed()
        {
            _shopBusy = false;
            if (_state == GameState.Roster) _ui.ShowRoster();
        }

        void OnResurrectChosen(FallenFighter grave)
        {
            _shopBusy = false;
            if (_state != GameState.Roster) return;

            var hero = Resurrection.Perform(_save, grave, catalog, _rng);
            if (hero == null)
            {
                _ui.ShowRoster();
                if (_shopUi != null) _shopUi.Toast("The scroll did not work.", new Color(1f, 0.45f, 0.35f, 1f));
                return;
            }

            FighterSession.PlayerFighter = hero;
            CodexRecruitHero();
            _save.hasFighter = true;
            _save.fighter = hero;
            _save.run = new RunState();
            SaveSystem.Save(_save);
            if (debugLogs) Debug.Log("[Game] Resurrected: " + hero.Summary());
            EnterHub();
        }
    }
}

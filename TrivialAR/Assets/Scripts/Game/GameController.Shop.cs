// File: Assets/Scripts/Game/GameController.Shop.cs
using AR;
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
    ///  - the Gold a fight pays, shown on the result screen,
    ///  - the two looks of the shop: the flat window or the AR stall (chosen in Settings, see ShopSettings).
    /// </summary>
    public sealed partial class GameController
    {
        [Header("Shop")]
        [Tooltip("ON: a New Game also empties the Gold and the scrolls (handy while testing). OFF: Gold and scrolls belong to the player and survive new games and dead heroes.")]
        [SerializeField] bool newGameResetsShop = false;

        [Header("AR Shop")]
        [Tooltip("The AR stall (made by Tools > Kaiju > Shop > Set Up AR Shop). Leave empty and the stall is built from simple boxes, so the AR shop works before any model is imported.")]
        [SerializeField] ArShopStage arShopPrefab;

        ShopUI _shopUi;
        ArShopSession _arSession;       // the AR shop visit that is going on, if any
        GameObject _shopHiddenStage;    // the hub stage, hidden while the AR shop stands next to it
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
            _shopUi.HeroChanged += OnShopHeroChanged;
        }

        void ShopShutdown()
        {
            ScrollEffects.EndEncounter();
            ScrollEffects.ClearArmed();
            if (_arSession != null) { _arSession.Abort(); _arSession = null; }
            if (_shopHiddenStage != null) { _shopHiddenStage.SetActive(true); _shopHiddenStage = null; }
            if (_shopUi == null) return;
            _shopUi.ShopRequested -= OnShopRequested;
            _shopUi.ShopClosed -= OnShopClosed;
            _shopUi.PrepareConfirmed -= OnPrepareConfirmed;
            _shopUi.PrepareCancelled -= OnPrepareCancelled;
            _shopUi.ResurrectRequested -= OnResurrectRequested;
            _shopUi.ResurrectChosen -= OnResurrectChosen;
            _shopUi.ResurrectClosed -= OnResurrectClosed;
            _shopUi.HeroChanged -= OnShopHeroChanged;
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
            _shopUi.SetSettingsOverlay(_ui != null && _ui.SettingsOpen);    // the "Shop: 2D menu / AR stall" picker lives on the Settings screen
        }

        // ------------------------------------------------------------------ the shop (hub)
        void OnShopRequested()
        {
            if (_state != GameState.Hub || _shopBusy) return;
            if (ShopSettings.IsAr)
            {
                if (TryOpenArShop()) return;
                // the stall could not be put on the table: the flat window is always there
                _shopUi.Toast("The AR shop is not ready. Opening the menu shop instead.", new Color(1f, 0.82f, 0.25f, 1f));
            }
            _shopBusy = true;
            _ui.HideAll();
            _shopUi.OpenShop();
        }

        void OnShopClosed()
        {
            _shopBusy = false;
            if (_state == GameState.Hub) ShowHubUi(FighterSession.PlayerFighter);
        }

        // A book was read in the shop (a stat or a talent point went up): the hero is saved at once. The hub screens refresh when the shop closes.
        void OnShopHeroChanged()
        {
            var hero = FighterSession.PlayerFighter;
            if (hero == null) return;
            if (_save == null) _save = new SaveData();
            _save.hasFighter = true;
            _save.fighter = hero;
            SaveSystem.Save(_save);
            if (debugLogs) Debug.Log("[Game] A book was read: " + hero.Summary());
        }

        // ------------------------------------------------------------------ the shop (hub), AR look
        // The stall stands on the table where the hub stage is; the hub stage is hidden while you shop (the same way the Book does it).
        bool TryOpenArShop()
        {
            if (_placer == null || !_placer.HasPlacement) return false;
            var cfg = ShopConfig.Current;
            _arSession = ArShopSession.Begin(transform, _shopUi, _placer, arShopPrefab, catalog, FindAnimationPack(), cfg.catalog);
            if (_arSession == null) return false;

            _arSession.Finished += OnArShopFinished;
            _shopBusy = true;
            _ui.HideAll();
            _shopHiddenStage = _placer.CurrentStage;
            if (_shopHiddenStage != null) _shopHiddenStage.SetActive(false);
            if (debugLogs) Debug.Log("[Game] AR shop opened (" + (arShopPrefab != null ? "prefab" : "built from boxes") + ").");
            return true;
        }

        void OnArShopFinished()
        {
            if (_arSession != null)
            {
                _arSession.Finished -= OnArShopFinished;
                Destroy(_arSession.gameObject);
                _arSession = null;
            }
            if (_shopHiddenStage != null) _shopHiddenStage.SetActive(true);
            _shopHiddenStage = null;
            _shopBusy = false;
            if (_state == GameState.Hub) ShowHubUi(FighterSession.PlayerFighter);
        }

        // The clips of the fighters (Cheer, Pickup ...) live on the arena's spawner; the shopkeeper borrows them.
        Combat.AnimationPack FindAnimationPack()
        {
            if (arenaPrefab == null) return null;
            var spawner = arenaPrefab.GetComponentInChildren<ArenaFighterSpawner>(true);
            return spawner != null ? spawner.animationPack : null;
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
            if (heroFell) MerchantTalk.NoteHeroLost();          // Murray's next greeting offers his condolences
            _goldLine = null;
            int gold = GoldRewards.ForFight(_mode, hero, FightFoes(), won, heroFell);
            if (gold > 0)
            {
                Wallet.Add(gold, "fight");
                _goldLine = "+" + gold.ToString("N0") + " Gold";
            }

            // drops: one roll of each per defeated opponent (a scroll or tome, a purse of Gold), only for a won fight
            if (won)
            {
                var loot = LootDrops.Roll(hero, FightFoes(), _rng);
                if (loot.lines.Count > 0) _goldLine = JoinLines(_goldLine, string.Join("\n", loot.lines));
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
            MerchantTalk.NoteHeroResurrected();
            EnterHub();
            if (_shopUi != null)
            {
                string line = MerchantTalk.Line(MerchantEvent.PlayerResurrectsHero);
                if (!string.IsNullOrEmpty(line)) _shopUi.Toast(MerchantDialogue.Current.merchantName + ": " + line, new Color(1f, 0.82f, 0.25f, 1f), 4.5f);
            }
        }
    }
}

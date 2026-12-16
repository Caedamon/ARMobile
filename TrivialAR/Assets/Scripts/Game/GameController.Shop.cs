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
            _shopUi.SettingsCloseRequested += OnShopSettingsClose;
            VaultInit();            // the Inventory button (GameController.Vault.cs)
            LegendsInit();          // the Hall of Legends button (GameController.Legends.cs)
        }

        void ShopShutdown()
        {
            ScrollEffects.EndEncounter();
            ScrollEffects.ClearArmed();
            if (_arSession != null) { _arSession.Abort(); _arSession = null; }
            VaultShutdown();
            LegendsShutdown();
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
            _shopUi.SettingsCloseRequested -= OnShopSettingsClose;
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
                    bool waiting = _save != null && _save.reserve != null && _save.reserve.Count > 0;   // inactive heroes of the roster can be made active from the Book
                    listed = !_recruiting && (Resurrection.HasCandidates(_save) || waiting);   // not while recruiting from the hub
                    usable = scrolls > 0 || waiting;
                }
            }
            _shopUi.SetLauncher(mode, listed, usable, scrolls);
            if (_ui != null) _ui.SettingsDrawnElsewhere = true;              // ShopUI draws the Settings window; the GameUI panel only keeps the screen modal
            _shopUi.SetSettingsOverlay(_ui != null && _ui.SettingsOpen);
        }

        // The X or Close of the Settings window.
        void OnShopSettingsClose()
        {
            if (_ui != null) _ui.CloseSettingsScreen();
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

        // A book was read or the hero ascended in the shop (stats, talent points or quality changed): the hero is saved at once. The hub screens refresh when the shop closes.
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
            _arSession = ArShopSession.Begin(transform, _shopUi, _placer, arShopPrefab, catalog, FindAnimationPack(), ShopStock.ForHero(FighterSession.PlayerFighter));   // the same list the 2D shop shows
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
                RewardGold(gold, false);                          // a card for the reward reveal (GameController.Rewards.cs); already paid above
            }

            // drops: one roll of each per defeated opponent (a scroll or tome, a purse of Gold), only for a won fight
            if (won)
            {
                var loot = LootDrops.Roll(hero, FightFoes(), _rng);
                if (loot.lines.Count > 0) _goldLine = JoinLines(_goldLine, string.Join("\n", loot.lines));
                RewardLoot(loot);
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

        // ------------------------------------------------------------------ Scroll of Resurrection and the roster
        // The Resurrect button of the fighter selection screen opens the Book on the Hall of the Fallen. Each memorial of a hero who is still dead has a
        // Resurrect button (any time the Book is open, also from the hub); the Roster page (first in that section) lists the living heroes:
        // one active, the others inactive, at most SaveData.RosterMax in all. "Make active" swaps one in for free.
        // Without a Book prefab the old 2D list is used.
        void OnResurrectRequested()
        {
            if (_state != GameState.Roster || _shopBusy || _shopUi == null) return;
            bool waiting = _save != null && _save.reserve != null && _save.reserve.Count > 0;
            if (!Resurrection.HasCandidates(_save) && !waiting) { _shopUi.Toast("Nobody can be brought back.", Color.white); return; }

            ClearCandidateSelection();
            if (bookStagePrefab != null)
            {
                _openOnGraveyard = true;
                PlaceBook(false, default(Vector2));
                if (_state == GameState.Book) return;
                _openOnGraveyard = false;
            }

            // no Book: the old window
            if (Resurrection.ScrollsOwned <= 0)
            {
                _shopUi.Toast("You need a Scroll of Resurrection. The shop is on the hub.", Color.white);
                return;
            }
            var graves = Resurrection.Candidates(_save);
            if (graves.Count == 0) { _shopUi.Toast("Nobody can be brought back.", Color.white); return; }
            _shopBusy = true;
            _ui.HideAll();
            _shopUi.ShowResurrect(graves);
        }

        void OnResurrectClosed()
        {
            _shopBusy = false;
            if (_state == GameState.Roster) _ui.ShowRoster();
        }

        // the old 2D window (no Book prefab)
        void OnResurrectChosen(FallenFighter grave)
        {
            _shopBusy = false;
            if (_state != GameState.Roster) return;
            DoResurrect(grave);
        }

        // ---- the Book: Resurrect on a memorial, Make active on the Roster page
        void ShopOnBookPlaced()
        {
            if (_book == null) return;
            _book.ResurrectPressed += OnBookResurrect;
            _book.ReservePressed += OnBookReserve;
            if (_save != null && _save.reserve == null) _save.reserve = new List<FighterData>();
            _book.SetFallenOptions(Resurrection.ScrollsOwned, BuildRosterModels());
        }

        // One Roster spread per living hero: the active one first, then the inactive ones in saved order.
        List<RosterHeroModel> BuildRosterModels()
        {
            var list = new List<RosterHeroModel>();
            var active = FighterSession.PlayerFighter;
            if (active != null) list.Add(BuildRosterModel(active, true, -1));
            if (_save != null && _save.reserve != null)
                for (int i = 0; i < _save.reserve.Count; i++)
                    if (_save.reserve[i] != null) list.Add(BuildRosterModel(_save.reserve[i], false, i));
            return list;
        }

        RosterHeroModel BuildRosterModel(FighterData h, bool active, int reserveIndex)
        {
            var m = new RosterHeroModel { hero = h, active = active, reserveIndex = reserveIndex };
            var arch = catalog != null ? catalog.ArchetypeOf(h.modelId) : null;
            m.classLine = (arch != null ? arch.displayName + "  -  " : "") + FighterTiers.Label(h.tier) + "  -  Level " + h.level;
            if (h.AscensionCount > 0) m.classLine += "  (born " + FighterTiers.Label(h.OriginalTier) + ")";   // ascended with Gems

            // the memorial of a hero who has died before (one per hero, see GraveLedger)
            if (_save != null && _save.fallen != null && !string.IsNullOrEmpty(h.id))
                foreach (var g in _save.fallen)
                    if (g != null && g.heroId == h.id) m.memorial = g;

            // title: the epithet on their memorial (frozen there), else the latest title they earned
            if (m.memorial != null) m.title = GraveText.Epithet(m.memorial);
            else if (h.titles != null && h.titles.Count > 0) m.title = DeathLegacy.TitleText(h.titles[h.titles.Count - 1]);

            var talents = TalentPageModel.Build(h, arch, 0);
            if (talents != null)
                foreach (var n in talents.nodes)
                    if (n.rank > 0) m.talents.Add(new RosterHeroModel.Talent { name = n.name, rank = n.rank });

            foreach (var key in ProgressionRules.ProfKeys)
            {
                int lv = ProgressionRules.ProfLevel(h, key);
                if (lv > m.bestStyleLevel) { m.bestStyleLevel = lv; m.bestStyle = ProgressionRules.StyleLabel(key); }
            }
            return m;
        }

        void ShopOnBookLeft()
        {
            if (_book == null) return;
            _book.ResurrectPressed -= OnBookResurrect;
            _book.ReservePressed -= OnBookReserve;
            _book.InputBlocked = false;
        }

        bool BookReady() { return _state == GameState.Book && _book != null && !_bookClosing && _book.IsOpen && _shopUi != null && _save != null; }

        int RosterCount()
        {
            int n = FighterSession.PlayerFighter != null ? 1 : 0;
            if (_save != null && _save.reserve != null) n += _save.reserve.Count;
            return n;
        }

        void OnBookResurrect(FallenFighter grave)
        {
            if (!BookReady() || grave == null || grave.resurrected) return;
            if (Resurrection.ScrollsOwned <= 0)
            {
                _shopUi.Toast(MerchantDialogue.Current.merchantName + ": The dead are not raised on goodwill. A Scroll of Resurrection, if you please; I keep a few at the shop.", new Color(1f, 0.82f, 0.25f, 1f), 4.5f);
                return;
            }
            bool toExpansion = GraveBelongsToExpansion(grave);   // Roster1: an Expansion hero comes back to the Expansion company
            if (toExpansion && ExpansionCompanyFull())
            {
                _shopUi.Toast("Your Expansion company is full (" + Fighters.ExpansionSettings.Current.expansionRosterMax + " heroes). There is no room for another.", new Color(1f, 0.45f, 0.35f, 1f), 4f);
                return;
            }
            if (!toExpansion && RosterCount() >= SaveData.RosterMax)
            {
                _shopUi.Toast("Your roster is full (" + SaveData.RosterMax + " heroes). There is no room for another.", new Color(1f, 0.45f, 0.35f, 1f), 4f);
                return;
            }
            var current = FighterSession.PlayerFighter;
            int scrolls = Resurrection.ScrollsOwned;
            if (toExpansion)
            {
                string qx = "Bring back " + grave.displayName + " (level " + grave.level + ")?\nOne Scroll of Resurrection is used up (you have " + scrolls + ")." +
                            "\n" + grave.displayName + " returns to your Expansion company.";
                ConfirmOverBook(qx, "Resurrect", () => CloseBookThen(() => DoResurrect(grave)));
                return;
            }
            string q = "Bring back " + grave.displayName + " (level " + grave.level + ")?\nOne Scroll of Resurrection is used up (you have " + scrolls + ")." +
                       (current != null ? "\n" + grave.displayName + " takes the field; " + current.displayName + " waits in your roster." : "");
            ConfirmOverBook(q, "Resurrect", () => CloseBookThen(() => DoResurrect(grave)));
        }

        void OnBookReserve(int index)
        {
            if (!BookReady() || _save.reserve == null || index < 0 || index >= _save.reserve.Count || _save.reserve[index] == null) return;
            var next = _save.reserve[index];
            var current = FighterSession.PlayerFighter;
            string q = "Make " + next.displayName + " (level " + next.level + ") your active hero?" +
                       (current != null ? "\n" + current.displayName + " waits in your roster." : "");
            ConfirmOverBook(q, "Make active", () => CloseBookThen(() => SwapIn(next)));
        }

        // A Yes / Cancel question over the Book; the Book ignores touches and its buttons are hidden while it is up.
        void ConfirmOverBook(string question, string yesLabel, System.Action yes)
        {
            _book.InputBlocked = true;
            _ui.HideAll();
            _shopUi.ConfirmOverBook(question, yesLabel, yes, () =>
            {
                if (_state != GameState.Book || _book == null) return;
                _book.InputBlocked = false;
                _ui.ShowBook(_book.PageLabel, _book.CanTurnBack, _book.CanTurnForward);
                RefreshBookUi();
            });
        }

        // Closes the Book, puts back what was there before it (hub or selection screen), then does the rest.
        void CloseBookThen(System.Action after)
        {
            if (_state != GameState.Book || _book == null) return;
            _bookClosing = true;
            _book.InputBlocked = false;
            _ui.SetBookControls("", false, false);
            _book.Close(() =>
            {
                if (_state != GameState.Book) return;
                var from = _bookFrom;
                LeaveBook();
                _bookFrom = GameState.Hub;
                _state = from;
                after();
            });
        }

        // Roster1: a hero whose latest death was in the Expansion Arena belongs to the Expansion company, and comes back there.
        static bool GraveBelongsToExpansion(FallenFighter grave)
        {
            if (grave == null) return false;
            var latest = grave.Latest;
            return latest != null ? latest.mode == FightMode.Expansion : grave.mode == FightMode.Expansion;
        }

        bool ExpansionCompanyFull()
        {
            int n = 0;
            if (_save != null && _save.expansionRoster != null) foreach (var x in _save.expansionRoster) if (x != null) n++;
            return n >= Mathf.Max(1, Fighters.ExpansionSettings.Current.expansionRosterMax);
        }

        // Uses a scroll on the grave. The revived hero becomes the active one; a hero who was active waits in the roster.
        void DoResurrect(FallenFighter grave)
        {
            var current = FighterSession.PlayerFighter;
            bool toExpansion = GraveBelongsToExpansion(grave);
            if (toExpansion && ExpansionCompanyFull()) { ReturnAfterBook(); return; }                                     // checked before the question too
            if (!toExpansion && current != null && RosterCount() >= SaveData.RosterMax) { ReturnAfterBook(); return; }   // checked before the question too

            var hero = Resurrection.Perform(_save, grave, catalog, _rng);
            if (hero == null)
            {
                ReturnAfterBook();
                if (_shopUi != null) _shopUi.Toast("The scroll did not work.", new Color(1f, 0.45f, 0.35f, 1f));
                return;
            }

            if (toExpansion)
            {
                // Roster1: back to the Expansion company; the arena roster and its active hero are not touched
                if (_save.expansionRoster == null) _save.expansionRoster = new List<FighterData>();
                _save.expansionRoster.Add(hero);
                SaveSystem.Save(_save);
                Sounds.heroResurrection.Play();
                if (debugLogs) Debug.Log("[Game] Resurrected into the Expansion company: " + hero.Summary());
                MerchantTalk.NoteHeroResurrected();
                ReturnAfterBook();
                if (_shopUi != null) _shopUi.Toast(hero.displayName + " returns to your Expansion company.", new Color(0.78f, 0.62f, 1f, 1f), 4.5f);
                return;
            }

            if (current != null)
            {
                if (_save.reserve == null) _save.reserve = new List<FighterData>();
                _save.reserve.Add(current);
            }
            FighterSession.PlayerFighter = hero;
            CodexRecruitHero();
            _save.hasFighter = true;
            _save.fighter = hero;
            if (current == null) _save.run = new RunState();      // a new start after a death (as before); a swap at the hub keeps the schedule
            SaveSystem.Save(_save);
            Sounds.heroResurrection.Play();   // the actual resurrection (not buying the scroll)
            if (debugLogs) Debug.Log("[Game] Resurrected: " + hero.Summary() + (current != null ? "  (" + current.displayName + " is now inactive)" : ""));
            MerchantTalk.NoteHeroResurrected();
            EnterHub();
            if (_shopUi != null)
            {
                string line = MerchantTalk.Line(MerchantEvent.PlayerResurrectsHero);
                if (!string.IsNullOrEmpty(line)) _shopUi.Toast(MerchantDialogue.Current.merchantName + ": " + line, new Color(1f, 0.82f, 0.25f, 1f), 4.5f);
            }
        }

        // An inactive hero of the roster becomes the active one; the active one (if any) takes their place in the roster.
        void SwapIn(FighterData next)
        {
            int index = _save.reserve != null ? _save.reserve.IndexOf(next) : -1;
            if (index < 0) { ReturnAfterBook(); return; }
            var current = FighterSession.PlayerFighter;
            _save.reserve.RemoveAt(index);
            if (current != null) _save.reserve.Insert(index, current);
            FighterSession.PlayerFighter = next;
            CodexRecruitHero();
            _save.hasFighter = true;
            _save.fighter = next;
            SaveSystem.Save(_save);
            if (debugLogs) Debug.Log("[Game] Active hero: " + next.Summary() + (current != null ? "  (" + current.displayName + " is now inactive)" : ""));
            EnterHub();
            if (_shopUi != null) _shopUi.Toast(next.displayName + " takes the field.", new Color(1f, 0.82f, 0.25f, 1f));
        }

        // Nothing changed: back to the screen the Book was opened from.
        void ReturnAfterBook()
        {
            if (_state == GameState.Roster) _ui.ShowRoster();
            else if (_state == GameState.Hub) ShowHubUi(FighterSession.PlayerFighter);
        }
    }
}

// File: Assets/Scripts/Game/GameController.Legends.cs
using System.Collections.Generic;
using Economy;
using Fighters;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The Hall of Legends' connection to the game loop (GameController is a partial class): the "Hall of Legends" button on the hub opens the
    /// hall of statues (HallOfLegendsStage) where the hub stage stands when the shop is set to AR in Settings. The conventional 2D version of
    /// the same packages comes with Phase C. It shares the shop's "busy" flag and hidden-stage slot, because no two shop windows are open together.
    /// Tapping a statue awakens it and walks it out (the stage); the sheet shows its potential and skills and sells it (ShopUI). A purchase
    /// unlocks the archetype for good and puts one of its heroes in the roster straight away; if that hero falls, another can be hired in the
    /// hall for the ordinary recruit price (RecruitCost). Murray stands at the edge of the hall as its curator (HallMurray): he is told about
    /// purchases, too little gold and leaving from here. Nothing here ever adds a character to the enemy, ally or boss pools.
    /// </summary>
    public sealed partial class GameController
    {
        HallOfLegendsStage _legendsStage;      // the hall on the table, if open

        // Called from ShopInit / ShopShutdown.
        void LegendsInit()
        {
            if (_shopUi == null) return;
            _shopUi.LegendsRequested += OnLegendsRequested;
            _shopUi.LegendsArLeave += OnLegendsArLeave;
            _shopUi.LegendsGroupStep += OnLegendsGroupStep;
            _shopUi.LegendsBought += OnLegendsBought;
            _shopUi.LegendsHireRequested += OnLegendsHireRequested;
            _shopUi.LegendsInsufficientGold += OnLegendsInsufficientGold;
            _shopUi.LegendsHasLivingHero = HasLivingLegend;
            _shopUi.LegendsHireCost = RecruitCost;
            _shopUi.LegendsRosterFull = () => RosterCount() >= SaveData.RosterMax;
        }

        void LegendsShutdown()
        {
            if (_legendsStage != null) { Destroy(_legendsStage.gameObject); _legendsStage = null; }
            if (_shopUi == null) return;
            _shopUi.LegendsRequested -= OnLegendsRequested;
            _shopUi.LegendsArLeave -= OnLegendsArLeave;
            _shopUi.LegendsGroupStep -= OnLegendsGroupStep;
            _shopUi.LegendsBought -= OnLegendsBought;
            _shopUi.LegendsHireRequested -= OnLegendsHireRequested;
            _shopUi.LegendsInsufficientGold -= OnLegendsInsufficientGold;
            _shopUi.LegendsHasLivingHero = null;
            _shopUi.LegendsHireCost = null;
            _shopUi.LegendsRosterFull = null;
        }

        void OnLegendsRequested()
        {
            if (_state != GameState.Hub || _shopBusy) return;
            if (!ShopSettings.IsAr)
            {
                _shopUi.Toast("The Hall of Legends menu arrives in a later update. Switch the shop to AR in Settings to visit the hall.", new Color(1f, 0.82f, 0.25f, 1f));
                return;
            }
            var data = HallOfLegendsData.Load();
            if (data == null)
            {
                Debug.LogWarning("[Game] No HallOfLegends asset in Resources: run Tools > Kaiju > Shop > Hall of Legends > Set Up Hall of Legends.");
                _shopUi.Toast("The Hall of Legends is not ready yet.", new Color(1f, 0.82f, 0.25f, 1f));
                return;
            }
            if (_placer == null || !_placer.HasPlacement)
            {
                _shopUi.Toast("Place the table first.", new Color(1f, 0.82f, 0.25f, 1f));
                return;
            }
            var expansion = catalog != null ? catalog.expansion : ExpansionCharacters.Active;
            _legendsStage = HallOfLegendsStage.Begin(_placer, data, expansion);
            if (_legendsStage == null)
            {
                _shopUi.Toast("No legends await in the hall just yet.", new Color(1f, 0.82f, 0.25f, 1f));
                return;
            }

            _legendsStage.BlockTap = _shopUi.IsPointerOverLegendsHud;
            _legendsStage.PackageSelected += _shopUi.SetLegendsSelection;
            _legendsStage.GroupChanged += _shopUi.SetLegendsGroup;
            _shopBusy = true;
            _ui.HideAll();
            _shopHiddenStage = _placer.CurrentStage;
            if (_shopHiddenStage != null) _shopHiddenStage.SetActive(false);
            _shopUi.OpenLegendsAr();
            _shopUi.SetLegendsGroup(_legendsStage.Group, _legendsStage.GroupCount);
            _shopUi.SetLegendsSelection(null);
            _legendsStage.AddMurray(catalog, FindAnimationPack());   // the curator (unless switched off on the hall asset); he greets you
            if (debugLogs) Debug.Log("[Game] Hall of Legends opened: " + _legendsStage.PackageCount + " package(s), preview " + data.EffectivePreview + ".");
        }

        void OnLegendsGroupStep(int delta)
        {
            if (_legendsStage != null) _legendsStage.StepGroup(delta);
        }

        void OnLegendsBought(LegendPackage package)
        {
            if (_legendsStage != null) _legendsStage.RefreshUnlocked(package);
            var hero = AddLegendToRoster(package);
            if (_legendsStage != null && _legendsStage.Murray != null) _legendsStage.Murray.OnPurchase();
            if (_shopUi != null)
            {
                if (hero != null)
                    _shopUi.Toast(package.Name + " unlocked! " + hero.displayName + " joins your roster. Make them active from the Roster page of the Book.", RecruitGoldColour, 5f);
                else
                    _shopUi.Toast(package.Name + " unlocked, but no hero could join your roster (see the log). You can hire one here later.", new Color(1f, 0.45f, 0.35f, 1f), 5f);
                _shopUi.RefreshLegends();
            }
        }

        // "Hire" on the sheet of a bought legend with nobody left in the roster: the recruit price, then a new hero of that archetype.
        void OnLegendsHireRequested(LegendPackage package, int cost)
        {
            if (package == null || !ArchetypeUnlocks.IsUnlocked(package.archetypeId) || HasLivingLegend(package)) return;
            if (RosterCount() >= SaveData.RosterMax)
            {
                if (_shopUi != null) _shopUi.Toast("Your roster is full (" + SaveData.RosterMax + " heroes). There is no room for another.", new Color(1f, 0.45f, 0.35f, 1f), 4f);
                return;
            }
            cost = Mathf.Max(0, cost);
            if (!Wallet.TrySpend(cost))
            {
                if (_shopUi != null) _shopUi.Toast("Not enough Gold: " + RecruitCostText(cost) + " needed.", new Color(1f, 0.45f, 0.35f, 1f));
                return;
            }
            var hero = AddLegendToRoster(package);
            if (hero == null)
            {
                Wallet.Add(cost);   // nothing joined, so nothing is charged
                if (_shopUi != null) _shopUi.Toast("No " + package.Name + " could join your roster (see the log). Your Gold was returned.", new Color(1f, 0.45f, 0.35f, 1f), 4.5f);
            }
            else
            {
                if (_legendsStage != null && _legendsStage.Murray != null) _legendsStage.Murray.OnPurchase();
                if (_shopUi != null)
                    _shopUi.Toast(hero.displayName + " the " + package.Name + " joins your roster" + (cost > 0 ? " for " + RecruitCostText(cost) : "") + ".", RecruitGoldColour, 4.5f);
            }
            if (_shopUi != null) _shopUi.RefreshLegends();
        }

        void OnLegendsInsufficientGold(LegendPackage package)
        {
            if (_legendsStage != null && _legendsStage.Murray != null) _legendsStage.Murray.OnInsufficientGold();
        }

        /// <summary>True when the active hero or a waiting one is of this package's models.</summary>
        bool HasLivingLegend(LegendPackage package)
        {
            if (package == null) return false;
            if (FighterSession.PlayerFighter != null && IsOfPackage(package, FighterSession.PlayerFighter.modelId)) return true;
            if (_save != null && _save.reserve != null)
                foreach (var h in _save.reserve) if (h != null && IsOfPackage(package, h.modelId)) return true;
            return false;
        }

        static bool IsOfPackage(LegendPackage package, string modelId)
        {
            if (string.IsNullOrEmpty(modelId)) return false;
            foreach (var m in package.models) if (m != null && m.modelId == modelId) return true;
            return false;
        }

        // A new hero of one of the package's models (picked at random when it has more than one, such as both Farmers), rolled like any
        // recruit and added to the roster as a waiting hero. Only models that have a player prefab in the FighterCatalog can join.
        // Returns null (and logs why) when none can, or when the roster is full. The caller has already dealt with the price.
        FighterData AddLegendToRoster(LegendPackage package)
        {
            if (package == null) return null;
            if (RosterCount() >= SaveData.RosterMax) { Debug.LogWarning("[Legends] The roster is full, so no " + package.Name + " joined it."); return null; }
            var ids = new List<string>();
            foreach (var m in package.models)
            {
                if (m == null || string.IsNullOrEmpty(m.modelId) || ids.Contains(m.modelId)) continue;
                var entry = catalog != null ? catalog.Find(m.modelId) : null;
                if (entry != null && entry.playerPrefab != null) ids.Add(m.modelId);
            }
            if (ids.Count == 0)
            {
                Debug.LogWarning("[Legends] No model of " + package.Name + " has a player prefab in the FighterCatalog, so no hero could join the roster. " +
                                 "Run Tools > Kaiju > Expansion > Set Up Expansion Archetypes.");
                return null;
            }
            var hero = FighterGenerator.GenerateRecruitOf(catalog, ids[UnityEngine.Random.Range(0, ids.Count)]);
            if (_save == null) _save = new SaveData();
            if (_save.reserve == null) _save.reserve = new List<FighterData>();
            _save.reserve.Add(hero);
            SaveSystem.Save(_save);
            Sounds.heroRecruit.Play();

            var lib = CodexLib;   // a recruited archetype is a discovered one
            if (lib != null && CodexRewards.Recruit(Codex, lib, hero.modelId)) CodexStore.Save(Codex);
            if (debugLogs) Debug.Log("[Legends] " + package.Name + " joined the roster: " + hero.Summary());
            return hero;
        }

        void OnLegendsArLeave()
        {
            string farewell = null, curator = null;
            if (_legendsStage != null && _legendsStage.Murray != null)
            {
                farewell = _legendsStage.Murray.Leave();   // never waits: shown as a toast while the hall closes
                curator = _legendsStage.Murray.MerchantName;
            }
            if (_legendsStage != null)
            {
                _legendsStage.PackageSelected -= _shopUi.SetLegendsSelection;
                _legendsStage.GroupChanged -= _shopUi.SetLegendsGroup;
                Destroy(_legendsStage.gameObject);
                _legendsStage = null;
            }
            _shopUi.CloseLegendsAr();
            if (_shopHiddenStage != null) _shopHiddenStage.SetActive(true);
            _shopHiddenStage = null;
            _shopBusy = false;
            if (_state == GameState.Hub) ShowHubUi(FighterSession.PlayerFighter);
            if (!string.IsNullOrEmpty(farewell) && _shopUi != null) _shopUi.Toast(curator + ": " + farewell, RecruitGoldColour, 4f);
        }
    }
}

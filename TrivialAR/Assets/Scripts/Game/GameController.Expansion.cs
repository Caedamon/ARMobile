// File: Assets/Scripts/Game/GameController.Expansion.cs
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Core;
using Fighters;
using UnityEngine;
using Weaponary;

namespace Game
{
    /// <summary>
    /// The Expansion Arena (Expansion1: arena layout, three-hero deployment, reinforcements, the three battle types).
    ///
    /// Hub button -> deployment screen (GameState.Deploy): up to three heroes from the roster, each with a class and a zone, and the battle
    /// type -> the arena spawns with ArenaRules.Current = Expansion -> the ExpansionDirector keeps the enemies coming -> the battle resolves
    /// ONCE (victory, defeat or extraction) -> result. Every way out of the battle puts ArenaRules back to Standard.
    ///
    /// Deaths are permanent for every deployed hero, the waiting ones too, through the same FallenFighter.Record / GraveLedger path as the
    /// Standard Arena. If the active hero falls, a surviving hero takes over; with nobody left the fighter selection comes up, as today.
    ///
    /// Test heroes (Editor and Development Builds only): generated from ExpansionSettings.testHeroes, never in the roster. A test battle
    /// saves nothing at all: no XP, Gold, Gems, items, graves, Codex or roster changes.
    /// </summary>
    public sealed partial class GameController
    {
        sealed class ExpHero
        {
            public ExpansionDeployment dep;
            public FighterIdentity id;
            public Health hp;
            public bool dead;
            public FighterData killer;
            public ExpansionHeroResult rec;
        }

        // deployment screen
        readonly ExpansionDeployment[] _expSlots = new ExpansionDeployment[3];
        readonly List<FighterData> _expTestHeroes = new List<FighterData>();
        ExpansionEncounterType _expEncounter = ExpansionEncounterType.EndlessExtraction;
        bool _expTestMode;

        // battle in progress
        readonly List<ExpHero> _expHeroes = new List<ExpHero>();
        ExpansionDirector _expDirector;
        ExpansionBattleResult _expResult;
        bool _expActive;          // an Expansion battle is on (MonitorFight hands over to MonitorExpansion)
        bool _expResolved;        // resolved once; nothing can resolve it again
        bool _expExtractRequested;

        static ExpansionSettings ExpSettings { get { return ExpansionSettings.Current; } }

        // ------------------------------------------------------------------ wiring (called from Start / OnDestroy)
        void ExpansionInit()
        {
            if (_ui == null) return;
            _ui.ExpansionClicked += OnExpansionOpen;
            _ui.ExpansionCommand += OnExpansionCommand;
        }

        void ExpansionShutdown()
        {
            if (_ui == null) return;
            _ui.ExpansionClicked -= OnExpansionOpen;
            _ui.ExpansionCommand -= OnExpansionCommand;
            ArenaRules.Current = ArenaMode.Standard;
        }

        // Called from ShowHubUi.
        void RefreshExpansionButton()
        {
            if (_ui == null) return;
            ExpCheckUnlock();
            bool unlocked = _save != null && _save.expansionUnlocked && ExpSettings.productionEnabled;
            bool show = ExpArenaOpen() && FighterSession.PlayerFighter != null;
            BookStage.ExpansionFallenVisible = ExpArenaOpen();   // Graves1: the Book shows the Expansion Fallen once the Expansion is open
            _ui.SetExpansionButton(show, unlocked ? "Expansion Arena" : "Expansion Arena  (test build)");
        }

        // Unlock1: release builds show the Expansion Arena only once it is unlocked (and the master switch is on); the Editor and
        // Development Builds always have it, for testing.
        bool ExpArenaOpen()
        {
            var s = ExpSettings;
            if (ExpansionSettings.IsDevelopmentBuild) return true;
            return s.productionEnabled && _save != null && _save.expansionUnlocked;
        }

        // The first time the arena roster holds unlockHeroCount heroes who meet the entry requirement at once (or the Expansion company
        // already has someone), the arena unlocks for good (it stays unlocked if heroes die or are promoted later). Murray announces it
        // once. Checked on every return to the hub; old saves that already qualify unlock on their first hub visit. The dev override
        // never sets the flag: only the save itself does.
        void ExpCheckUnlock()
        {
            if (_save == null || _save.expansionUnlocked) return;
            if (ExpReadyInArenaRoster().Count < Mathf.Max(1, ExpSettings.unlockHeroCount) && ExpRosterHeroes().Count == 0) return;
            _save.expansionUnlocked = true;
            SaveSystem.Save(_save);
            Debug.Log("[Expansion] Unlocked: " + (ExpRosterHeroes().Count > 0 ? "the Expansion company has " + ExpRosterHeroes().Count + " heroes." : ExpReadyInArenaRoster().Count + " arena heroes meet the entry requirement."));
            if (_shopUi != null)
                _shopUi.Toast(MerchantDialogue.Current.merchantName + ": A company of genuine calibre. How unexpected. The Expansion Arena is open to you; " +
                              "do try not to bleed on the new sand, it was frightfully expensive.", new Color(0.78f, 0.62f, 1f, 1f), 7f);
        }

        // ------------------------------------------------------------------ deployment screen
        void OnExpansionOpen()
        {
            if (_state != GameState.Hub || _shopBusy || _ui.ModalOpen || FighterSession.PlayerFighter == null || !ExpArenaOpen()) return;
            _state = GameState.Deploy;
            _expEncounter = ExpSettings.defaultEncounter;
            _expTestMode = false;
            FillSlotsFromRoster();
            _gearStarterJustGiven = Economy.ExpansionStash.GiveStarterOnce(ExpSettings) > 0;   // the one-off starter set (Armoury1)
            Economy.ExpansionStash.PurgeNonGeneric();   // character-only weapons (the Space Ranger's rifle) and unknown pieces leave the stash
            GearSanitize();                             // and any hand that held one is emptied (logged)
            _ui.HideAll();
            EnterExpansionCamp();   // Camp1: the camp first; Deploy, Armoury and Promote from there
        }

        // The first three heroes of the Expansion company, with the class and zone each was last deployed with.
        void FillSlotsFromRoster()
        {
            for (int i = 0; i < 3; i++) _expSlots[i] = null;
            var heroes = ExpEligibleHeroes();
            for (int i = 0; i < 3 && i < heroes.Count; i++)
            {
                var h = heroes[i];
                _expSlots[i] = new ExpansionDeployment
                {
                    hero = h,
                    combatClass = (CombatClass)Mathf.Clamp(h.expansionClass, 0, 3),
                    zone = (DeployZone)Mathf.Clamp(h.expansionZone, 0, 2),
                };
            }
        }

        // Test heroes: rolled once per visit to the screen (so names stay put while you set them up); never added to the roster.
        void FillSlotsFromTestHeroes()
        {
            for (int i = 0; i < 3; i++) _expSlots[i] = null;
            _expTestHeroes.Clear();
            var specs = ExpSettings.testHeroes;
            for (int i = 0; specs != null && i < specs.Count && _expTestHeroes.Count < 3; i++)
            {
                var spec = specs[i];
                if (spec == null || string.IsNullOrEmpty(spec.modelId) || catalog == null || catalog.Find(spec.modelId) == null)
                {
                    if (spec != null) Debug.LogWarning("[Expansion] Test hero " + (i + 1) + ": model '" + spec.modelId + "' is not in the FighterCatalog. Skipped.");
                    continue;
                }
                var d = FighterGenerator.GenerateRecruitOf(catalog, spec.modelId, _rng, spec.level);
                d.tier = spec.tier;
                ProgressionRules.ScaleToLevel(d, Mathf.Max(1, spec.level), _rng);
                ExpSettings.MakeEligible(d, catalog.ArchetypeOf(d.modelId));   // test heroes meet the entry requirement
                d.displayName = "[Test] " + d.displayName;
                _expTestHeroes.Add(d);
                _expSlots[_expTestHeroes.Count - 1] = new ExpansionDeployment
                {
                    hero = d, combatClass = spec.combatClass, zone = spec.zone, startingWeapon = spec.startingWeapon, testHero = true,
                };
            }
        }

        // Roster1: the Expansion company (SaveData.expansionRoster), the only heroes who fight in the Expansion Arena. Promoted heroes
        // met the entry requirement when they were promoted, so everyone in it may deploy.
        List<FighterData> ExpRosterHeroes()
        {
            var list = new List<FighterData>();
            if (_save != null && _save.expansionRoster != null)
                foreach (var x in _save.expansionRoster) if (x != null && !list.Contains(x)) list.Add(x);
            return list;
        }

        // The heroes who can be deployed and fitted in the Armoury: the whole Expansion company.
        List<FighterData> ExpEligibleHeroes() { return ExpRosterHeroes(); }

        // The ordinary arena roster (the Standard Arena's heroes): the active hero first, then the waiting ones.
        List<FighterData> ExpArenaRoster()
        {
            var list = new List<FighterData>();
            if (FighterSession.PlayerFighter != null) list.Add(FighterSession.PlayerFighter);
            if (_save != null && _save.reserve != null)
                foreach (var r in _save.reserve) if (r != null && !list.Contains(r)) list.Add(r);
            return list;
        }

        // Arena-roster heroes who meet the entry requirement (ExpansionSettings.IsEligible): those who can be promoted.
        List<FighterData> ExpReadyInArenaRoster()
        {
            var list = new List<FighterData>();
            foreach (var h in ExpArenaRoster()) if (ExpHeroReady(h)) list.Add(h);
            return list;
        }

        bool ExpHeroReady(FighterData hero)
        {
            string why;
            return ExpSettings.IsEligible(hero, hero != null && catalog != null ? catalog.ArchetypeOf(hero.modelId) : null, out why);
        }

        void ShowDeploy()
        {
            var s = ExpSettings;
            var views = new ExpansionSlotView[3];
            int count = 0;
            for (int i = 0; i < 3; i++)
            {
                var dep = _expSlots[i];
                if (dep == null || dep.hero == null) { views[i] = new ExpansionSlotView { empty = true }; continue; }
                count++;
                var h = dep.hero;
                var arch = catalog != null ? catalog.ArchetypeOf(h.modelId) : null;
                string archName = arch != null ? arch.displayName : h.modelId;
                string nature = arch != null ? ExpansionText.Label(arch.combatNature) : ExpansionText.Label(CombatNature.Unassigned);
                string weapon = dep.testHero ? (dep.startingWeapon != null ? "  -  " + dep.startingWeapon.name : "") : "\nGear: " + GearSummary(h);
                views[i] = new ExpansionSlotView
                {
                    name = h.displayName,
                    info = "Level " + h.level + "  " + FighterTiers.Label(h.tier) + " " + archName + "  -  " + nature + weapon,
                    className = ExpansionText.Label(dep.combatClass),
                    zone = (int)dep.zone,
                };
            }

            string info;
            switch (_expEncounter)
            {
                case ExpansionEncounterType.Extermination: info = "Defeat " + s.exterminationTarget + " enemies."; break;
                case ExpansionEncounterType.Endurance: info = "Survive for " + FormatClock(s.enduranceSeconds) + "."; break;
                case ExpansionEncounterType.Waves: info = "Clear " + s.WaveCount + " waves" + (s.finalBoss ? ", then defeat the boss." : "."); break;
                default: info = "They keep coming. Extract whenever you like."; break;
            }

            string hint = _expTestMode
                ? "Test battle: nothing is saved, nobody really dies."
                : (count == 0 ? "Choose at least one hero." : "A hero who falls here may be lost for good.");
            if (_expTestMode && count == 0) hint = "No test heroes: fill in Test Heroes on the ExpansionSettings asset.";
            if (!_expTestMode && ExpRosterHeroes().Count == 0)
            {
                int ready = ExpReadyInArenaRoster().Count;
                hint = ready > 0
                    ? "Your Expansion company is empty: press Promote (" + ready + (ready == 1 ? " hero is" : " heroes are") + " ready)."
                    : "Your Expansion company is empty, and no arena hero is ready yet: " + (s.requireMasteredSkills ? "every skill mastered, " : "") + s.minStat + "+ in each stat.";
            }
            _ui.ShowExpansionDeploy(ExpansionText.Label(_expEncounter), info, views, s.DevToolsAvailable, _expTestMode, hint, count > 0);
        }

        void OnExpansionCommand(ExpansionCmd cmd, int slot, int value)
        {
            if (cmd == ExpansionCmd.Extract)
            {
                if (_expActive && !_expResolved && _expEncounter == ExpansionEncounterType.EndlessExtraction) _expExtractRequested = true;
                return;
            }
            if (_state != GameState.Deploy) return;
            if (cmd >= ExpansionCmd.CampDeploy) { OnCampCommand(cmd); return; }   // the camp (GameController.Camp.cs)
            if (cmd >= ExpansionCmd.Promote) { OnPromoteCommand(cmd, slot, value); return; }   // the Promote screen (GameController.Promote.cs)
            if (cmd >= ExpansionCmd.Armoury) { OnGearCommand(cmd, slot, value); return; }   // the Armoury screen (GameController.Armoury.cs)

            switch (cmd)
            {
                case ExpansionCmd.Back:
                    // Camp1: back to the camp (test heroes are put away; the hub is one more Back from there)
                    if (_expTestMode) { _expTestMode = false; FillSlotsFromRoster(); }
                    _ui.HideAll();
                    ShowCampUi();
                    return;
                case ExpansionCmd.Deploy:
                    StartExpansionBattle();
                    return;
                case ExpansionCmd.Encounter:
                    int encounterTypes = System.Enum.GetValues(typeof(ExpansionEncounterType)).Length;
                    _expEncounter = (ExpansionEncounterType)((((int)_expEncounter + value) % encounterTypes + encounterTypes) % encounterTypes);
                    break;
                case ExpansionCmd.TestHeroes:
                    if (!ExpSettings.DevToolsAvailable) return;
                    _expTestMode = !_expTestMode;
                    if (_expTestMode) FillSlotsFromTestHeroes(); else FillSlotsFromRoster();
                    break;
                case ExpansionCmd.Hero:
                    CycleSlotHero(slot, value);
                    break;
                case ExpansionCmd.Class:
                    if (SlotOk(slot)) _expSlots[slot].combatClass = (CombatClass)(((int)_expSlots[slot].combatClass + value + 4) % 4);
                    break;
                case ExpansionCmd.Zone:
                    if (SlotOk(slot)) _expSlots[slot].zone = (DeployZone)Mathf.Clamp(value, 0, 2);
                    break;
            }
            ShowDeploy();
        }

        bool SlotOk(int slot) { return slot >= 0 && slot < 3 && _expSlots[slot] != null && _expSlots[slot].hero != null; }

        // < and > on a slot: the next hero who is in no other slot, then 'Empty', then round again.
        void CycleSlotHero(int slot, int dir)
        {
            if (slot < 0 || slot >= 3) return;
            var pool = _expTestMode ? new List<FighterData>(_expTestHeroes) : ExpEligibleHeroes();
            var options = new List<FighterData> { null };   // null = Empty
            foreach (var h in pool)
            {
                bool taken = false;
                for (int i = 0; i < 3; i++) if (i != slot && _expSlots[i] != null && _expSlots[i].hero == h) taken = true;
                if (!taken) options.Add(h);
            }
            var current = _expSlots[slot] != null ? _expSlots[slot].hero : null;
            int at = Mathf.Max(0, options.IndexOf(current));
            var next = options[(at + dir + options.Count) % options.Count];
            if (next == null) { _expSlots[slot] = null; return; }

            CombatClass cls = _expSlots[slot] != null ? _expSlots[slot].combatClass : (CombatClass)Mathf.Clamp(next.expansionClass, 0, 3);
            DeployZone zone = _expSlots[slot] != null ? _expSlots[slot].zone : (DeployZone)Mathf.Clamp(next.expansionZone, 0, 2);
            WeaponDefinition weapon = null;
            if (_expTestMode)
            {
                int k = _expTestHeroes.IndexOf(next);
                var specs = ExpSettings.testHeroes;
                if (k >= 0 && specs != null)
                    foreach (var sp in specs) if (sp != null && sp.modelId == next.modelId) { weapon = sp.startingWeapon; break; }
            }
            _expSlots[slot] = new ExpansionDeployment { hero = next, combatClass = cls, zone = zone, startingWeapon = weapon, testHero = _expTestMode };
        }

        // ------------------------------------------------------------------ the battle
        void StartExpansionBattle()
        {
            var team = new List<ExpansionDeployment>();
            for (int i = 0; i < 3; i++) if (SlotOk(i)) team.Add(_expSlots[i]);
            if (team.Count == 0) return;
            // safety net: only heroes of the Expansion company (Roster1) ever enter
            foreach (var dep in team)
                if (!dep.testHero && !ExpRosterHeroes().Contains(dep.hero))
                {
                    Debug.LogWarning("[Expansion] " + dep.hero.displayName + " is not in the Expansion company. Battle not started.");
                    return;
                }

            // a real battle remembers each hero's choice for next time (test heroes are thrown away anyway)
            if (!_expTestMode)
            {
                GearSanitize();
                foreach (var dep in team) { dep.hero.expansionClass = (int)dep.combatClass; dep.hero.expansionZone = (int)dep.zone; GearApply(dep); }
                if (_save != null) SaveSystem.Save(_save);
            }

            ExpansionSession.Clear();
            ExpansionSession.Team.AddRange(team);
            ExpansionSession.Encounter = _expEncounter;
            ExpansionSession.TestMode = _expTestMode;
            EnterExpansionFight();
        }

        void EnterExpansionFight()
        {
            var s = ExpSettings;
            _mode = FightMode.Expansion;
            _card = null;
            _fromSchedule = false;
            FighterSession.ClearGroup();
            FighterSession.Mode = FightMode.Expansion;
            FighterSession.EnemyFighter = null;
            ArenaRules.Current = ArenaMode.Expansion;   // signature loadouts, expansion-only weapons; back to Standard in every way out

            _state = GameState.Fight;
            _fightEnding = false;
            _endMatchShown = false;
            _fightStarted = Time.time;
            _profBefore = ProgressionRules.ProfSnapshot(FighterSession.PlayerFighter);
            _roster = null;
            _expActive = false;
            _expResolved = false;
            _expExtractRequested = false;
            _expHeroes.Clear();
            _ui.HideAll();
            _ui.ShowEndMatch(false);
            SetHud(true);

            var stage = _placer.InstantiateStage(arenaPrefab);
            _arena = stage != null ? stage.GetComponent<ArenaFighterSpawner>() : null;
            if (_arena == null || !_arena.IsExpansionArena || _arena.Player == null)
            {
                Debug.LogError("[Expansion] The arena did not spawn the team. Check the Console above for [Fighters] errors.");
                ExpansionLeave();
                EnterHub();
                return;
            }
            AddArenaFloor(stage);
            AddZoneLines(stage);

            // the starting team, recorded now: class XP (Phase F) is counted on the team that started, never on the survivors
            _expResult = new ExpansionBattleResult
            {
                encounterType = ExpansionSession.Encounter,
                encounterTarget = ExpansionSession.Encounter == ExpansionEncounterType.Extermination ? s.exterminationTarget
                                : ExpansionSession.Encounter == ExpansionEncounterType.Endurance ? Mathf.RoundToInt(s.enduranceSeconds)
                                : ExpansionSession.Encounter == ExpansionEncounterType.Waves ? s.WaveCount : 0,
                testBattle = ExpansionSession.TestMode,
                dateUtc = System.DateTime.UtcNow.ToString("o"),
            };
            var spawned = new List<FighterIdentity> { _arena.Player };
            spawned.AddRange(_arena.Allies);
            int topLevel = 1;
            foreach (var dep in ExpansionSession.Team)
            {
                FighterIdentity id = null;
                foreach (var f in spawned) if (f != null && f.Data == dep.hero) { id = f; break; }
                if (id == null) continue;   // the model had no prefab: this hero never entered the arena
                var arch = catalog != null ? catalog.ArchetypeOf(dep.hero.modelId) : null;
                var rec = new ExpansionHeroResult
                {
                    heroId = dep.hero.id, displayName = dep.hero.displayName, modelId = dep.hero.modelId,
                    archetypeId = arch != null ? arch.Id : "", combatClass = dep.combatClass, zone = dep.zone,
                    nature = arch != null ? arch.combatNature : CombatNature.Unassigned, levelAtStart = dep.hero.level, testHero = dep.testHero,
                };
                _expResult.team.Add(rec);
                _expHeroes.Add(new ExpHero { dep = dep, id = id, hp = id.GetComponent<Health>(), rec = rec });
                topLevel = Mathf.Max(topLevel, dep.hero.level);
            }

            Economy.ExpansionLoot.BeginBattle();   // Loot1: drops and sightings of this battle
            _expDirector = stage.AddComponent<ExpansionDirector>();
            _expDirector.Begin(_arena, s, catalog, ExpansionSession.Encounter, topLevel, _rng);
            _lastEnemy = null;
            _expActive = true;
            _ui.ShowExpansionHud(true, ExpansionSession.Encounter == ExpansionEncounterType.EndlessExtraction);
            if (debugLogs) Debug.Log("[Expansion] Battle starts: " + ExpansionText.Label(ExpansionSession.Encounter) + ", " + _expHeroes.Count + " heroes" + (ExpansionSession.TestMode ? " (TEST)" : ""));
        }

        // Thin lines on the floor between Far, Mid and Close, and in front of Close (where the front line starts).
        void AddZoneLines(GameObject stage)
        {
            var s = ExpSettings;
            if (stage == null || !s.showZoneLines) return;
            var mat = StageMaterials.Make(s.zoneLineColour);
            float width = 2f * s.laneHalfWidth + 0.12f;
            float[] xs = { (s.farX + s.midX) * 0.5f, (s.midX + s.closeX) * 0.5f, s.closeX + s.zoneHalfDepth };
            foreach (float x in xs)
            {
                var line = GameObject.CreatePrimitive(PrimitiveType.Cube);
                line.name = "ZoneLine";
                var col = line.GetComponent<Collider>();
                if (col != null) Destroy(col);
                line.transform.SetParent(stage.transform, false);
                line.transform.localPosition = new Vector3(x, -0.001f, 0f);
                line.transform.localScale = new Vector3(0.006f, 0.002f, width);
                var rend = line.GetComponent<Renderer>();
                if (rend != null)
                {
                    rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    if (mat != null) rend.sharedMaterial = mat;
                }
            }
        }

        // Every frame of an Expansion battle (from MonitorFight). Deaths are noted as they happen; the battle resolves exactly once.
        void MonitorExpansion()
        {
            if (_fightEnding || _expResolved || _arena == null || _expDirector == null) return;
            float elapsed = Time.time - _fightStarted;

            bool anyAlive = false;
            foreach (var h in _expHeroes)
            {
                if (!h.dead && (h.id == null || h.hp == null || h.hp.IsDead))
                {
                    h.dead = true;
                    h.rec.died = true;
                    h.rec.diedAtSeconds = elapsed;
                    h.killer = h.id != null ? _expDirector.NearestLivingEnemy(h.id.transform.position) : null;
                    if (h.killer == null && _expDirector.DefeatedData.Count > 0) h.killer = _expDirector.DefeatedData[_expDirector.DefeatedData.Count - 1];
                    h.rec.killerName = h.killer != null ? h.killer.displayName : "";
                    if (debugLogs) Debug.Log("[Expansion] " + h.dep.hero.displayName + " has fallen" + (h.killer != null ? " (" + h.killer.displayName + ")" : "") + ".");
                }
                if (!h.dead) anyAlive = true;
            }

            var s = ExpSettings;
            var type = ExpansionSession.Encounter;
            _ui.SetExpansionHudText(HudLine(type, elapsed, s));

            // one decision per frame, in this order: a wiped team is a defeat even if the last enemy fell in the same frame
            var outcome = ExpansionOutcome.None;
            if (debugOutcome != DebugOutcome.None && elapsed > 4f) outcome = debugOutcome == DebugOutcome.ForceVictory ? ExpansionOutcome.Victory : ExpansionOutcome.Defeat;
            else if (!anyAlive) outcome = ExpansionOutcome.Defeat;
            else if (type == ExpansionEncounterType.Extermination && _expDirector.Defeated >= s.exterminationTarget) outcome = ExpansionOutcome.Victory;
            else if (type == ExpansionEncounterType.Endurance && elapsed >= s.enduranceSeconds) outcome = ExpansionOutcome.Victory;
            else if (type == ExpansionEncounterType.Waves && _expDirector.AllWavesCleared) outcome = ExpansionOutcome.Victory;
            else if (_expExtractRequested) outcome = ExpansionOutcome.Extracted;

            if (outcome != ExpansionOutcome.None) ResolveExpansion(outcome, elapsed);
        }

        // Three lines: the wave (or the mode's own readout), the enemies left in the wave, and the countdown to the next pulse (or, in a
        // break, to the next wave). The countdown line is left out when nothing more will spawn in this wave.
        string HudLine(ExpansionEncounterType type, float elapsed, ExpansionSettings s)
        {
            var d = _expDirector;
            int wave = d.CurrentWave;
            string first, second;
            switch (type)
            {
                case ExpansionEncounterType.Extermination:
                    first = "Defeated " + d.Defeated + " / " + s.exterminationTarget;
                    second = "Enemies left: " + d.EnemiesLeftInWave;
                    break;
                case ExpansionEncounterType.Waves:
                    first = d.IsFinalBossWave ? "Final wave: boss" : "Wave " + wave + " / " + d.TotalWaves;
                    second = d.IsFinalBossWave ? "Enemies left in the final wave: " + d.EnemiesLeftInWave : "Enemies left in wave " + wave + ": " + d.EnemiesLeftInWave;
                    break;
                case ExpansionEncounterType.Endurance:
                    first = "Wave " + wave + "  -  " + FormatClock(Mathf.Max(0f, s.enduranceSeconds - elapsed)) + " left  -  Defeated " + d.Defeated;
                    second = "Enemies left in wave " + wave + ": " + d.EnemiesLeftInWave;
                    break;
                default:
                    first = "Wave " + wave + "  -  Defeated " + d.Defeated + "  -  " + FormatClock(elapsed);
                    second = "Enemies left in wave " + wave + ": " + d.EnemiesLeftInWave;
                    break;
            }
            if (d.InBreak) second = "Wave " + wave + " cleared";

            float next = d.SecondsToNextPulse;
            if (next < 0f) return first + "\n" + second;
            int secs = Mathf.CeilToInt(next);
            string third = !d.InBreak ? "New enemies in " + secs
                         : d.NextWaveIsFinalBoss ? "Final wave in " + secs
                         : "Wave " + (wave + 1) + " in " + secs;
            return first + "\n" + second + "\n" + third;
        }

        static string FormatClock(float seconds)
        {
            int t = Mathf.CeilToInt(Mathf.Max(0f, seconds));
            return (t / 60) + ":" + (t % 60).ToString("00");
        }

        void ResolveExpansion(ExpansionOutcome outcome, float elapsed)
        {
            if (_expResolved) return;
            _expResolved = true;
            _fightEnding = true;
            _expDirector.Stop();                                            // no more enemies, pending ones dropped
            if (outcome != ExpansionOutcome.Defeat)
            {
                // nobody falls after the result is decided: the enemies stop, and lingering zones or bleeds can no longer hurt the survivors
                _expDirector.StandDownEnemies();
                foreach (var h in _expHeroes) if (!h.dead && h.hp != null) h.hp.damageGuard = amount => 0f;
            }
            _ui.ShowExpansionHud(false, false);

            _expResult.outcome = outcome;
            _expResult.durationSeconds = elapsed;
            _expResult.enemiesDefeated = _expDirector.Defeated;
            _expResult.enemiesSpawned = _expDirector.Spawned;
            if (debugLogs) Debug.Log("[Expansion] Resolved: " + ExpansionText.Label(outcome) + " after " + FormatClock(elapsed) + ", " + _expDirector.Defeated + " defeated, " + _expDirector.Spawned + " spawned.");
            StartCoroutine(ExpansionEndAfterDelay());
        }

        IEnumerator ExpansionEndAfterDelay()
        {
            yield return new WaitForSeconds(fightEndDelay);
            if (_state == GameState.Fight) EnterExpansionResult();
        }

        // Everything that ends an Expansion battle, whichever way: rules back to Standard, timed effects off, the session forgotten.
        void ExpansionLeave()
        {
            if (_expDirector != null) _expDirector.Stop();
            _expDirector = null;
            _expActive = false;
            ArenaRules.Current = ArenaMode.Standard;
            FighterSession.Mode = FightMode.DeathMatch;
            _mode = FightMode.DeathMatch;
            Fighters.SkillRunner.EndEncounter();   // zones, summons, shields and props end with the battle
            Combat.Projectile.ClearAll();          // and so does anything still in the air
            ExpansionSession.Clear();
            _ui.ShowExpansionHud(false, false);
        }

        void EnterExpansionResult()
        {
            var r = _expResult;
            var defeated = _expDirector != null ? new List<FighterData>(_expDirector.DefeatedData) : new List<FighterData>();
            bool test = r == null || r.testBattle;
            ExpansionLeave();
            _state = GameState.Result;
            SetHud(false);
            _ui.ShowEndMatch(false);
            ExpansionSession.LastResult = r;

            string title;
            Color colour;
            switch (r != null ? r.outcome : ExpansionOutcome.Defeat)
            {
                case ExpansionOutcome.Victory: title = "VICTORY"; colour = new Color(1f, 0.82f, 0.25f); break;
                case ExpansionOutcome.Extracted: title = "EXTRACTED"; colour = new Color(0.70f, 0.55f, 1f); break;
                default: title = "DEFEATED"; colour = new Color(0.92f, 0.30f, 0.30f); break;
            }

            // Deaths1: who of the fallen is lost for good, rolled exactly once, here, before anything is saved (test battles roll too, to show it)
            if (r != null) ExpRollDeaths(r);

            if (test)
            {
                // a test battle changes nothing that is kept: back to the hub with the real hero
                var sbt = new StringBuilder();
                sbt.Append(ExpansionText.Label(r.encounterType)).Append("  -  ").Append(FormatClock(r.durationSeconds));
                sbt.Append("\n").Append(r.enemiesDefeated).Append(" defeated, ").Append(r.enemiesSpawned).Append(" spawned");
                foreach (var h in r.team) sbt.Append("\n").Append(h.displayName).Append("  -  ").Append(ExpFateLabel(h));
                sbt.Append(Economy.ExpansionLoot.EndBattle(false, true));   // Loot1: shown, not kept
                sbt.Append("\n(test battle: nothing was saved)");
                Debug.Log("[Expansion] Test result: " + JsonUtility.ToJson(r));
                ShowFighterStage(FighterSession.PlayerFighter);
                _resultToHub = FighterSession.PlayerFighter != null;
                _ui.ShowResult("TEST: " + title, colour, sbt.ToString(), "Continue");
                return;
            }

            if (_save == null) _save = new SaveData();
            if (_save.fallen == null) _save.fallen = new List<FallenFighter>();
            if (_save.reserve == null) _save.reserve = new List<FighterData>();
            bool won = r.outcome == ExpansionOutcome.Victory;
            bool paid = r.outcome == ExpansionOutcome.Victory || r.outcome == ExpansionOutcome.Extracted;

            var sb = new StringBuilder();
            sb.Append(ExpansionText.Label(r.encounterType)).Append("  -  ").Append(FormatClock(r.durationSeconds)).Append("  -  ").Append(r.enemiesDefeated).Append(" defeated");

            // Roster1: everyone here is from the Expansion company; nothing below touches the arena roster's active hero, run or schedule
            FighterData firstFallen = null;
            int heroXpTotal = 0;
            foreach (var h in _expHeroes)
            {
                var hero = h.dep.hero;
                hero.fights++;
                if (h.dead && h.rec.diedPermanently)
                {
                    // permanent death through the same path as the Standard Arena (one memorial per hero, frozen texts, resurrection snapshot).
                    // The killer is the enemy remembered at the moment the hero fell. They leave the Expansion company, so their Armoury
                    // pieces are free again.
                    _save.fallen.Add(FallenFighter.Record(catalog, hero, h.killer, FightMode.Expansion));
                    RemoveFromExpansionRoster(hero);
                    if (firstFallen == null) firstFallen = hero;
                    sb.Append("\n").Append(hero.displayName).Append("  -  ").Append(ExpFateLabel(h.rec));
                    continue;
                }
                if (h.dead)
                {
                    // knocked out: stays in the company with everything (progress, gear); no XP for this battle (Carl's rule).
                    // Full wipe (Carl): the win streak resets too; with someone still standing it is kept.
                    if (r.wipeRoll >= 0f) hero.streak = 0;
                    sb.Append("\n").Append(hero.displayName).Append("  -  ").Append(ExpFateLabel(h.rec));
                    continue;
                }

                if (won) { hero.wins++; hero.streak++; if (hero.streak > hero.bestStreak) hero.bestStreak = hero.streak; }
                int xp = 0;
                if (paid)
                {
                    float sum = 0f;
                    foreach (var foe in defeated) if (foe != null) sum += ProgressionRules.XpReward(hero, foe);
                    xp = Mathf.RoundToInt(sum * ExpSettings.heroXpPerKill);
                }
                if (xp > 0)
                {
                    var up = ProgressionRules.AddXp(hero, xp, _rng);
                    h.rec.xpGained = xp;
                    heroXpTotal += xp;
                    sb.Append("\n").Append(hero.displayName).Append("  -  Survived, +").Append(xp).Append(" XP");
                    if (up.levelsGained > 0) sb.Append("  (level ").Append(hero.level).Append("!)");
                }
                else sb.Append("\n").Append(hero.displayName).Append("  -  Survived");
            }
            r.heroXpTotal = heroXpTotal;
            if (won) _save.totalWins++;
            // Full wipe (Carl): the knocked-out heroes' win streaks reset (above). There is no Expansion schedule to reset (yet).
            sb.Append(Economy.ExpansionLoot.EndBattle(true, paid || ExpSettings.keepDropsOnDefeat));   // Loot1: drops to the stash, sightings, blueprints
            if (r.wipeRoll >= 0f) sb.Append("\nThe whole company fell. Winning streaks start again.");
            if (ExpRosterHeroes().Count == 0) sb.Append("\nYour Expansion company is empty: promote heroes from the arena roster.");

            if (FighterSession.PlayerFighter != null)
            {
                _save.hasFighter = true;
                _save.fighter = FighterSession.PlayerFighter;
            }
            SaveSystem.Save(_save);
            Debug.Log("[Expansion] Result: " + JsonUtility.ToJson(r));

            if (firstFallen != null)
            {
                if (Sounds.heroDeath != null) Sounds.heroDeath.Play();
                if (Sounds.mementoMoriInscription != null) Sounds.mementoMoriInscription.Play(Mathf.Max(0f, Sounds.inscriptionDelay));
            }
            else if (won && Sounds.victory != null) Sounds.victory.Play();

            // back to the hub with the arena's active hero (an Expansion battle never changes who that is; no tombstone)
            if (FighterSession.PlayerFighter != null) ShowFighterStage(FighterSession.PlayerFighter);
            _resultToHub = FighterSession.PlayerFighter != null;
            _ui.ShowResult(title, colour, sb.ToString(), _resultToHub ? "Continue" : "Choose a new fighter");
        }

        // Deaths1 (Carl's rule). A hero who falls in battle is only DOWN. At the end, once:
        //  - someone still standing: each fallen hero rolls on its own; under fallDeathChance = lost for good, else knocked out;
        //  - full wipe: one roll; under wipeDeathChance = ONE random fallen hero is lost for good; everyone else is knocked out.
        void ExpRollDeaths(ExpansionBattleResult r)
        {
            var s = ExpSettings;
            var fallen = new List<ExpHero>();
            bool anyStanding = false;
            foreach (var h in _expHeroes)
            {
                h.rec.knockedOut = false;
                h.rec.diedPermanently = false;
                h.rec.deathRoll = -1f;
                if (h.dead) fallen.Add(h); else anyStanding = true;
            }
            r.wipeRoll = -1f;
            if (fallen.Count == 0) return;

            if (anyStanding)
            {
                foreach (var h in fallen)
                {
                    h.rec.deathRoll = (float)_rng.NextDouble();
                    h.rec.diedPermanently = h.rec.deathRoll < s.fallDeathChance;
                    h.rec.knockedOut = !h.rec.diedPermanently;
                }
            }
            else
            {
                r.wipeRoll = (float)_rng.NextDouble();
                ExpHero lost = r.wipeRoll < s.wipeDeathChance ? fallen[_rng.Next(fallen.Count)] : null;
                foreach (var h in fallen)
                {
                    h.rec.diedPermanently = h == lost;
                    h.rec.knockedOut = h != lost;
                }
            }
            if (debugLogs)
                foreach (var h in fallen)
                    Debug.Log("[Expansion] " + h.rec.displayName + ": " + (h.rec.diedPermanently ? "lost for good" : "knocked out") +
                              (anyStanding ? " (roll " + h.rec.deathRoll.ToString("0.00") + " vs " + s.fallDeathChance.ToString("0.00") + ")"
                                           : " (wipe roll " + r.wipeRoll.ToString("0.00") + " vs " + s.wipeDeathChance.ToString("0.00") + ")"));
        }

        // One short line per hero on the result screen.
        static string ExpFateLabel(ExpansionHeroResult h)
        {
            if (h == null || !h.died) return "Survived";
            if (h.diedPermanently) return "Fell - lost for good";
            return "Knocked out - recovers";
        }

        // A hero of the Expansion company who is lost for good leaves it (by reference, or by id for a copy).
        void RemoveFromExpansionRoster(FighterData hero)
        {
            if (_save == null || _save.expansionRoster == null || hero == null) return;
            if (_save.expansionRoster.Remove(hero)) return;
            for (int i = _save.expansionRoster.Count - 1; i >= 0; i--)
                if (_save.expansionRoster[i] != null && _save.expansionRoster[i].id == hero.id) _save.expansionRoster.RemoveAt(i);
        }

        // A waiting hero leaves the arena roster (by reference, or by id for a copy); used when a waiting hero is promoted (Roster1).
        void RemoveFromReserve(FighterData hero)
        {
            if (_save == null || _save.reserve == null || hero == null) return;
            if (_save.reserve.Remove(hero)) return;
            for (int i = _save.reserve.Count - 1; i >= 0; i--)
                if (_save.reserve[i] != null && _save.reserve[i].id == hero.id) _save.reserve.RemoveAt(i);
        }
    }
}

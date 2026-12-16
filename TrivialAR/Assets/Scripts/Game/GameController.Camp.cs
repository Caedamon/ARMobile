// File: Assets/Scripts/Game/GameController.Camp.cs
using System.Collections.Generic;
using Fighters;
using UnityEngine;
using Weaponary;

namespace Game
{
    /// <summary>
    /// Camp1: the Expansion camp. The hub's Expansion button opens it: the Expansion company (at most six) idles round the edge of the table
    /// on the same placed stage the hub uses (a RosterStage, no new Unity scene), nobody front and centre. From here: Deploy (the deployment
    /// screen), Armoury (the hero being fitted steps front and centre and holds exactly what they will fight with), Promote, and Back to the
    /// hub. The camp's puppets go with the stage: the hub, a battle or the fighter selection each place a stage of their own.
    /// </summary>
    public sealed partial class GameController
    {
        string _gearPreviewKey;            // what the front hero shows now (hero + pieces), so a page turn does not rebuild them
        WeaponDefinition _gearPreviewLoadout;   // the runtime loadout made for the preview (destroyed when replaced)

        void EnterExpansionCamp()
        {
            _gearPreviewKey = null;
            _roster = NewRosterStage("ExpansionCamp");
            if (_roster != null)
            {
                _roster.Init(catalog, showcaseWeapons, loadoutPool);
                _roster.ShowExpansionCamp(ExpRosterHeroes());
            }
            ShowCampUi();
        }

        void ShowCampUi()
        {
            int n = ExpRosterHeroes().Count;
            int max = Mathf.Max(1, ExpSettings.expansionRosterMax);
            string murray = n == 0
                ? "\"An empty camp. Charming. Promote someone worth feeding and I shall have the kettle on.\""
                : "\"Your company, idling at my expense. Do deploy them before they eat the furniture.\"";
            _ui.ShowExpansionCamp("Expansion company: " + n + " / " + max, murray, n > 0 || ExpSettings.DevToolsAvailable, ExpSettings.DevToolsAvailable);
        }

        // The camp's own buttons (CampDeploy, CampArmoury, CampPromote, CampBack).
        void OnCampCommand(ExpansionCmd cmd)
        {
            switch (cmd)
            {
                case ExpansionCmd.CampDeploy:
                    _ui.HideCampPanel();
                    ShowDeploy();
                    return;
                case ExpansionCmd.CampArmoury:
                    OnGearCommand(ExpansionCmd.Armoury, 0, 0);
                    return;
                case ExpansionCmd.CampPromote:
                    OnPromoteCommand(ExpansionCmd.Promote, 0, 0);
                    return;
                case ExpansionCmd.CampLearnBlueprints:
                    if (!ExpSettings.DevToolsAvailable) return;   // never in a release build
                    int learned = Economy.ExpansionLoot.LearnAllBlueprints();
                    if (_shopUi != null) _shopUi.Toast(learned > 0 ? "Dev: " + learned + " blueprints learned." : "Dev: every blueprint is known already.", new Color(0.6f, 0.9f, 1f, 1f), 3f);
                    return;
                case ExpansionCmd.CampBack:
                    GearPreviewClear();
                    _ui.HideAll();
                    EnterHub();      // a stage of its own: the camp and its puppets go
                    return;
            }
        }

        // The Armoury preview: this hero front and centre with their gear (Armoury pieces, else the signature loadout, else bare hands),
        // through the same WeaponHolder.Equip and quality rolls as the battle.
        void GearPreview(FighterData hero, StashItemPair pieces, ArchetypeDefinition arch)
        {
            if (_roster == null) return;
            string key = hero != null ? hero.id + "|" + pieces.mainUid + "|" + pieces.offUid : "";
            if (key == _gearPreviewKey) return;
            _gearPreviewKey = key;

            WeaponDefinition loadout = null;
            WeaponRoll mainRoll = null, offRoll = null;
            WeaponDefinition made = null;
            if (pieces.main != null)
            {
                made = ArenaFighterSpawner.ComposeArmouryLoadout(pieces.main, pieces.off, loadoutPool);
                loadout = made;
                mainRoll = new WeaponRoll(pieces.mainQuality);
                offRoll = new WeaponRoll(pieces.offQuality);
            }
            else if (arch != null && arch.signatureLoadout != null) loadout = arch.signatureLoadout;

            _roster.ShowFrontHero(hero, loadout, mainRoll, offRoll);
            if (_gearPreviewLoadout != null) Destroy(_gearPreviewLoadout);
            _gearPreviewLoadout = made;
        }

        void GearPreviewClear()
        {
            _gearPreviewKey = null;
            if (_roster != null) _roster.ClearFrontHero();
            if (_gearPreviewLoadout != null) Destroy(_gearPreviewLoadout);
            _gearPreviewLoadout = null;
        }

        /// <summary>The two Armoury pieces of one hero, as the preview needs them.</summary>
        struct StashItemPair
        {
            public string mainUid, offUid;
            public WeaponDefinition main, off;
            public WeaponQuality mainQuality, offQuality;
        }
    }
}

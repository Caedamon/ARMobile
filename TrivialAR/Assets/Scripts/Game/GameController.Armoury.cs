// File: Assets/Scripts/Game/GameController.Armoury.cs
using System.Collections.Generic;
using Economy;
using Fighters;
using UnityEngine;
using Weaponary;

namespace Game
{
    /// <summary>
    /// The Expansion Armoury (Armoury1). Opened from the deployment screen. Each roster hero who may enter the Expansion Arena carries a main-hand
    /// and an off-hand piece from the Expansion stash (Economy.ExpansionStash); a piece belongs to one hero at a time. The choice is saved on the
    /// hero (FighterData.expansionMainItem / expansionOffItem). Who holds what is worked out from the Expansion company (Roster1), so a fallen hero's pieces are
    /// back in the stash at once. Test heroes ignore all of this and bring the weapons set on ExpansionSettings.
    /// </summary>
    public sealed partial class GameController
    {
        int _gearHero;          // index into ExpEligibleHeroes() (the Expansion company, Roster1)
        int _gearSlot;          // 0 main hand, 1 off hand
        int _gearPage;
        bool _gearStarterJustGiven;
        readonly List<StashItem> _gearChoices = new List<StashItem>();   // the list on screen (all pages)

        // ------------------------------------------------------------------ who holds what
        /// <summary>
        /// Clears every hand that points at a piece that no longer exists or that an earlier hero in the roster already holds (a revived hero,
        /// a reset shop). Saves when anything changed.
        /// </summary>
        void GearSanitize()
        {
            if (_save == null) return;
            var seen = new HashSet<string>();
            bool changed = false;
            foreach (var h in ExpRosterHeroes())
            {
                if (h == null) continue;
                if (h.expansionMainItem == null) h.expansionMainItem = "";
                if (h.expansionOffItem == null) h.expansionOffItem = "";
                if (!GearKeep(h.expansionMainItem, seen)) { Debug.Log("[Armoury] " + h.displayName + ": main hand emptied (that piece is gone from the stash or held by another hero)."); h.expansionMainItem = ""; changed = true; }
                if (!GearKeep(h.expansionOffItem, seen)) { Debug.Log("[Armoury] " + h.displayName + ": off hand emptied (that piece is gone from the stash or held by another hero)."); h.expansionOffItem = ""; changed = true; }
                // Weapons2: large gear only in the hands of a large hero
                if (GearTooBig(h, h.expansionMainItem)) { Debug.Log("[Armoury] " + h.displayName + ": main hand emptied (large gear, for large heroes only)."); h.expansionMainItem = ""; changed = true; }
                if (GearTooBig(h, h.expansionOffItem)) { Debug.Log("[Armoury] " + h.displayName + ": off hand emptied (large gear, for large heroes only)."); h.expansionOffItem = ""; changed = true; }
                // nothing in the off hand beside a two-handed weapon (or with an empty main hand)
                var main = ExpansionStash.Find(h.expansionMainItem);
                var mw = main != null ? main.Weapon : null;
                if (h.expansionOffItem != "" && (mw == null || mw.weaponClass == WeaponClass.TwoHand)) { h.expansionOffItem = ""; changed = true; }
            }
            if (changed) SaveSystem.Save(_save);
        }

        static bool GearKeep(string uid, HashSet<string> seen)
        {
            if (string.IsNullOrEmpty(uid)) return true;
            var item = ExpansionStash.Find(uid);
            if (item == null || item.Weapon == null || seen.Contains(uid)) return false;
            seen.Add(uid);
            return true;
        }

        // A large model (FighterCatalog: Black Knight, Clanker, the Golems, 4GTN, Monstrosity, Orc Brute...).
        bool GearHeroIsLarge(FighterData h)
        {
            var m = h != null && catalog != null ? catalog.Find(h.modelId) : null;
            return m != null && m.large;
        }

        // The piece is large gear and the hero is not large.
        bool GearTooBig(FighterData h, string uid)
        {
            if (string.IsNullOrEmpty(uid)) return false;
            var item = ExpansionStash.Find(uid);
            return item != null && item.Weapon != null && item.Weapon.RequiresLarge && !GearHeroIsLarge(h);
        }

        // "  -  Engineer's own: +25%" when the piece is this hero's archetype's own weapon (Weaponary.WeaponAffinity).
        static string GearOwnTag(WeaponDefinition w, ArchetypeDefinition arch)
        {
            if (w == null || arch == null || !w.IsOwnedBy(arch) || WeaponAffinity.Bonus <= 0f) return "";
            return "  -  " + arch.displayName + "'s own: +" + Mathf.RoundToInt(WeaponAffinity.Bonus * 100f) + "%";
        }

        // The piece's holder among the living roster (null = free).
        FighterData GearHolder(string uid)
        {
            foreach (var h in ExpRosterHeroes())
                if (h != null && (h.expansionMainItem == uid || h.expansionOffItem == uid)) return h;
            return null;
        }

        /// <summary>Fills a real hero's deployment with the Armoury pieces (called when the battle starts).</summary>
        void GearApply(ExpansionDeployment dep)
        {
            if (dep == null || dep.hero == null || dep.testHero) return;
            var main = ExpansionStash.Find(dep.hero.expansionMainItem);
            var off = ExpansionStash.Find(dep.hero.expansionOffItem);
            dep.armouryMain = main != null ? main.Weapon : null;
            dep.armouryMainQuality = main != null ? main.Quality : WeaponQuality.Normal;
            dep.armouryOff = dep.armouryMain != null && off != null ? off.Weapon : null;
            dep.armouryOffQuality = off != null ? off.Quality : WeaponQuality.Normal;
        }

        /// <summary>A short line for the deployment slot: what the hero will carry.</summary>
        string GearSummary(FighterData h)
        {
            var main = h != null ? ExpansionStash.Find(h.expansionMainItem) : null;
            var off = h != null ? ExpansionStash.Find(h.expansionOffItem) : null;
            if (main != null && main.Weapon != null)
                return main.Weapon.displayName + (off != null && off.Weapon != null ? " & " + off.Weapon.displayName : "");
            var arch = h != null && catalog != null ? catalog.ArchetypeOf(h.modelId) : null;
            if (arch != null && arch.signatureLoadout != null) return arch.signatureLoadout.displayName + " (signature)";
            return "Bare hands";
        }

        // ------------------------------------------------------------------ the screen
        void OnGearCommand(ExpansionCmd cmd, int slot, int value)
        {
            var heroes = ExpEligibleHeroes();
            FighterData hero = heroes.Count > 0 ? heroes[Mathf.Clamp(_gearHero, 0, heroes.Count - 1)] : null;
            switch (cmd)
            {
                case ExpansionCmd.Armoury:
                    if (_expTestMode) return;
                    GearSanitize();
                    _gearHero = 0;
                    _gearSlot = 0;
                    _gearPage = 0;
                    break;
                case ExpansionCmd.GearBack:
                    _gearStarterJustGiven = false;
                    _ui.HideGearPanel();
                    GearPreviewClear();      // Camp1: the hero goes back to their camp spot
                    ShowCampUi();
                    return;
                case ExpansionCmd.GearHero:
                    if (heroes.Count > 0) _gearHero = ((_gearHero + value) % heroes.Count + heroes.Count) % heroes.Count;
                    _gearSlot = 0;
                    _gearPage = 0;
                    break;
                case ExpansionCmd.GearSlot:
                    _gearSlot = Mathf.Clamp(slot, 0, 1);
                    _gearPage = 0;
                    break;
                case ExpansionCmd.GearPage:
                    _gearPage += value;
                    break;
                case ExpansionCmd.GearUnequip:
                    if (hero == null) break;
                    if (slot == 0) { hero.expansionMainItem = ""; hero.expansionOffItem = ""; _gearSlot = 0; }   // no off hand without a main hand
                    else hero.expansionOffItem = "";
                    if (_save != null) SaveSystem.Save(_save);
                    break;
                case ExpansionCmd.GearPick:
                {
                    if (hero == null) break;
                    int at = _gearPage * GameUI.GearRows + value;
                    if (at < 0 || at >= _gearChoices.Count) break;
                    var item = _gearChoices[at];
                    var w = item.Weapon;
                    if (w == null || GearHolder(item.uid) != null) break;
                    if (_gearSlot == 0)
                    {
                        hero.expansionMainItem = item.uid;
                        if (w.weaponClass == WeaponClass.TwoHand) hero.expansionOffItem = "";
                        else _gearSlot = 1;     // next: the other hand
                    }
                    else hero.expansionOffItem = item.uid;
                    _gearPage = 0;
                    if (_save != null) SaveSystem.Save(_save);
                    break;
                }
            }
            ShowGear();
        }

        void ShowGear()
        {
            var heroes = ExpEligibleHeroes();
            var v = new ExpansionGearView();
            _gearChoices.Clear();
            int stashCount = ExpansionStash.Items.Count;

            if (heroes.Count == 0)
            {
                v.heroName = "Your Expansion company is empty";
                v.heroInfo = "Promote heroes from the arena roster first.";
                v.mainLabel = "Main hand: -";
                v.offLabel = "Off hand: -";
                v.offLocked = true;
                v.murray = "\"Nobody to dress. A pity. Mannequins pay so poorly.\"";
                GearPreviewClear();
                _ui.ShowExpansionArmoury(v);
                return;
            }

            _gearHero = Mathf.Clamp(_gearHero, 0, heroes.Count - 1);
            var hero = heroes[_gearHero];
            var arch = catalog != null ? catalog.ArchetypeOf(hero.modelId) : null;
            var main = ExpansionStash.Find(hero.expansionMainItem);
            var off = ExpansionStash.Find(hero.expansionOffItem);
            var mw = main != null ? main.Weapon : null;
            bool offLocked = mw == null || mw.weaponClass == WeaponClass.TwoHand;
            if (offLocked && _gearSlot == 1) _gearSlot = 0;
            GearPreview(hero, new StashItemPair
            {
                mainUid = main != null ? main.uid : "", offUid = off != null && !offLocked ? off.uid : "",
                main = mw, off = off != null && !offLocked ? off.Weapon : null,
                mainQuality = main != null ? main.Quality : WeaponQuality.Normal, offQuality = off != null ? off.Quality : WeaponQuality.Normal,
            }, arch);   // Camp1: this hero front and centre, holding exactly this

            v.heroName = hero.displayName + "  (" + (_gearHero + 1) + " of " + heroes.Count + ")";
            v.heroInfo = "Level " + hero.level + "  " + FighterTiers.Label(hero.tier) + " " + (arch != null ? arch.displayName : hero.modelId);
            v.mainFilled = main != null;
            v.offFilled = off != null && !offLocked;
            v.mainLabel = "Main hand:  " + (main != null ? GearLabel(main) + GearOwnTag(mw, arch) : "empty");
            v.offLabel = "Off hand:  " + (mw != null && mw.weaponClass == WeaponClass.TwoHand ? "taken by the two-handed weapon"
                       : mw == null ? "choose a main-hand weapon first"
                       : off != null ? GearLabel(off) + GearOwnTag(off.Weapon, arch) : "empty");
            v.offLocked = offLocked;
            v.selectedSlot = _gearSlot;

            // the pieces that fit the chosen hand and nobody else holds
            int heldElsewhere = 0;
            foreach (var item in ExpansionStash.Items)
            {
                var w = item != null ? item.Weapon : null;
                if (w == null || !GearFits(w, _gearSlot, GearHeroIsLarge(hero))) continue;
                if (item.uid == hero.expansionMainItem || item.uid == hero.expansionOffItem) continue;
                if (GearHolder(item.uid) != null) { heldElsewhere++; continue; }
                _gearChoices.Add(item);
            }
            _gearChoices.Sort((a, b) =>
            {
                int q = b.quality.CompareTo(a.quality);
                return q != 0 ? q : string.Compare(a.Weapon.displayName, b.Weapon.displayName, System.StringComparison.Ordinal);
            });

            int pages = Mathf.Max(1, (_gearChoices.Count + GameUI.GearRows - 1) / GameUI.GearRows);
            _gearPage = Mathf.Clamp(_gearPage, 0, pages - 1);
            var rows = new List<string>();
            for (int i = _gearPage * GameUI.GearRows; i < _gearChoices.Count && rows.Count < GameUI.GearRows; i++) rows.Add(GearLabel(_gearChoices[i]) + GearOwnTag(_gearChoices[i].Weapon, arch) + ExpansionLoot.Tag(_gearChoices[i].Weapon));
            v.items = rows.ToArray();
            v.pageLabel = pages > 1 ? "Page " + (_gearPage + 1) + " of " + pages : "";
            v.canPrevPage = _gearPage > 0;
            v.canNextPage = _gearPage < pages - 1;
            v.listTitle = _gearSlot == 0 ? "Tap a piece for the main hand" : "Tap a piece for the off hand";

            if (_gearChoices.Count == 0)
                v.hint = stashCount == 0 ? "The stash is empty." : "Nothing in the stash fits this hand" + (heldElsewhere > 0 ? " (other heroes carry " + heldElsewhere + ")." : ".");
            else if (main == null)
                v.hint = arch != null && arch.signatureLoadout != null
                    ? "No gear chosen: fights with " + arch.signatureLoadout.displayName + " (signature)."
                    : "No gear chosen: fights with bare hands.";
            else if (heldElsewhere > 0)
                v.hint = heldElsewhere + (heldElsewhere == 1 ? " piece is" : " pieces are") + " carried by other heroes.";

            v.murray = _gearStarterJustGiven
                ? "\"A starter set, on the house. Do not grow used to the phrase.\""
                : stashCount == 0
                    ? "\"An empty rack. Inspiring. Do come back when you own something worth polishing.\""
                    : "\"Bring it all back in one piece. Blood is the devil to get out of the upholstery, and I bill for it.\"";
            _ui.ShowExpansionArmoury(v);
        }

        // Main hand: one- and two-handed weapons (no shields, no books). Off hand: shields, books and one-handed weapons. Never a character's
        // own weapon or boss gear; large gear only for a large hero (large heroes keep every normal piece too, as before).
        static bool GearFits(WeaponDefinition w, int slot, bool largeHero)
        {
            if (w == null || !w.IsStashItem) return false;
            if (w.RequiresLarge && !largeHero) return false;
            bool shieldOrBook = w.category == WeaponCategory.Shield || w.category == WeaponCategory.Book || w.weaponClass == WeaponClass.ShieldOnly;
            if (slot == 0) return !shieldOrBook && (w.weaponClass == WeaponClass.OneHand || w.weaponClass == WeaponClass.TwoHand);
            return shieldOrBook || (w.weaponClass == WeaponClass.OneHand && w.category != WeaponCategory.Ranged);
        }

        static string GearLabel(StashItem item)
        {
            var w = item != null ? item.Weapon : null;
            if (w == null) return "?";
            string hands = w.category == WeaponCategory.Shield || w.weaponClass == WeaponClass.ShieldOnly ? "shield"
                         : w.category == WeaponCategory.Book ? "book"
                         : w.weaponClass == WeaponClass.TwoHand ? "two-handed" : "one-handed";
            return w.displayName + "  -  " + item.Quality + "  -  " + hands;
        }
    }
}

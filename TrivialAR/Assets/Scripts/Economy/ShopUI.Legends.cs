// File: Assets/Scripts/Economy/ShopUI.Legends.cs
using System;
using System.Text;
using Fighters;
using TMPro;
using UnityEngine;
using static Economy.ShopWidgets;

namespace Economy
{
    /// <summary>
    /// The screen part of the Hall of Legends (the statues themselves are Game.HallOfLegendsStage, on the table):
    ///  - the "Hall of Legends" button on the hub, under the Inventory button,
    ///  - in the hall: Leave (top left), arrows and "Group 1 of 2" (top right) when the legends fill more than one semicircle, and a sheet
    ///    at the bottom about the package you tapped: its name, the appearances it includes, its potential (the archetype's modifiers),
    ///    its skills, and either "Unlocked", "Not for sale yet" or a Buy button with the price.
    ///  - Buy asks first, spends the gold through ExpansionCharacters.Buy and raises LegendsBought: the game puts a copy in the roster and the
    ///    hall updates its nameplate. A bought legend that has no living hero in the roster (it fell) can be hired again for the ordinary
    ///    recruit price (LegendsHireRequested; the game spends the gold). The roster rules live in the game, which answers through the
    ///    LegendsHasLivingHero, LegendsHireCost and LegendsRosterFull questions below.
    /// </summary>
    public sealed partial class ShopUI
    {
        /// <summary>The "Hall of Legends" button on the hub was tapped.</summary>
        public event Action LegendsRequested;
        /// <summary>"Leave" in the hall was tapped.</summary>
        public event Action LegendsArLeave;
        /// <summary>An arrow in the hall was tapped: -1 = the previous group, +1 = the next.</summary>
        public event Action<int> LegendsGroupStep;
        /// <summary>A package was bought from the sheet (the hall refreshes its nameplate).</summary>
        public event Action<LegendPackage> LegendsBought;
        /// <summary>"Hire" was confirmed for a bought legend with no living hero: the game charges the price and adds one to the roster.</summary>
        public event Action<LegendPackage, int> LegendsHireRequested;
        /// <summary>Buy or Hire was tapped without enough gold (nothing was spent or unlocked). Murray has something to say about it.</summary>
        public event Action<LegendPackage> LegendsInsufficientGold;
        /// <summary>Set by the game: is a hero of this package alive in the roster (active or waiting)?</summary>
        public Func<LegendPackage, bool> LegendsHasLivingHero;
        /// <summary>Set by the game: what one more hero costs right now (the recruit price).</summary>
        public Func<int> LegendsHireCost;
        /// <summary>Set by the game: is the roster full?</summary>
        public Func<bool> LegendsRosterFull;

        const float LegendsSheetW = 980f, LegendsSheetH = 300f, LegendsSheetOpenH = 660f;
        const int LegendsSkillLines = 6;
        static readonly Color LegendsGood = new Color(0.55f, 0.95f, 0.55f, 1f), LegendsBad = new Color(1f, 0.50f, 0.45f, 1f);

        ShopButton _legendsButton, _legendsLeaveButton, _legendsPrev, _legendsNext;
        RectTransform _legendsArRoot, _legendsArTop, _legendsSheet, _legendsContent;
        TMP_Text _legendsGroupLabel;
        LegendPackage _legendsSelected;

        // ------------------------------------------------------------------ the hub button (built with the launcher)
        void BuildLegendsButton()
        {
            _legendsButton = Btn(_launchRoot, "HallOfLegendsButton", "Hall of Legends", _skin.buttonNormal, _skin.buttonPressed, _skin.buttonDisabled, 0, 0, 240f, 100f, 34f,
                                 Color.white, new Color(0.35f, 0.25f, 0.12f));
            AnchorCentre(_legendsButton.image.rectTransform, 0.16f, 0.50f, new Vector2(240f, 100f));   // under Inventory (0.565), above Level Up (0.435, GameUI)
            _legendsButton.onClick = () => { if (LegendsRequested != null) LegendsRequested(); };
        }

        // Called by CloseAll and ShowPanel: the hall's screen is put away like the other windows.
        void HideLegendsPanels()
        {
            if (_legendsArRoot != null) _legendsArRoot.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ in the hall
        public void OpenLegendsAr()
        {
            if (_legendsArRoot == null) BuildLegendsAr();
            _legendsSelected = null;
            ShowPanel(Panel.LegendsAr, _legendsArRoot);
            RefreshLegendsSheet();
        }

        /// <summary>Hides the hall's screen (no LegendsArLeave event: the caller is already closing it).</summary>
        public void CloseLegendsAr()
        {
            if (_open != Panel.LegendsAr) return;
            CloseAll();
        }

        void BuildLegendsAr()
        {
            _legendsArRoot = NewRect("HallOfLegends", _panelSafe);
            Stretch(_legendsArRoot);
            _legendsArTop = NewRect("TopBar", _legendsArRoot);
            Stretch(_legendsArTop);

            _legendsLeaveButton = Btn(_legendsArTop, "Leave", "Leave", _skin.buttonNormal, _skin.buttonPressed, _skin.buttonDisabled, 0f, 0f, 250f, 100f, 44f, Color.white, new Color(0.55f, 0.12f, 0.10f));
            var lrt = _legendsLeaveButton.image.rectTransform;
            lrt.anchorMin = lrt.anchorMax = new Vector2(0f, 1f); lrt.pivot = new Vector2(0f, 1f);
            lrt.anchoredPosition = new Vector2(24f, -24f); lrt.sizeDelta = new Vector2(250f, 100f);
            _legendsLeaveButton.onClick = () => { if (LegendsArLeave != null) LegendsArLeave(); };

            // groups: < Group 1 of 2 >  (top right; hidden when everything fits in one semicircle)
            _legendsNext = TopRightButton("Next", ">", -24f);
            _legendsNext.onClick = () => { if (LegendsGroupStep != null) LegendsGroupStep(1); };
            var bar = Img(_legendsArTop, "GroupBar", _skin.goldBar, new Color(0.08f, 0.07f, 0.06f, 0.92f), true);
            var brt = bar.rectTransform;
            brt.anchorMin = brt.anchorMax = new Vector2(1f, 1f); brt.pivot = new Vector2(1f, 1f);
            brt.anchoredPosition = new Vector2(-24f - 110f, -24f); brt.sizeDelta = new Vector2(260f, 100f);
            _legendsGroupLabel = FitTxt(bar.transform, "Label", "", 38f, 20f, _skin.gold, TextAlignmentOptions.Center, FontStyles.Bold);
            Stretch(_legendsGroupLabel.rectTransform);
            _legendsPrev = TopRightButton("Previous", "<", -24f - 110f - 260f - 10f);
            _legendsPrev.onClick = () => { if (LegendsGroupStep != null) LegendsGroupStep(-1); };

            var sheetImg = Img(_legendsArRoot, "Sheet", _skin.row, new Color(0.10f, 0.09f, 0.09f, 0.94f), true);
            _legendsSheet = sheetImg.rectTransform;
            _legendsSheet.anchorMin = _legendsSheet.anchorMax = new Vector2(0.5f, 0f); _legendsSheet.pivot = new Vector2(0.5f, 0f);
            _legendsSheet.anchoredPosition = new Vector2(0f, 24f); _legendsSheet.sizeDelta = new Vector2(LegendsSheetW, LegendsSheetH);
            _legendsContent = NewRect("Content", _legendsSheet);
            Stretch(_legendsContent);

            SetLegendsGroup(0, 1);
            _legendsArRoot.gameObject.SetActive(false);
        }

        ShopButton TopRightButton(string name, string label, float right)
        {
            var b = Btn(_legendsArTop, name, label, _skin.buttonNormal, _skin.buttonPressed, _skin.buttonDisabled, 0f, 0f, 100f, 100f, 52f, Color.white, new Color(0.35f, 0.25f, 0.12f));
            var rt = b.image.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(right, -24f); rt.sizeDelta = new Vector2(100f, 100f);
            return b;
        }

        /// <summary>The hall tells the screen which group is on show (the arrows only appear when there is more than one).</summary>
        public void SetLegendsGroup(int index, int count)
        {
            if (_legendsGroupLabel == null) return;
            bool many = count > 1;
            _legendsPrev.gameObject.SetActive(many);
            _legendsNext.gameObject.SetActive(many);
            _legendsGroupLabel.transform.parent.gameObject.SetActive(many);
            _legendsGroupLabel.text = "Group " + (index + 1) + " of " + count;
        }

        /// <summary>The hall tells the screen which package is selected (null = none).</summary>
        public void SetLegendsSelection(LegendPackage package)
        {
            _legendsSelected = package;
            RefreshLegendsSheet();
        }

        void RefreshLegendsSheet()
        {
            if (_legendsContent == null) return;
            ClearChildren(_legendsContent);
            var r = _legendsContent;
            var p = _legendsSelected;

            _legendsSheet.sizeDelta = new Vector2(LegendsSheetW, LegendsSheetH);
            if (p == null)
            {
                var hint = FitTxt(r, "Hint", "Tap a statue or its pedestal", 46f, 26f, _skin.gold, TextAlignmentOptions.Center, FontStyles.Bold);
                Place(hint.rectTransform, 40f, 60f, LegendsSheetW - 80f, 70f);
                var sub = FitTxt(r, "Sub", "Each pedestal holds one legend.\nOne price unlocks every appearance on it.", 32f, 20f, _skin.mutedText, TextAlignmentOptions.Center);
                Place(sub.rectTransform, 40f, 140f, LegendsSheetW - 80f, 110f);
                return;
            }

            _legendsSheet.sizeDelta = new Vector2(LegendsSheetW, LegendsSheetOpenH);
            const float W = LegendsSheetW, colW = (W - 120f) * 0.5f, rightX = 40f + colW + 40f;

            var name = FitTxt(r, "Name", p.Name, 50f, 26f, _skin.gold, TextAlignmentOptions.Center, FontStyles.Bold);
            Place(name.rectTransform, 40f, 24f, W - 80f, 66f);

            float y = 92f;
            if (p.ModelCount > 1)
            {
                var inc = FitTxt(r, "Includes", "Includes: " + Appearances(p), 32f, 20f, Color.white, TextAlignmentOptions.Center);
                Place(inc.rectTransform, 40f, y, W - 80f, 50f);
                y += 56f;
            }
            y += 8f;

            // two columns: Potential (left) and Skills (right)
            var a = p.archetype;
            var potHead = FitTxt(r, "PotentialHead", "Potential", 36f, 22f, _skin.gold, TextAlignmentOptions.Left, FontStyles.Bold);
            Place(potHead.rectTransform, 40f, y, colW, 48f);
            var skHead = FitTxt(r, "SkillsHead", "Skills", 36f, 22f, _skin.gold, TextAlignmentOptions.Left, FontStyles.Bold);
            Place(skHead.rectTransform, rightX, y, colW, 48f);
            float top = y + 54f, line = 44f;

            float py = top;
            int shown = 0;
            if (a != null && a.modifiers != null)
                foreach (var m in a.modifiers)
                {
                    if (m.points == 0) continue;
                    var t = FitTxt(r, "Mod", ModifierName(m.kind) + "  " + (m.points > 0 ? "+" : "") + m.points, 32f, 18f,
                                   m.points > 0 ? LegendsGood : LegendsBad, TextAlignmentOptions.Left);
                    Place(t.rectTransform, 56f, py, colW - 16f, line);
                    py += line; shown++;
                }
            if (shown == 0)
            {
                var t = FitTxt(r, "Mod", a == null ? "Unknown" : "Balanced: no bonuses or penalties", 30f, 18f, _skin.mutedText, TextAlignmentOptions.Left, FontStyles.Italic);
                Place(t.rectTransform, 56f, py, colW - 16f, line);
            }

            float sy = top;
            int total = 0, listed = 0;
            if (a != null && a.skills != null)
                foreach (var sk in a.skills)
                {
                    if (sk.skill == null) continue;
                    total++;
                    if (listed >= LegendsSkillLines) continue;
                    var t = FitTxt(r, "Skill", sk.skill.displayName + (sk.innate ? "  (innate)" : ""), 32f, 18f,
                                   sk.innate ? Color.white : _skin.text, TextAlignmentOptions.Left, sk.innate ? FontStyles.Bold : FontStyles.Normal);
                    Place(t.rectTransform, rightX + 16f, sy, colW - 16f, line);
                    sy += line; listed++;
                }
            if (total == 0)
            {
                var t = FitTxt(r, "Skill", "No skills yet", 30f, 18f, _skin.mutedText, TextAlignmentOptions.Left, FontStyles.Italic);
                Place(t.rectTransform, rightX + 16f, sy, colW - 16f, line);
            }
            else if (total > listed)
            {
                var t = FitTxt(r, "Skill", "+" + (total - listed) + " more", 28f, 18f, _skin.mutedText, TextAlignmentOptions.Left, FontStyles.Italic);
                Place(t.rectTransform, rightX + 16f, sy, colW - 16f, line);
            }

            // the bottom line: unlocked, not for sale, or Buy
            const float bottomY = LegendsSheetOpenH - 130f;
            bool unlocked = ArchetypeUnlocks.IsUnlocked(p.archetypeId);
            var expansion = ExpansionCharacters.Active;
            var offer = expansion != null ? expansion.FindOffer(p.archetypeId) : null;
            if (unlocked)
            {
                bool living = LegendsHasLivingHero != null && LegendsHasLivingHero(p);
                if (living)
                {
                    var serving = FitTxt(r, "State", "Unlocked: serving in your roster", 38f, 22f, LegendsGood, TextAlignmentOptions.Center, FontStyles.Bold);
                    Place(serving.rectTransform, 40f, bottomY + 10f, W - 80f, 80f);
                    return;
                }
                int cost = LegendsHireCost != null ? Mathf.Max(0, LegendsHireCost()) : 0;
                bool full = LegendsRosterFull != null && LegendsRosterFull();
                bool canPay = Wallet.CanAfford(cost);
                var hire = Btn(r, "Hire", cost > 0 ? "Hire for " + Gold(cost) + " Gold" : "Hire (free)", _skin.buttonNormal, _skin.buttonPressed, _skin.buttonDisabled,
                               (W - 520f) * 0.5f, bottomY, 520f, 100f, 40f, Color.white, new Color(0.20f, 0.45f, 0.18f));
                hire.dimmed = full || !canPay;
                var hp = p;
                hire.onClick = () => AskHireLegend(hp);
                var why = FitTxt(r, "Have", full ? "Your roster is full" : "Unlocked. None in your roster: hire one at the recruit price", 26f, 16f,
                                 full ? LegendsBad : _skin.mutedText, TextAlignmentOptions.Center);
                Place(why.rectTransform, 40f, bottomY + 102f, W - 80f, 30f);
                return;
            }
            if (offer == null || !offer.forSale)
            {
                var state = FitTxt(r, "State", unlocked ? "Unlocked" : "Not for sale yet", 40f, 22f,
                                   unlocked ? LegendsGood : _skin.mutedText, TextAlignmentOptions.Center, unlocked ? FontStyles.Bold : FontStyles.Italic);
                Place(state.rectTransform, 40f, bottomY + 10f, W - 80f, 80f);
                return;
            }

            int price = offer.price;
            bool afford = Wallet.CanAfford(price);
            var buy = Btn(r, "Buy", "Buy for " + Gold(price) + " Gold", _skin.buttonNormal, _skin.buttonPressed, _skin.buttonDisabled,
                          (W - 520f) * 0.5f, bottomY, 520f, 100f, 40f, Color.white, new Color(0.20f, 0.45f, 0.18f));
            buy.dimmed = !afford;
            var package = p;
            buy.onClick = () => AskBuyLegend(package, price);
            var have = FitTxt(r, "Have", "You have " + Gold(Wallet.Gold) + " Gold", 26f, 16f, afford ? _skin.mutedText : LegendsBad, TextAlignmentOptions.Center);
            Place(have.rectTransform, 40f, bottomY + 102f, W - 80f, 30f);
        }

        void AskBuyLegend(LegendPackage p, int price)
        {
            if (p == null) return;
            if (LegendsRosterFull != null && LegendsRosterFull())
            {
                Toast("Your roster is full. Make room before buying a legend: they join your roster straight away.", LegendsBad);
                return;
            }
            if (!Wallet.CanAfford(price))
            {
                Toast("Not enough gold: " + p.Name + " costs " + Gold(price) + " Gold.", LegendsBad);
                if (LegendsInsufficientGold != null) LegendsInsufficientGold(p);
                return;
            }
            ShowConfirm("Unlock " + p.Name + " for " + Gold(price) + " Gold?\nThey join your roster straight away.", "Buy", () => BuyLegend(p));
        }

        void AskHireLegend(LegendPackage p)
        {
            if (p == null) return;
            if (LegendsRosterFull != null && LegendsRosterFull())
            {
                Toast("Your roster is full. There is no room for another hero.", LegendsBad);
                return;
            }
            int cost = LegendsHireCost != null ? Mathf.Max(0, LegendsHireCost()) : 0;
            if (!Wallet.CanAfford(cost))
            {
                Toast("Not enough gold: hiring costs " + Gold(cost) + " Gold.", LegendsBad);
                if (LegendsInsufficientGold != null) LegendsInsufficientGold(p);
                return;
            }
            ShowConfirm(cost > 0 ? "Hire a new " + p.Name + " for " + Gold(cost) + " Gold?" : "Hire a new " + p.Name + " for free?", "Hire", () =>
            {
                if (LegendsHireRequested != null) LegendsHireRequested(p, cost);
                if (_legendsSelected == p) RefreshLegendsSheet();
            });
        }

        /// <summary>The game changed the roster or the gold: redraw the sheet of the selected legend.</summary>
        public void RefreshLegends()
        {
            if (_open == Panel.LegendsAr) RefreshLegendsSheet();
        }

        void BuyLegend(LegendPackage p)
        {
            var expansion = ExpansionCharacters.Active;
            var result = expansion != null ? expansion.Buy(p.archetypeId) : ArchetypeUnlocks.BuyResult.Unknown;
            switch (result)
            {
                case ArchetypeUnlocks.BuyResult.Bought:
                    if (LegendsBought != null) LegendsBought(p);   // the game adds the copy to the roster and says so
                    else Toast(p.Name + " unlocked!", _skin.gold);
                    break;
                case ArchetypeUnlocks.BuyResult.AlreadyOwned:
                    Toast(p.Name + " is already unlocked.", _skin.mutedText);
                    break;
                case ArchetypeUnlocks.BuyResult.NotForSale:
                    Toast(p.Name + " is not for sale yet.", _skin.mutedText);
                    break;
                case ArchetypeUnlocks.BuyResult.NotEnoughGold:
                    Toast("Not enough gold.", LegendsBad);
                    if (LegendsInsufficientGold != null) LegendsInsufficientGold(p);
                    break;
                default:
                    Toast("That purchase could not be made.", LegendsBad);
                    break;
            }
            if (_legendsSelected == p) RefreshLegendsSheet();
        }

        static string ModifierName(ArchetypeModifierKind kind)
        {
            switch (kind)
            {
                case ArchetypeModifierKind.AttackSpeed: return "Attack speed";
                case ArchetypeModifierKind.Movement: return "Movement speed";
                default: return kind.ToString();
            }
        }

        static string Appearances(LegendPackage p)
        {
            var sb = new StringBuilder();
            foreach (var m in p.models)
            {
                if (m == null || m.prefab == null) continue;
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(string.IsNullOrEmpty(m.label) ? m.modelId : m.label);
            }
            return sb.ToString();
        }

        /// <summary>True when a screen point is on Leave, the group arrows, the sheet or an open question (so the hall must not take it as a tap).</summary>
        public bool IsPointerOverLegendsHud(Vector2 screenPos)
        {
            if (_open != Panel.LegendsAr) return false;
            if (_dialogRoot != null) return true;
            if (Over(_legendsSheet, screenPos)) return true;
            if (_legendsLeaveButton != null && Over(_legendsLeaveButton.image.rectTransform, screenPos)) return true;
            if (_legendsPrev != null && _legendsPrev.gameObject.activeSelf && Over(_legendsPrev.image.rectTransform, screenPos)) return true;
            if (_legendsNext != null && _legendsNext.gameObject.activeSelf && Over(_legendsNext.image.rectTransform, screenPos)) return true;
            if (_legendsGroupLabel != null && _legendsGroupLabel.transform.parent.gameObject.activeSelf &&
                Over((RectTransform)_legendsGroupLabel.transform.parent, screenPos)) return true;
            return false;
        }

        static bool Over(RectTransform rt, Vector2 screenPos)
        {
            return rt != null && RectTransformUtility.RectangleContainsScreenPoint(rt, screenPos, null);
        }
    }
}

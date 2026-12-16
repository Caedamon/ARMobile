// File: Assets/Scripts/Economy/ShopUI.Ar.cs
using System;
using Fighters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Economy.ShopWidgets;

namespace Economy
{
    /// <summary>
    /// The on-screen part of the AR shop. The shop itself is the stall on the table (ArShopStage); this is only what must stay readable:
    /// a Leave button and the Gold at the top, and a sheet at the bottom about the scroll you tapped (name, text, quality, price, Buy).
    /// Nothing here is a full-screen window: the stall stays visible behind it.
    /// </summary>
    public sealed partial class ShopUI
    {
        /// <summary>"Leave" was tapped.</summary>
        public event Action ArLeave;
        /// <summary>A quality chip of the sheet was tapped (the stall then selects that scroll).</summary>
        public event Action<ItemQuality> ArQualityChosen;
        /// <summary>Buy was tapped. Raised after the attempt, bought or not (the shopkeeper reacts to both).</summary>
        public event Action<PurchaseResult, ShopItemDefinition, ItemQuality> ArPurchased;
        /// <summary>Murray has something to say (reading a book, ascending ...): the stall's shopkeeper says it in his bubble.</summary>
        public event Action<string> ArMurraySays;
        /// <summary>What is for sale changed during the visit (the hero ascended, so their next ascension scroll is another one): the stall restocks.</summary>
        public event Action ArStockChanged;

        const float ArSheetW = 980f, ArSheetH = 640f;

        RectTransform _arSheet, _arContent, _arTopBar;
        ShopButton _arLeaveButton;
        TMP_Text _arGold, _arMessage;
        ShopItemDefinition _arItem;
        ItemQuality _arQuality;

        // ------------------------------------------------------------------ open / close
        public void OpenAr()
        {
            if (_arRoot == null) BuildAr();
            _arItem = null;
            ShowPanel(Panel.Ar, _arRoot);
            RefreshArSheet();
            SetArMessage("", _skin.text);
        }

        /// <summary>Hides the AR shop screen (no ArLeave event: the caller is already closing the shop).</summary>
        public void CloseAr()
        {
            if (_open != Panel.Ar) return;
            CloseAll();
        }

        void BuildAr()
        {
            _arRoot = NewRect("ArShop", _panelSafe);
            Stretch(_arRoot);

            // top bar: Leave on the left, Gold on the right
            _arTopBar = NewRect("TopBar", _arRoot);
            Stretch(_arTopBar);

            _arLeaveButton = Btn(_arTopBar, "Leave", "Leave", _skin.buttonNormal, _skin.buttonPressed, _skin.buttonDisabled, 0f, 0f, 250f, 100f, 44f, Color.white, new Color(0.55f, 0.12f, 0.10f));
            var lrt = _arLeaveButton.image.rectTransform;
            lrt.anchorMin = lrt.anchorMax = new Vector2(0f, 1f); lrt.pivot = new Vector2(0f, 1f);
            lrt.anchoredPosition = new Vector2(24f, -24f); lrt.sizeDelta = new Vector2(250f, 100f);
            _arLeaveButton.onClick = () => { if (ArLeave != null) ArLeave(); };

            var bar = Img(_arTopBar, "GoldBar", _skin.goldBar, new Color(0.08f, 0.07f, 0.06f, 0.92f), true);
            var brt = bar.rectTransform;
            brt.anchorMin = brt.anchorMax = new Vector2(1f, 1f); brt.pivot = new Vector2(1f, 1f);
            brt.anchoredPosition = new Vector2(-24f, -32f); brt.sizeDelta = new Vector2(400f, 72f);
            var coin = Img(bar.transform, "Coin", _skin.coin, _skin.gold, false);
            Place(coin.rectTransform, 18f, 14f, 36f, 44f);
            _arGold = FitTxt(bar.transform, "Gold", Gold(Wallet.Gold), 40f, 22f, _skin.gold, TextAlignmentOptions.Right, FontStyles.Bold);
            Place(_arGold.rectTransform, 64f, 8f, 324f, 56f);

            // bottom sheet
            var sheetImg = Img(_arRoot, "Sheet", _skin.row, new Color(0.10f, 0.09f, 0.09f, 0.94f), true);
            _arSheet = sheetImg.rectTransform;
            _arSheet.anchorMin = _arSheet.anchorMax = new Vector2(0.5f, 0f); _arSheet.pivot = new Vector2(0.5f, 0f);
            _arSheet.anchoredPosition = new Vector2(0f, 24f); _arSheet.sizeDelta = new Vector2(ArSheetW, ArSheetH);
            _arContent = NewRect("Content", _arSheet);
            Stretch(_arContent);

            _arRoot.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ the sheet
        /// <summary>The stall tells the screen which scroll is selected (null = none).</summary>
        public void SetArSelection(ShopItemDefinition item, ItemQuality quality)
        {
            _arItem = item; _arQuality = quality;
            if (_arRoot == null) return;
            SetArMessage("", _skin.text);
            RefreshArSheet();
        }

        void SetArMessage(string text, Color c)
        {
            if (_arMessage == null) return;
            _arMessage.text = text; _arMessage.color = c;
        }

        void RefreshArSheet()
        {
            if (_arContent == null) return;
            ClearChildren(_arContent);
            var r = _arContent;

            _arMessage = FitTxt(r, "Message", _arMessage != null ? _arMessage.text : "", 34f, 20f, _skin.text, TextAlignmentOptions.Center);
            Place(_arMessage.rectTransform, 24f, ArSheetH - 84f, ArSheetW - 48f, 64f);

            if (_arItem == null)
            {
                var hint = FitTxt(r, "Hint", "Tap a scroll or book on the shelf", 46f, 26f, _skin.gold, TextAlignmentOptions.Center, FontStyles.Bold);
                Place(hint.rectTransform, 40f, 150f, ArSheetW - 80f, 70f);
                var sub = FitTxt(r, "Sub", "Magical and Legendary items glow.\nThe shopkeeper will tell you what he thinks.", 32f, 20f, _skin.mutedText, TextAlignmentOptions.Center);
                Place(sub.rectTransform, 40f, 240f, ArSheetW - 80f, 130f);
                RefreshGoldTexts();
                return;
            }

            var item = _arItem; var q = _arQuality;
            if (item.PaidInGems) { AddArAscension(r, item); RefreshGoldTexts(); return; }
            var qc = ItemQualities.Colour(q);
            int price = item.Price(q);
            var check = ShopService.CanBuy(item, q);

            AddSlot(r, item, qc, 24f, 24f, 160f);

            var name = FitTxt(r, "Name", item.FullName(q), 42f, 24f, qc, TextAlignmentOptions.Left, FontStyles.Bold);
            Place(name.rectTransform, 204f, 18f, 470f, 56f);

            int have = Inventory.Count(item);
            var owned = FitTxt(r, "Owned", have > 0 ? "You own " + have : "", 26f, 18f, _skin.mutedText, TextAlignmentOptions.Left);
            Place(owned.rectTransform, 204f, 74f, 470f, 34f);

            var lore = FitTxt(r, "Lore", item.LoreText, 26f, 18f, _skin.mutedText, TextAlignmentOptions.TopLeft, FontStyles.Italic);
            lore.textWrappingMode = TextWrappingModes.Normal;
            Place(lore.rectTransform, 204f, 108f, 470f, 94f);

            var desc = FitTxt(r, "Desc", string.IsNullOrEmpty(item.Describe(q)) ? "" : "Effect: " + item.Describe(q), 29f, 20f, _skin.text, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            desc.textWrappingMode = TextWrappingModes.Normal;
            Place(desc.rectTransform, 24f, 206f, 640f, 88f);

            // quality chips (only items that come in more than one quality)
            if (item.OfferedCount > 1)
            {
                float cx = 24f;
                for (int i = 0; i < 3; i++)
                {
                    var iq = (ItemQuality)i;
                    if (!item.Offers(iq)) continue;
                    bool on = iq == q;
                    var chip = Btn(r, "Chip" + i, ItemQualities.Label(iq), on && _skin.tabSelected != null ? _skin.tabSelected : _skin.tabNormal, _skin.tabSelected, null,
                                   cx, 304f, 190f, 76f, 30f, ItemQualities.Colour(iq), on ? new Color(0.45f, 0.36f, 0.16f) : new Color(0.25f, 0.22f, 0.20f));
                    if (chip.label != null) chip.label.fontStyle = on ? FontStyles.Bold : FontStyles.Normal;
                    var chosen = iq;
                    chip.onClick = () => { if (ArQualityChosen != null) ArQualityChosen(chosen); };
                    cx += 200f;
                }
            }

            // a book you own can be read right here (the stall is where an AR player does their shopping)
            if (TomeEffects.IsReadable(item) && Inventory.Count(item, q) > 0)
            {
                string why;
                bool can = TomeEffects.CanRead(FighterSession.PlayerFighter, item, out why);
                var read = Btn(r, "Read", "Read  (" + Inventory.Count(item, q) + ")", _skin.buttonNormal, _skin.buttonPressed, _skin.buttonDisabled,
                               24f, 304f, 330f, 84f, 42f, Color.white, new Color(0.55f, 0.12f, 0.10f));
                read.dimmed = !can;
                read.Apply();
                var ri = item; var rq = q;
                read.onClick = () => TryRead(ri, rq);
            }

            // price and Buy
            var coin = Img(r, "Coin", _skin.coin, _skin.gold, false);
            Place(coin.rectTransform, 700f, 42f, 34f, 42f);
            var pt = FitTxt(r, "Price", Gold(price), 40f, 22f, check == PurchaseResult.NotEnoughGold ? _skin.bad : _skin.gold, TextAlignmentOptions.Left, FontStyles.Bold);
            Place(pt.rectTransform, 744f, 36f, 210f, 54f);

            var buy = Btn(r, "Buy", check == PurchaseResult.StackFull ? "Full" : "Buy", _skin.buttonNormal, _skin.buttonPressed, _skin.buttonDisabled,
                          680f, 130f, 276f, 100f, 46f, Color.white, new Color(0.55f, 0.12f, 0.10f));
            buy.dimmed = check != PurchaseResult.Ok;
            buy.Apply();
            buy.onClick = TryBuyAr;

            RefreshGoldTexts();
        }

        // The sheet for the hero's ascension scroll: the same facts and the same Ascend as the Ascension tab of the 2D shop (TryAscend there).
        void AddArAscension(RectTransform r, ShopItemDefinition item)
        {
            var hero = FighterSession.PlayerFighter;
            if (hero == null) return;
            var next = (FighterTier)Mathf.Min((int)hero.tier + 1, (int)Ascension.Top);
            var tint = FighterTiers.Tint(next);
            int cost = Ascension.Cost(item);
            string why;
            bool can = Ascension.CanAscend(hero, item, out why);
            bool poor = !GemWallet.CanAfford(cost);
            var gemColour = BossDifficulties.Colour(BossDifficulty.Normal);

            AddSlot(r, item, tint, 24f, 24f, 160f);

            var name = FitTxt(r, "Name", item.displayName, 42f, 24f, tint, TextAlignmentOptions.Left, FontStyles.Bold);
            Place(name.rectTransform, 204f, 18f, 470f, 56f);

            var who = FitTxt(r, "For", "For " + hero.displayName + " (" + FighterTiers.Label(hero.tier) + ").  You have " + GemWallet.Gems + (GemWallet.Gems == 1 ? " Gem." : " Gems."),
                             26f, 18f, _skin.mutedText, TextAlignmentOptions.Left);
            Place(who.rectTransform, 204f, 74f, 470f, 34f);

            var lore = FitTxt(r, "Lore", item.LoreText, 26f, 18f, _skin.mutedText, TextAlignmentOptions.TopLeft, FontStyles.Italic);
            lore.textWrappingMode = TextWrappingModes.Normal;
            Place(lore.rectTransform, 204f, 108f, 470f, 94f);

            var desc = FitTxt(r, "Desc", "Effect: " + Ascension.Preview(hero).Replace("\n", ".  "), 29f, 20f, _skin.text, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            desc.textWrappingMode = TextWrappingModes.Normal;
            Place(desc.rectTransform, 24f, 206f, 640f, 88f);

            var gem = Img(r, "Gem", _skin.gemSmall, gemColour, false);
            gem.preserveAspect = true;
            Place(gem.rectTransform, 696f, 40f, 40f, 46f);
            var pt = FitTxt(r, "Price", cost + (cost == 1 ? " Gem" : " Gems"), 40f, 22f, poor ? _skin.bad : gemColour, TextAlignmentOptions.Left, FontStyles.Bold);
            Place(pt.rectTransform, 744f, 36f, 210f, 54f);

            var buy = Btn(r, "Ascend", "Ascend", _skin.buttonNormal, _skin.buttonPressed, _skin.buttonDisabled,
                          680f, 130f, 276f, 100f, 46f, Color.white, new Color(0.55f, 0.12f, 0.10f));
            buy.dimmed = !can;
            buy.Apply();
            var ai = item;
            buy.onClick = () => TryAscend(ai);
        }

        // ------------------------------------------------------------------ buying
        void TryBuyAr()
        {
            if (_arItem == null) { SetArMessage("Tap a scroll or book first.", _skin.mutedText); return; }
            if (_arItem.PaidInGems) { TryAscend(_arItem); return; }
            var item = _arItem; var q = _arQuality;
            var check = ShopService.CanBuy(item, q);
            if (check != PurchaseResult.Ok)
            {
                SetArMessage(ShopService.Describe(check, item, q), _skin.bad);
                if (ArPurchased != null) ArPurchased(check, item, q);
                return;
            }
            int price = item.Price(q);
            int limit = ShopConfig.Current.confirmAbovePrice;
            if (limit > 0 && price >= limit)
                ShowConfirm("Buy " + item.FullName(q) + " for " + Gold(price) + " Gold?", "Buy", () => DoBuyAr(item, q));
            else
                DoBuyAr(item, q);
        }

        void DoBuyAr(ShopItemDefinition item, ItemQuality q)
        {
            var result = ShopService.Purchase(item, q);
            RefreshArSheet();
            SetArMessage(ShopService.Describe(result, item, q), result == PurchaseResult.Ok ? _skin.good : _skin.bad);
            if (ArPurchased != null) ArPurchased(result, item, q);
        }

        /// <summary>True when a screen point is on the Leave button, the Gold bar, the sheet or an open question (so the stall must not treat it as a tap on the shelf).</summary>
        public bool IsPointerOverArHud(Vector2 screenPos)
        {
            if (_open != Panel.Ar) return false;
            if (_dialogRoot != null) return true;
            if (_arSheet != null && RectTransformUtility.RectangleContainsScreenPoint(_arSheet, screenPos, null)) return true;
            if (_arLeaveButton != null && RectTransformUtility.RectangleContainsScreenPoint(_arLeaveButton.image.rectTransform, screenPos, null)) return true;
            if (_arTopBar != null)
            {
                var gold = _arTopBar.Find("GoldBar") as RectTransform;
                if (gold != null && RectTransformUtility.RectangleContainsScreenPoint(gold, screenPos, null)) return true;
            }
            return false;
        }
    }
}

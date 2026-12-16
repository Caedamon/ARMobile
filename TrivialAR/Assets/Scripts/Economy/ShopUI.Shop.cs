// File: Assets/Scripts/Economy/ShopUI.Shop.cs
using System.Collections.Generic;
using Fighters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Economy.ShopWidgets;

namespace Economy
{
    /// <summary>The shop window: a Scrolls tab and a Books tab (what is for sale, for Gold), an Ascension tab (the active hero's next quality step, for Gems)
    /// and an Owned tab (what you carry; books are read from there).</summary>
    public sealed partial class ShopUI
    {
        const float ShopFrameH = 1840f;
        const float ShopRowH = 430f, OwnedRowH = 260f, RowGap = 14f;

        /// <summary>A book was read: the hero's numbers changed. The GameController saves the hero.</summary>
        public event System.Action HeroChanged;

        TMP_Text _shopGold, _shopMessage;
        Image _shopCoin;                                                 // the coin in the top bar; a Gem on the Ascension tab
        ShopButton _tabScrolls, _tabBooks, _tabOwned, _tabAscension;
        ListView _shopList;
        int _tab;                                                        // 0 = scrolls for sale, 1 = books for sale, 2 = owned, 3 = ascension (Gems)
        readonly System.Random _ascRng = new System.Random();
        int _ascLastComment = -1;
        readonly Dictionary<string, ItemQuality> _chosen = new Dictionary<string, ItemQuality>();   // the quality picked per item on the shop tab

        // ------------------------------------------------------------------ open / close
        public void OpenShop()
        {
            if (_shopRoot == null) BuildShop();
            _tab = 0;
            _list = _shopList;
            _list.ScrollTo(0f);
            ShowPanel(Panel.Shop, _shopRoot);
            SetTab(0);
            SetShopMessage("", _skin.text);
            StartMurrayVisit();
        }

        void CloseShop()
        {
            CloseAll();
            MurrayGoodbye();
            if (ShopClosed != null) ShopClosed();
        }

        void BuildShop()
        {
            var frame = BuildFrame("ShopWindow", Game.MerchantDialogue.Current.merchantName, ShopFrameH, CloseShop, out _shopRoot);

            // four tabs in the room the three used to have (Ascension sits before Owned; its index is 3 so the others keep theirs)
            _tabScrolls = Btn(frame, "TabScrolls", "Scrolls", _skin.tabNormal, _skin.tabSelected, null, InnerX, InnerTop + 8f, 124f, 72f, 34f, _skin.text, new Color(0.25f, 0.22f, 0.20f));
            _tabScrolls.onClick = () => SetTab(0);
            _tabBooks = Btn(frame, "TabBooks", "Books", _skin.tabNormal, _skin.tabSelected, null, InnerX + 130f, InnerTop + 8f, 124f, 72f, 34f, _skin.text, new Color(0.25f, 0.22f, 0.20f));
            _tabBooks.onClick = () => SetTab(1);
            _tabAscension = Btn(frame, "TabAscension", "Ascension", _skin.tabNormal, _skin.tabSelected, null, InnerX + 260f, InnerTop + 8f, 124f, 72f, 34f, _skin.text, new Color(0.25f, 0.22f, 0.20f));
            _tabAscension.onClick = () => SetTab(3);
            _tabOwned = Btn(frame, "TabOwned", "Owned", _skin.tabNormal, _skin.tabSelected, null, InnerX + 390f, InnerTop + 8f, 124f, 72f, 34f, _skin.text, new Color(0.25f, 0.22f, 0.20f));
            _tabOwned.onClick = () => SetTab(2);

            var bar = Img(frame, "GoldBar", _skin.goldBar, new Color(0.08f, 0.07f, 0.06f, 0.95f), false);
            Place(bar.rectTransform, InnerX + InnerW - 340f, InnerTop + 8f, 340f, 72f);
            var coin = Img(bar.transform, "Coin", _skin.coin, _skin.gold, false);
            Place(coin.rectTransform, 16f, 14f, 36f, 44f);
            _shopCoin = coin;
            _shopGold = FitTxt(bar.transform, "Gold", Gold(Wallet.Gold), 40f, 22f, _skin.gold, TextAlignmentOptions.Right, FontStyles.Bold);
            Place(_shopGold.rectTransform, 58f, 8f, 270f, 56f);

            BuildMurrayStrip(frame, InnerTop + 96f);
            float listTop = InnerTop + 96f + MurrayStripH;
            _shopList = BuildList(frame, InnerX, listTop, InnerW, ShopFrameH - listTop - 132f);

            _shopMessage = FitTxt(frame, "Message", "", 36f, 24f, _skin.text, TextAlignmentOptions.Center);
            Place(_shopMessage.rectTransform, InnerX, ShopFrameH - 124f, InnerW, 70f);

            _shopRoot.gameObject.SetActive(false);
        }

        void SetShopMessage(string text, Color c)
        {
            if (_shopMessage == null) return;
            _shopMessage.text = text; _shopMessage.color = c;
        }

        void SetTab(int tab)
        {
            if (_tab != tab) _list.ScrollTo(0f);
            _tab = tab;
            MarkTab(_tabScrolls, tab == 0);
            MarkTab(_tabBooks, tab == 1);
            MarkTab(_tabOwned, tab == 2);
            MarkTab(_tabAscension, tab == 3);
            ApplyShopCurrency();
            RefreshShop();
        }

        /// <summary>The top bar shows the Gems on the Ascension tab (what is paid there), the Gold everywhere else.</summary>
        bool ShopShowsGems { get { return _tab == 3; } }

        void ApplyShopCurrency()
        {
            if (_shopCoin == null || _shopGold == null) return;
            bool gems = ShopShowsGems;
            var gemColour = BossDifficulties.Colour(BossDifficulty.Normal);
            var s = gems ? _skin.gemSmall : _skin.coin;
            _shopCoin.sprite = s;
            _shopCoin.color = s != null ? Color.white : (gems ? gemColour : _skin.gold);
            _shopCoin.type = s != null && s.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            _shopCoin.preserveAspect = gems;
            _shopGold.color = gems ? gemColour : _skin.gold;
            RefreshGoldTexts();
        }

        void MarkTab(ShopButton b, bool selected)
        {
            b.normal = selected && _skin.tabSelected != null ? _skin.tabSelected : _skin.tabNormal;
            b.fallbackColour = selected ? new Color(0.45f, 0.36f, 0.16f) : new Color(0.25f, 0.22f, 0.20f);
            if (b.label != null) b.label.color = selected ? _skin.gold : _skin.text;
            b.Apply();
        }

        // ------------------------------------------------------------------ the list
        ItemQuality ChosenQuality(ShopItemDefinition item)
        {
            ItemQuality q;
            if (_chosen.TryGetValue(item.Id, out q) && item.Offers(q)) return q;
            return item.FirstOffered;
        }

        void RefreshShop()
        {
            if (_shopRoot == null || _shopList == null) return;
            float keep = _shopList.offset;
            ClearChildren(_shopList.content);
            float y = RowGap;

            if (_tab == 0 || _tab == 1)
            {
                var items = ShopStock.GoldItems(_tab == 1);                  // the same list the AR stall stocks (ShopStock)
                if (items.Count == 0)
                    y = AddListNote(_tab == 0 ? "Nothing is for sale yet.\n(Run Tools > Kaiju > Shop > Set Up Shop.)"
                                              : "No books for sale yet.\n(Run Tools > Kaiju > Shop > Set Up Tomes.)", y);
                foreach (var it in items) y = AddShopRow(it, y);
            }
            else if (_tab == 3)
            {
                y = AddAscensionRows(y);
            }
            else
            {
                var owned = Inventory.All();
                if (owned.Count == 0) y = AddListNote("You do not own anything yet.\nScrolls and books you buy appear here.", y);
                foreach (var o in owned) y = AddOwnedRow(o, y);
            }

            _shopList.SetContentHeight(y);
            _shopList.ScrollTo(keep);
            RefreshGoldTexts();
        }

        float AddListNote(string text, float y)
        {
            var t = Txt(_shopList.content, "Note", text, 40f, _skin.mutedText, TextAlignmentOptions.Center);
            Place(t.rectTransform, 20f, y + 60f, InnerW - 40f, 200f);
            return y + 300f;
        }

        void AddSlot(RectTransform parent, ShopItemDefinition item, Color tint, float x, float y, float size)
        {
            var slot = Img(parent, "Slot", _skin.slot, new Color(0.08f, 0.08f, 0.08f, 1f), false);
            Place(slot.rectTransform, x, y, size, size);
            if (_skin.slot != null) slot.color = Color.Lerp(Color.white, tint, 0.9f);
            var icon = Img(slot.transform, "Icon", item.icon, new Color(0.5f, 0.5f, 0.5f, 0.4f), false);
            Place(icon.rectTransform, size * 0.12f, size * 0.12f, size * 0.76f, size * 0.76f);
            icon.preserveAspect = true;
        }

        float AddShopRow(ShopItemDefinition item, float y)
        {
            var q = ChosenQuality(item);
            var qc = ItemQualities.Colour(q);
            int price = item.Price(q);
            var check = ShopService.CanBuy(item, q);

            var row = Img(_shopList.content, "Row_" + item.Id, _skin.row, new Color(0.16f, 0.15f, 0.15f, 1f), false);
            Place(row.rectTransform, 6f, y, InnerW - 12f, ShopRowH);
            var r = row.rectTransform;

            // the whole upper part of the row is a tap area: tapping it asks Murray what he thinks of the item (the quality chips and Buy lie on top of it)
            var pick = Btn(r, "Pick", null, null, null, null, 0f, 0f, InnerW - 12f, ShopRowH - 100f, 20f, Color.white, Color.clear);
            pick.invisible = true; pick.Apply(); pick.clipTo = _shopList.viewport;
            { var pi = item; var pq = q; pick.onClick = () => { if (_talk != null) MurraySay(_talk.Browse(pi, pq)); }; }

            AddSlot(r, item, qc, 20f, 20f, 150f);

            var name = FitTxt(r, "Name", item.displayName, 44f, 26f, qc, TextAlignmentOptions.Left, FontStyles.Bold);
            Place(name.rectTransform, 190f, 12f, 450f, 56f);

            int have = Inventory.Count(item);
            var owned = FitTxt(r, "Owned", have > 0 ? "You own " + have : "", 28f, 20f, _skin.mutedText, TextAlignmentOptions.Left);
            Place(owned.rectTransform, 190f, 68f, 450f, 34f);

            // lore and effect run the full width of the row (the price sits at the top right, the buttons at the bottom)
            var lore = FitTxt(r, "Lore", item.LoreText, 28f, 20f, _skin.mutedText, TextAlignmentOptions.TopLeft, FontStyles.Italic);
            lore.textWrappingMode = TextWrappingModes.Normal;
            Place(lore.rectTransform, 190f, 106f, 650f, 126f);

            var desc = FitTxt(r, "Desc", string.IsNullOrEmpty(item.Describe(q)) ? "" : "Effect: " + item.Describe(q), 30f, 22f, _skin.text, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            desc.textWrappingMode = TextWrappingModes.Normal;
            Place(desc.rectTransform, 190f, 238f, 650f, 84f);

            // quality buttons (only items that have more than one quality)
            if (item.OfferedCount > 1)
            {
                float cx = 190f;
                for (int i = 0; i < 3; i++)
                {
                    var iq = (ItemQuality)i;
                    if (!item.Offers(iq)) continue;
                    bool on = iq == q;
                    var chip = Btn(r, "Chip" + i, ItemQualities.Label(iq), on && _skin.tabSelected != null ? _skin.tabSelected : _skin.tabNormal, _skin.tabSelected, null,
                                   cx, 340f, 142f, 72f, 30f, ItemQualities.Colour(iq), on ? new Color(0.45f, 0.36f, 0.16f) : new Color(0.25f, 0.22f, 0.20f));
                    chip.clipTo = _shopList.viewport;
                    if (chip.label != null) chip.label.fontStyle = on ? TMPro.FontStyles.Bold : TMPro.FontStyles.Normal;
                    string id = item.Id; var chosenQ = iq;
                    var chipItem = item;
                    chip.onClick = () => { _chosen[id] = chosenQ; RefreshShop(); if (_talk != null) MurraySay(_talk.Browse(chipItem, chosenQ)); };
                    cx += 150f;
                }
            }

            // price (top right) and buy button (bottom right)
            var coin = Img(r, "Coin", _skin.coin, _skin.gold, false);
            Place(coin.rectTransform, 656f, 20f, 34f, 42f);
            var pt = FitTxt(r, "Price", Gold(price), 38f, 22f, check == PurchaseResult.NotEnoughGold ? _skin.bad : _skin.gold, TextAlignmentOptions.Left, FontStyles.Bold);
            Place(pt.rectTransform, 698f, 14f, 140f, 54f);

            var buy = Btn(r, "Buy", check == PurchaseResult.StackFull ? "Full" : "Buy", _skin.buttonNormal, _skin.buttonPressed, _skin.buttonDisabled,
                          650f, 332f, 190f, 84f, 44f, Color.white, new Color(0.55f, 0.12f, 0.10f));
            buy.clipTo = _shopList.viewport;
            buy.dimmed = check != PurchaseResult.Ok;
            buy.Apply();
            buy.onClick = () => TryBuy(item);

            return y + ShopRowH + RowGap;
        }

        float AddOwnedRow(Inventory.Owned o, float y)
        {
            var qc = ItemQualities.Colour(o.quality);
            var row = Img(_shopList.content, "Owned_" + o.item.Id + "_" + (int)o.quality, _skin.row, new Color(0.16f, 0.15f, 0.15f, 1f), false);
            Place(row.rectTransform, 6f, y, InnerW - 12f, OwnedRowH);
            var r = row.rectTransform;

            AddSlot(r, o.item, qc, 20f, 55f, 150f);

            var name = FitTxt(r, "Name", o.item.FullName(o.quality), 42f, 24f, qc, TextAlignmentOptions.Left, FontStyles.Bold);
            Place(name.rectTransform, 190f, 12f, 460f, 54f);
            var desc = FitTxt(r, "Desc", o.item.Describe(o.quality), 28f, 20f, _skin.text, TextAlignmentOptions.TopLeft);
            desc.textWrappingMode = TextWrappingModes.Normal;
            Place(desc.rectTransform, 190f, 68f, 650f, 98f);

            bool readable = TomeEffects.IsReadable(o.item);
            string how = readable ? "Read it to use it on your hero." :
                         o.item.use == ItemUse.OnFallenHero ? "Use it when you choose a new fighter." :
                         o.item.use == ItemUse.BeforeEncounter ? "Pick it before a fight." : "";
            var note = FitTxt(r, "How", how, 26f, 18f, _skin.mutedText, TextAlignmentOptions.Left, FontStyles.Italic);
            note.textWrappingMode = TextWrappingModes.Normal;
            Place(note.rectTransform, 190f, 176f, readable ? 440f : 650f, 70f);

            var count = FitTxt(r, "Count", "x" + o.count, 60f, 32f, _skin.gold, TextAlignmentOptions.Right, FontStyles.Bold);
            Place(count.rectTransform, 700f, 6f, 140f, 70f);

            if (readable)
            {
                string why;
                bool can = TomeEffects.CanRead(FighterSession.PlayerFighter, o.item, out why);
                var read = Btn(r, "Read", "Read", _skin.buttonNormal, _skin.buttonPressed, _skin.buttonDisabled,
                               650f, 166f, 190f, 80f, 42f, Color.white, new Color(0.55f, 0.12f, 0.10f));
                read.clipTo = _shopList.viewport;
                read.dimmed = !can;
                read.Apply();
                var ri = o.item; var rq = o.quality;
                read.onClick = () => TryRead(ri, rq);
            }
            return y + OwnedRowH + RowGap;
        }

        // ------------------------------------------------------------------ buying
        void TryBuy(ShopItemDefinition item)
        {
            var q = ChosenQuality(item);
            var check = ShopService.CanBuy(item, q);
            if (check != PurchaseResult.Ok)
            {
                SetShopMessage(ShopService.Describe(check, item, q), _skin.bad);
                if (_talk != null) MurraySay(_talk.Purchase(check, item, q));
                return;
            }
            int price = item.Price(q);
            int limit = ShopConfig.Current.confirmAbovePrice;
            if (limit > 0 && price >= limit)
                ShowConfirm("Buy " + item.FullName(q) + " for " + Gold(price) + " Gold?", "Buy", () => DoBuy(item, q));
            else
                DoBuy(item, q);
        }

        void DoBuy(ShopItemDefinition item, ItemQuality q)
        {
            var result = ShopService.Purchase(item, q);
            SetShopMessage(ShopService.Describe(result, item, q), result == PurchaseResult.Ok ? _skin.good : _skin.bad);
            if (_talk != null) MurraySay(_talk.Purchase(result, item, q));
            RefreshShop();
        }

        // ------------------------------------------------------------------ ascension (Gems): the active hero's next quality step only
        static readonly string[] AscendLines =
        {
            "Splendid. They are marginally less disappointing already.",
            "Quality, purchased. The most honest kind there is.",
            "Do try to keep this one alive. Ascension is not refundable."
        };

        static readonly string[] NoGemLines =
        {
            "Gems, my friend. Not promises. Go and defeat something large.",
            "I do not accept Gold for this. Gold is for people who have not yet earned anything."
        };

        float AddAscensionRows(float y)
        {
            var hero = FighterSession.PlayerFighter;
            if (hero == null) return AddListNote("You need a hero first.\nRecruit one, then come back with Gems.", y);

            var item = ShopStock.GemItemFor(hero);                         // the same scroll the AR stall puts on its shelf
            if (item != null) y = AddAscensionRow(hero, item, y);
            else if (hero.tier >= Ascension.Top)
                y = AddListNote(hero.displayName + " is already " + FighterTiers.Label(hero.tier) + ".\nAnything higher is not for sale. Yet.", y);
            else
                y = AddListNote("No ascension scrolls for sale yet.\n(Run Tools > Kaiju > Shop > Set Up Ascension Scrolls.)", y);

            // where this hero started, and what has been spent on them
            int n = hero.AscensionCount;
            string story = "Born " + FighterTiers.Label(hero.OriginalTier) + ".  " +
                           (n == 0 ? "Not yet ascended." : "Ascended " + (n == 1 ? "once" : n + " times") + ", " + hero.gemsInvested + (hero.gemsInvested == 1 ? " Gem" : " Gems") + " invested.") +
                           "\nGems are won by defeating bosses, and buy nothing but quality.";
            var t = FitTxt(_shopList.content, "AscensionStory", story, 32f, 22f, _skin.mutedText, TextAlignmentOptions.Center, FontStyles.Italic);
            t.textWrappingMode = TextWrappingModes.Normal;
            Place(t.rectTransform, 20f, y + 20f, InnerW - 40f, 130f);
            return y + 170f;
        }

        float AddAscensionRow(FighterData hero, ShopItemDefinition item, float y)
        {
            var next = (FighterTier)((int)hero.tier + 1);
            var tint = FighterTiers.Tint(next);
            int cost = Ascension.Cost(item);
            string why;
            bool can = Ascension.CanAscend(hero, item, out why);
            bool poor = !GemWallet.CanAfford(cost);

            var row = Img(_shopList.content, "Row_" + item.Id, _skin.row, new Color(0.16f, 0.15f, 0.15f, 1f), false);
            Place(row.rectTransform, 6f, y, InnerW - 12f, ShopRowH);
            var r = row.rectTransform;

            // tapping the row asks Murray's opinion (his comments on the scroll asset)
            var pick = Btn(r, "Pick", null, null, null, null, 0f, 0f, InnerW - 12f, ShopRowH - 100f, 20f, Color.white, Color.clear);
            pick.invisible = true; pick.Apply(); pick.clipTo = _shopList.viewport;
            { var pi = item; pick.onClick = () => { if (_talk != null) MurraySay(pi.PickComment(_ascRng, ref _ascLastComment)); }; }

            AddSlot(r, item, tint, 20f, 20f, 150f);

            var name = FitTxt(r, "Name", item.displayName, 44f, 26f, tint, TextAlignmentOptions.Left, FontStyles.Bold);
            Place(name.rectTransform, 190f, 12f, 450f, 56f);
            var who = FitTxt(r, "For", "For " + hero.displayName + " (" + FighterTiers.Label(hero.tier) + ")", 28f, 20f, _skin.mutedText, TextAlignmentOptions.Left);
            Place(who.rectTransform, 190f, 68f, 450f, 34f);

            var lore = FitTxt(r, "Lore", item.LoreText, 28f, 20f, _skin.mutedText, TextAlignmentOptions.TopLeft, FontStyles.Italic);
            lore.textWrappingMode = TextWrappingModes.Normal;
            Place(lore.rectTransform, 190f, 106f, 650f, 126f);

            var desc = FitTxt(r, "Desc", "Effect: " + Ascension.Preview(hero).Replace("\n", ".  "), 30f, 20f, _skin.text, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            desc.textWrappingMode = TextWrappingModes.Normal;
            Place(desc.rectTransform, 190f, 238f, 650f, 84f);

            // price in Gems (top right) and the Ascend button (bottom right)
            var gemColour = BossDifficulties.Colour(BossDifficulty.Normal);
            var gem = Img(r, "Gem", _skin.gemSmall, gemColour, false);
            gem.preserveAspect = true;
            Place(gem.rectTransform, 652f, 18f, 40f, 46f);
            var pt = FitTxt(r, "Price", cost + (cost == 1 ? " Gem" : " Gems"), 38f, 22f, poor ? _skin.bad : gemColour, TextAlignmentOptions.Left, FontStyles.Bold);
            Place(pt.rectTransform, 698f, 14f, 150f, 54f);

            var buy = Btn(r, "Ascend", "Ascend", _skin.buttonNormal, _skin.buttonPressed, _skin.buttonDisabled,
                          650f, 332f, 190f, 84f, 44f, Color.white, new Color(0.55f, 0.12f, 0.10f));
            buy.clipTo = _shopList.viewport;
            buy.dimmed = !can;
            buy.Apply();
            { var bi = item; buy.onClick = () => TryAscend(bi); }

            return y + ShopRowH + RowGap;
        }

        void TryAscend(ShopItemDefinition item)
        {
            var hero = FighterSession.PlayerFighter;
            string why;
            if (!Ascension.CanAscend(hero, item, out why))
            {
                ReadReport(why, false);
                if (MurrayListening && item != null && !GemWallet.CanAfford(Ascension.Cost(item))) MurraySay(NoGemLines[Random.Range(0, NoGemLines.Length)]);
                return;
            }
            int cost = Ascension.Cost(item);
            ShowConfirm("Ascend " + hero.displayName + " for " + cost + (cost == 1 ? " Gem" : " Gems") + "?\n" + Ascension.Preview(hero), "Ascend", () => DoAscend(item));
        }

        void DoAscend(ShopItemDefinition item)
        {
            string msg;
            List<string> titles;
            bool ok = Ascension.Ascend(FighterSession.PlayerFighter, item, out msg, out titles);
            if (ok)
            {
                foreach (var id in titles) msg += "  Title earned: " + Game.DeathLegacy.TitleText(id) + ".";
                if (HeroChanged != null) HeroChanged();             // the GameController saves the hero
            }
            if (_open == Panel.Ar)
            {
                if (ok && ArStockChanged != null) ArStockChanged();     // the hero's next scroll is a different one now: the stall restocks
                else RefreshArSheet();
            }
            else RefreshShop();
            ReadReport(msg, ok);
            if (ok && MurrayListening) MurraySay(AscendLines[Random.Range(0, AscendLines.Length)]);
        }

        // ------------------------------------------------------------------ reading a book
        static readonly string[] ReadLines =
        {
            "Knowledge! You are now almost as informed as I am. Almost.",
            "Wonderful. Another satisfied reader. Do tell your friends. And their money.",
            "Reading is such a wholesome pastime. I prefer counting."
        };

        /// <summary>Asks "Read it?" and then reads the book (2D shop and AR sheet use the same code; so does ascending, above).</summary>
        void TryRead(ShopItemDefinition item, ItemQuality q)
        {
            var hero = FighterSession.PlayerFighter;
            string why;
            if (!TomeEffects.CanRead(hero, item, out why)) { ReadReport(why, false); return; }
            ShowConfirm("Read " + item.displayName + "?\n" + TomeEffects.Preview(hero, item), "Read", () => DoRead(item, q));
        }

        void DoRead(ShopItemDefinition item, ItemQuality q)
        {
            string msg;
            bool ok = TomeEffects.Read(FighterSession.PlayerFighter, item, q, out msg);
            if (ok && HeroChanged != null) HeroChanged();            // the GameController saves the hero
            if (_open == Panel.Shop) RefreshShop();
            else if (_open == Panel.Ar) RefreshArSheet();
            ReadReport(msg, ok);
            if (ok && MurrayListening) MurraySay(ReadLines[Random.Range(0, ReadLines.Length)]);
        }

        void ReadReport(string text, bool ok)
        {
            var c = ok ? _skin.good : _skin.bad;
            if (_open == Panel.Shop) SetShopMessage(text, c);
            else if (_open == Panel.Ar) SetArMessage(text, c);
        }
    }
}

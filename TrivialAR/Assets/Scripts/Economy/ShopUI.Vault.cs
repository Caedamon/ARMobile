// File: Assets/Scripts/Economy/ShopUI.Vault.cs
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using static Economy.ShopWidgets;

namespace Economy
{
    /// <summary>
    /// The player's Inventory ("Vault" in code, because Economy.Inventory is the data and the Book already has an Armoury of weapons): a showcase of
    /// what the player owns. Scrolls and books (every item and quality, with how many), the Gold and the Gems. Nothing is bought, read or used here.
    /// Two looks, following the shop's choice in Settings (ShopSettings):
    ///  - 2D menu: a window in the shop's style with one list (OpenVault),
    ///  - AR stall: the treasure table on the real table (Game.ArVaultStage); this file draws only its screen part: Leave, Gold and Gems at the top,
    ///    and a sheet at the bottom about the item you tapped (OpenVaultAr).
    /// The hub's "Inventory" button sits under the Shop button.
    /// </summary>
    public sealed partial class ShopUI
    {
        /// <summary>The "Inventory" button on the hub was tapped.</summary>
        public event Action VaultRequested;
        /// <summary>The 2D Inventory window was closed.</summary>
        public event Action VaultClosed;
        /// <summary>"Leave" on the AR Inventory was tapped.</summary>
        public event Action VaultArLeave;

        const float VaultFrameH = 1640f;
        const float VaultRowH = 236f, VaultHeadH = 76f;
        const float VaultSheetW = 980f, VaultSheetH = 470f;

        ShopButton _vaultButton;
        RectTransform _vaultRoot, _vaultArRoot, _vaultArTop, _vaultArSheet, _vaultArContent;
        ListView _vaultList;
        TMP_Text _vaultGold, _vaultGems, _vaultSummary, _vaultArGold, _vaultArGems;
        ShopButton _vaultArLeaveButton;
        ShopItemDefinition _vaultItem;
        ItemQuality _vaultQuality;

        // ------------------------------------------------------------------ the hub button (built with the launcher)
        void BuildVaultButton()
        {
            _vaultButton = Btn(_launchRoot, "InventoryButton", "Inventory", _skin.buttonNormal, _skin.buttonPressed, _skin.buttonDisabled, 0, 0, 240f, 100f, 40f,
                               Color.white, new Color(0.35f, 0.25f, 0.12f));
            AnchorCentre(_vaultButton.image.rectTransform, 0.16f, 0.565f, new Vector2(240f, 100f));   // between Shop (0.63) and Hall of Legends (0.50)
            _vaultButton.onClick = () => { if (VaultRequested != null) VaultRequested(); };
        }

        // Called by CloseAll and ShowPanel: the Inventory screens are put away like the other windows.
        void HideVaultPanels()
        {
            if (_vaultRoot != null) _vaultRoot.gameObject.SetActive(false);
            if (_vaultArRoot != null) _vaultArRoot.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ 2D window
        public void OpenVault()
        {
            if (_vaultRoot == null) BuildVault();
            _list = _vaultList;
            _list.ScrollTo(0f);
            ShowPanel(Panel.Vault, _vaultRoot);
            RefreshVault();
        }

        void CloseVault()
        {
            CloseAll();
            if (VaultClosed != null) VaultClosed();
        }

        void BuildVault()
        {
            var frame = BuildFrame("InventoryWindow", "Inventory", VaultFrameH, CloseVault, out _vaultRoot);

            // Gold on the left, Gems on the right
            var gold = Img(frame, "GoldBar", _skin.goldBar, new Color(0.08f, 0.07f, 0.06f, 0.95f), false);
            Place(gold.rectTransform, InnerX, InnerTop + 8f, 420f, 72f);
            var coin = Img(gold.transform, "Coin", _skin.coin, _skin.gold, false);
            Place(coin.rectTransform, 16f, 14f, 36f, 44f);
            _vaultGold = FitTxt(gold.transform, "Gold", "0", 40f, 22f, _skin.gold, TextAlignmentOptions.Right, FontStyles.Bold);
            Place(_vaultGold.rectTransform, 58f, 8f, 348f, 56f);

            var gems = Img(frame, "GemBar", _skin.goldBar, new Color(0.08f, 0.07f, 0.06f, 0.95f), false);
            Place(gems.rectTransform, InnerX + InnerW - 420f, InnerTop + 8f, 420f, 72f);
            AddGemIcon(gems.transform);
            _vaultGems = FitTxt(gems.transform, "Gems", "0", 40f, 22f, BossDifficulties.Colour(BossDifficulty.Normal), TextAlignmentOptions.Right, FontStyles.Bold);
            Place(_vaultGems.rectTransform, 58f, 8f, 348f, 56f);

            _vaultSummary = FitTxt(frame, "Summary", "", 34f, 22f, _skin.mutedText, TextAlignmentOptions.Center, FontStyles.Italic);
            Place(_vaultSummary.rectTransform, InnerX, InnerTop + 90f, InnerW, 54f);

            float listTop = InnerTop + 152f;
            _vaultList = BuildList(frame, InnerX, listTop, InnerW, VaultFrameH - listTop - 70f);

            _vaultRoot.gameObject.SetActive(false);
        }

        // A small gem picture at the left of a bar (the rendered gem sprite, else a turned square like the hub's).
        void AddGemIcon(Transform bar)
        {
            if (_skin.gemSmall != null)
            {
                var icon = Img(bar, "Gem", _skin.gemSmall, Color.white, false);
                icon.preserveAspect = true;
                Place(icon.rectTransform, 10f, 8f, 44f, 56f);
                return;
            }
            var diamond = Img(bar, "Gem", null, BossDifficulties.Colour(BossDifficulty.Normal), false);
            Place(diamond.rectTransform, 18f, 20f, 30f, 30f);
            diamond.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            diamond.rectTransform.anchoredPosition = new Vector2(33f, -36f);
            diamond.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        }

        void RefreshVault()
        {
            if (_vaultRoot == null || _vaultList == null) return;
            _vaultGold.text = Gold(Wallet.Gold);
            _vaultGems.text = GemWallet.Gems.ToString("N0");

            ClearChildren(_vaultList.content);
            var scrolls = Inventory.All(i => i.category == ShopCategory.Scrolls);
            var books = Inventory.All(i => i.category == ShopCategory.Books);
            _vaultSummary.text = VaultSummary(scrolls, books);

            float y = 14f;
            if (scrolls.Count == 0 && books.Count == 0)
            {
                var t = Txt(_vaultList.content, "Note", "Your shelves are bare.\nScrolls and books you buy or win appear here.", 40f, _skin.mutedText, TextAlignmentOptions.Center);
                Place(t.rectTransform, 20f, y + 60f, InnerW - 40f, 200f);
                y += 300f;
            }
            if (scrolls.Count > 0) { y = AddVaultHeading("Scrolls", y); foreach (var o in scrolls) y = AddVaultRow(o, y); }
            if (books.Count > 0) { y = AddVaultHeading("Books", y); foreach (var o in books) y = AddVaultRow(o, y); }

            _vaultList.SetContentHeight(y);
            _vaultList.ScrollTo(0f);
        }

        static string VaultSummary(List<Inventory.Owned> scrolls, List<Inventory.Owned> books)
        {
            int s = 0, b = 0;
            foreach (var o in scrolls) s += o.count;
            foreach (var o in books) b += o.count;
            if (s == 0 && b == 0) return "Nothing yet.";
            return s + (s == 1 ? " scroll" : " scrolls") + " and " + b + (b == 1 ? " book" : " books");
        }

        float AddVaultHeading(string title, float y)
        {
            var t = FitTxt(_vaultList.content, "Heading_" + title, title, 44f, 28f, _skin.gold, TextAlignmentOptions.Left, FontStyles.Bold);
            Place(t.rectTransform, 24f, y + 8f, InnerW - 48f, VaultHeadH - 16f);
            return y + VaultHeadH;
        }

        float AddVaultRow(Inventory.Owned o, float y)
        {
            var qc = ItemQualities.Colour(o.quality);
            var row = Img(_vaultList.content, "Item_" + o.item.Id + "_" + (int)o.quality, _skin.row, new Color(0.16f, 0.15f, 0.15f, 1f), false);
            Place(row.rectTransform, 6f, y, InnerW - 12f, VaultRowH);
            var r = row.rectTransform;

            AddSlot(r, o.item, qc, 20f, 43f, 150f);

            var name = FitTxt(r, "Name", o.item.FullName(o.quality), 42f, 24f, qc, TextAlignmentOptions.Left, FontStyles.Bold);
            Place(name.rectTransform, 190f, 12f, 500f, 54f);
            var count = FitTxt(r, "Count", "x" + o.count, 60f, 32f, _skin.gold, TextAlignmentOptions.Right, FontStyles.Bold);
            Place(count.rectTransform, 700f, 6f, 140f, 70f);

            var desc = FitTxt(r, "Desc", o.item.Describe(o.quality), 28f, 20f, _skin.text, TextAlignmentOptions.TopLeft);
            desc.textWrappingMode = TextWrappingModes.Normal;
            Place(desc.rectTransform, 190f, 70f, 650f, 96f);

            var note = FitTxt(r, "How", VaultHowTo(o.item), 26f, 18f, _skin.mutedText, TextAlignmentOptions.Left, FontStyles.Italic);
            note.textWrappingMode = TextWrappingModes.Normal;
            Place(note.rectTransform, 190f, 170f, 650f, 56f);
            return y + VaultRowH + RowGap;
        }

        // Where an item is used (this screen only shows it): the same hints as the shop's Owned tab.
        static string VaultHowTo(ShopItemDefinition item)
        {
            if (TomeEffects.IsReadable(item)) return "Read it from the shop's Owned tab.";
            if (item.use == ItemUse.OnFallenHero) return "Use it when you choose a new fighter.";
            if (item.use == ItemUse.BeforeEncounter) return "Pick it before a fight.";
            return "";
        }

        // ------------------------------------------------------------------ AR: the screen part of the treasure table
        public void OpenVaultAr()
        {
            if (_vaultArRoot == null) BuildVaultAr();
            _vaultItem = null;
            ShowPanel(Panel.VaultAr, _vaultArRoot);
            _vaultArGold.text = Gold(Wallet.Gold);
            _vaultArGems.text = GemWallet.Gems.ToString("N0");
            RefreshVaultSheet();
        }

        /// <summary>Hides the AR Inventory screen (no VaultArLeave event: the caller is already closing it).</summary>
        public void CloseVaultAr()
        {
            if (_open != Panel.VaultAr) return;
            CloseAll();
        }

        void BuildVaultAr()
        {
            _vaultArRoot = NewRect("ArInventory", _panelSafe);
            Stretch(_vaultArRoot);
            _vaultArTop = NewRect("TopBar", _vaultArRoot);
            Stretch(_vaultArTop);

            _vaultArLeaveButton = Btn(_vaultArTop, "Leave", "Leave", _skin.buttonNormal, _skin.buttonPressed, _skin.buttonDisabled, 0f, 0f, 250f, 100f, 44f, Color.white, new Color(0.55f, 0.12f, 0.10f));
            var lrt = _vaultArLeaveButton.image.rectTransform;
            lrt.anchorMin = lrt.anchorMax = new Vector2(0f, 1f); lrt.pivot = new Vector2(0f, 1f);
            lrt.anchoredPosition = new Vector2(24f, -24f); lrt.sizeDelta = new Vector2(250f, 100f);
            _vaultArLeaveButton.onClick = () => { if (VaultArLeave != null) VaultArLeave(); };

            _vaultArGold = TopRightBar("GoldBar", -32f, true);
            _vaultArGems = TopRightBar("GemBar", -112f, false);

            var sheetImg = Img(_vaultArRoot, "Sheet", _skin.row, new Color(0.10f, 0.09f, 0.09f, 0.94f), true);
            _vaultArSheet = sheetImg.rectTransform;
            _vaultArSheet.anchorMin = _vaultArSheet.anchorMax = new Vector2(0.5f, 0f); _vaultArSheet.pivot = new Vector2(0.5f, 0f);
            _vaultArSheet.anchoredPosition = new Vector2(0f, 24f); _vaultArSheet.sizeDelta = new Vector2(VaultSheetW, VaultSheetH);
            _vaultArContent = NewRect("Content", _vaultArSheet);
            Stretch(_vaultArContent);

            _vaultArRoot.gameObject.SetActive(false);
        }

        TMP_Text TopRightBar(string name, float top, bool gold)
        {
            var bar = Img(_vaultArTop, name, _skin.goldBar, new Color(0.08f, 0.07f, 0.06f, 0.92f), true);
            var brt = bar.rectTransform;
            brt.anchorMin = brt.anchorMax = new Vector2(1f, 1f); brt.pivot = new Vector2(1f, 1f);
            brt.anchoredPosition = new Vector2(-24f, top); brt.sizeDelta = new Vector2(400f, 72f);
            if (gold)
            {
                var coin = Img(bar.transform, "Coin", _skin.coin, _skin.gold, false);
                Place(coin.rectTransform, 18f, 14f, 36f, 44f);
            }
            else AddGemIcon(bar.transform);
            var t = FitTxt(bar.transform, "Amount", "0", 40f, 22f, gold ? _skin.gold : BossDifficulties.Colour(BossDifficulty.Normal), TextAlignmentOptions.Right, FontStyles.Bold);
            Place(t.rectTransform, 64f, 8f, 324f, 56f);
            return t;
        }

        /// <summary>The treasure table tells the screen which item is lifted (null = none).</summary>
        public void SetVaultArSelection(ShopItemDefinition item, ItemQuality quality)
        {
            _vaultItem = item; _vaultQuality = quality;
            RefreshVaultSheet();
        }

        void RefreshVaultSheet()
        {
            if (_vaultArContent == null) return;
            ClearChildren(_vaultArContent);
            var r = _vaultArContent;

            if (_vaultItem == null)
            {
                bool any = Inventory.All().Count > 0;
                var hint = FitTxt(r, "Hint", any ? "Tap a scroll or book on the table" : "Your table is bare", 46f, 26f, _skin.gold, TextAlignmentOptions.Center, FontStyles.Bold);
                Place(hint.rectTransform, 40f, 110f, VaultSheetW - 80f, 70f);
                var sub = FitTxt(r, "Sub", any ? "Magical and Legendary items glow.\nThe coins and gems grow with your purse."
                                               : "Scrolls and books you buy or win are laid out here.", 32f, 20f, _skin.mutedText, TextAlignmentOptions.Center);
                Place(sub.rectTransform, 40f, 200f, VaultSheetW - 80f, 130f);
                return;
            }

            var item = _vaultItem; var q = _vaultQuality;
            var qc = ItemQualities.Colour(q);
            AddSlot(r, item, qc, 24f, 24f, 160f);

            var name = FitTxt(r, "Name", item.FullName(q), 42f, 24f, qc, TextAlignmentOptions.Left, FontStyles.Bold);
            Place(name.rectTransform, 204f, 18f, 600f, 56f);
            var count = FitTxt(r, "Count", "x" + Inventory.Count(item, q), 60f, 32f, _skin.gold, TextAlignmentOptions.Right, FontStyles.Bold);
            Place(count.rectTransform, VaultSheetW - 184f, 12f, 160f, 70f);

            var lore = FitTxt(r, "Lore", item.LoreText, 26f, 18f, _skin.mutedText, TextAlignmentOptions.TopLeft, FontStyles.Italic);
            lore.textWrappingMode = TextWrappingModes.Normal;
            Place(lore.rectTransform, 204f, 80f, VaultSheetW - 228f, 104f);

            string effect = item.Describe(q);
            var desc = FitTxt(r, "Desc", string.IsNullOrEmpty(effect) ? "" : "Effect: " + effect, 29f, 20f, _skin.text, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            desc.textWrappingMode = TextWrappingModes.Normal;
            Place(desc.rectTransform, 24f, 200f, VaultSheetW - 48f, 110f);

            var how = FitTxt(r, "How", VaultHowTo(item), 28f, 18f, _skin.mutedText, TextAlignmentOptions.Left, FontStyles.Italic);
            Place(how.rectTransform, 24f, 330f, VaultSheetW - 48f, 60f);
        }

        /// <summary>True when a screen point is on Leave, the Gold or Gem bar, the sheet or an open question (so the table must not take it as a tap).</summary>
        public bool IsPointerOverVaultHud(Vector2 screenPos)
        {
            if (_open != Panel.VaultAr) return false;
            if (_dialogRoot != null) return true;
            if (_vaultArSheet != null && RectTransformUtility.RectangleContainsScreenPoint(_vaultArSheet, screenPos, null)) return true;
            if (_vaultArLeaveButton != null && RectTransformUtility.RectangleContainsScreenPoint(_vaultArLeaveButton.image.rectTransform, screenPos, null)) return true;
            if (_vaultArTop != null)
                foreach (var n in new[] { "GoldBar", "GemBar" })
                {
                    var bar = _vaultArTop.Find(n) as RectTransform;
                    if (bar != null && RectTransformUtility.RectangleContainsScreenPoint(bar, screenPos, null)) return true;
                }
            return false;
        }
    }
}

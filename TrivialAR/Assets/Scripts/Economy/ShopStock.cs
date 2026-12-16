// File: Assets/Scripts/Economy/ShopStock.cs
using System.Collections.Generic;
using Fighters;

namespace Economy
{
    /// <summary>
    /// What the shop sells right now: the ONE list both shops read (the 2D window and the AR stall), so an item added to the Shop Config's
    /// catalog shows up in both, in the same order, without touching either shop.
    ///
    ///  - Gold items: every catalog item that is on sale in at least one quality. Category Books are books; everything else is a scroll
    ///    (the 2D Scrolls tab, the AR scroll shelves). A new category therefore still appears in both shops, as a scroll, until it gets a place of its own.
    ///  - Gem items: only the active hero's next ascension scroll (one item, or none). Other Gem items have no way to be bought yet, so neither shop shows them.
    ///
    /// Order: sortOrder, then name (the same in both shops). Prices, qualities and unlock rules stay on the item assets; this class only decides what is listed.
    /// </summary>
    public static class ShopStock
    {
        /// <summary>On sale in at least one quality (an item with Shop Availability off offers nothing).</summary>
        public static bool IsListed(ShopItemDefinition item) { return item != null && item.OfferedCount > 0; }

        /// <summary>Books stand on the book shelf / the Books tab; everything else is a scroll.</summary>
        public static bool IsBook(ShopItemDefinition item) { return item != null && item.category == ShopCategory.Books; }

        /// <summary>The shop order: sortOrder, then name.</summary>
        public static int Compare(ShopItemDefinition a, ShopItemDefinition b)
        {
            int c = a.sortOrder.CompareTo(b.sortOrder);
            return c != 0 ? c : string.CompareOrdinal(a.displayName, b.displayName);
        }

        /// <summary>Every Gold item on sale, books and scrolls, in shop order.</summary>
        public static List<ShopItemDefinition> GoldItems()
        {
            var list = new List<ShopItemDefinition>();
            var cfg = ShopConfig.Current;
            if (cfg.catalog != null)
                foreach (var it in cfg.catalog)
                    if (IsListed(it) && !it.PaidInGems && !list.Contains(it)) list.Add(it);
            list.Sort(Compare);
            return list;
        }

        /// <summary>The Gold books (books = true) or the Gold scrolls (books = false), in shop order.</summary>
        public static List<ShopItemDefinition> GoldItems(bool books)
        {
            var list = GoldItems();
            list.RemoveAll(it => IsBook(it) != books);
            return list;
        }

        /// <summary>The Gem item for this hero: their next ascension scroll, or null.</summary>
        public static ShopItemDefinition GemItemFor(FighterData hero)
        {
            var item = Ascension.NextScroll(hero);
            return IsListed(item) ? item : null;
        }

        /// <summary>Everything for sale to this hero right now: the Gold items plus their ascension scroll (if any), in shop order.</summary>
        public static List<ShopItemDefinition> ForHero(FighterData hero)
        {
            var list = GoldItems();
            var gem = GemItemFor(hero);
            if (gem != null) { list.Add(gem); list.Sort(Compare); }
            return list;
        }
    }
}

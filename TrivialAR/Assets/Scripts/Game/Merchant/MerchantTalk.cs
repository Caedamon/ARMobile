// File: Assets/Scripts/Game/Merchant/MerchantTalk.cs
using System.Collections.Generic;
using Economy;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// One visit's worth of conversation: it decides WHAT the merchant says for each thing that happens (the shop opens, the player taps a scroll, buys
    /// something, runs out of Gold, leaves ...) and remembers a little (did the player buy anything, has he been here before).
    /// It does not draw anything and it does not buy anything: the 2D shop window and the AR stall both create one, ask it for a line when something
    /// happens, and show the text their own way. The lines themselves are data (MerchantDialogue).
    /// </summary>
    public sealed class MerchantTalk
    {
        /// <summary>How many times the shop has been opened (PlayerPrefs). Murray's Codex page unlocks when it is above 0.</summary>
        public const string VisitsKey = "kaiju.merchant.visits";

        readonly MerchantDialogue _data;
        readonly System.Random _rng = new System.Random();
        readonly List<ShopItemDefinition> _stock = new List<ShopItemDefinition>();

        readonly Dictionary<string, int> _lastComment = new Dictionary<string, int>();

        static bool _heroLost;          // set by the game when the hero fell; the next visit starts with a word about it

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _heroLost = false; }

        public MerchantTalk(IList<ShopItemDefinition> stock = null)
        {
            _data = MerchantDialogue.Current;
            if (stock != null) foreach (var s in stock) if (s != null && !s.PaidInGems) _stock.Add(s);   // he recommends what is on the shelf; ascension is not
        }

        public string MerchantName { get { return string.IsNullOrEmpty(_data.merchantName) ? "Murray" : _data.merchantName; } }
        public string Title { get { return _data.title; } }
        public Sprite Portrait { get { return _data.portrait; } }

        /// <summary>The player bought at least one thing during this visit.</summary>
        public bool BoughtSomething { get; private set; }

        // ------------------------------------------------------------------ the game tells us what happened to the hero
        public static void NoteHeroLost() { _heroLost = true; }
        public static void NoteHeroResurrected() { _heroLost = false; }

        /// <summary>A single line for an event without a visit (a toast on the hub, for example).</summary>
        public static string Line(MerchantEvent evt)
        {
            return MerchantDialogue.Current.Pick(evt, new System.Random());
        }

        // ------------------------------------------------------------------ things that happen in a shop
        /// <summary>The shop was opened.</summary>
        public string Open()
        {
            int visits = PlayerPrefs.GetInt(VisitsKey, 0);
            PlayerPrefs.SetInt(VisitsKey, visits + 1);

            if (_heroLost)
            {
                _heroLost = false;                                  // said once
                var sad = _data.Pick(MerchantEvent.PlayerLosesHero, _rng);
                if (sad != null) return sad;
            }
            if (visits > 0 && _rng.NextDouble() < 0.4)
            {
                var again = _data.Pick(MerchantEvent.ReturningCustomer, _rng);
                if (again != null) return again;
            }
            return _data.Pick(MerchantEvent.ShopOpened, _rng);
        }

        /// <summary>Nothing has happened for a while: small talk, or a tip about one of the scrolls.</summary>
        public string Idle()
        {
            if (_stock.Count > 0 && _rng.NextDouble() < 0.3)
            {
                var it = _stock[_rng.Next(_stock.Count)];
                var tip = _data.Pick(MerchantEvent.Recommend, _rng, it.displayName);
                if (tip != null) return tip;
            }
            return _data.Pick(MerchantEvent.Idle, _rng);
        }

        /// <summary>The player looked at a scroll (tapped it, or picked another quality).</summary>
        public string Browse(ShopItemDefinition item, ItemQuality quality)
        {
            if (item == null) return null;
            bool gems = item.PaidInGems;   // an ascension scroll: only his own comments on it (the general lines quote a price in Gold)

            // his own opinion about THIS item, when it has any (most of the time; always for an ascension scroll)
            if (item.murrayComments != null && item.murrayComments.Length > 0 && (gems || _rng.NextDouble() < 0.85))
            {
                int last;
                if (!_lastComment.TryGetValue(item.Id, out last)) last = -1;
                var own = item.PickComment(_rng, ref last);
                _lastComment[item.Id] = last;
                if (!string.IsNullOrEmpty(own)) return own;
            }
            if (gems) return null;

            if (_stock.Count > 1 && _rng.NextDouble() < 0.25)
            {
                ShopItemDefinition other = null;
                for (int tries = 0; tries < 6 && (other == null || other == item); tries++) other = _stock[_rng.Next(_stock.Count)];
                if (other != null && other != item)
                {
                    var tip = _data.Pick(MerchantEvent.Recommend, _rng, other.displayName);
                    if (tip != null) return tip;
                }
            }
            return _data.Pick(MerchantEvent.Browse, _rng, item.displayName, quality, item.Price(quality));
        }

        /// <summary>A Buy was tapped. Returns what he says (null for results he has no comment on).</summary>
        public string Purchase(PurchaseResult result, ShopItemDefinition item, ItemQuality quality)
        {
            string name = item != null ? item.displayName : null;
            int price = item != null ? item.Price(quality) : 0;

            switch (result)
            {
                case PurchaseResult.Ok:
                    BoughtSomething = true;
                    return _data.Pick(PurchaseEvent(item, quality), _rng, name, quality, price);
                case PurchaseResult.NotEnoughGold:
                    return _data.Pick(MerchantEvent.InsufficientGold, _rng, name, quality, price);
                case PurchaseResult.StackFull:
                    return _data.Pick(MerchantEvent.StackFull, _rng, name, quality, price);
            }
            return null;
        }

        /// <summary>The shop is being closed.</summary>
        public string Close()
        {
            return _data.Pick(BoughtSomething ? MerchantEvent.ClosedWithPurchase : MerchantEvent.ClosedWithoutPurchase, _rng);
        }

        // ------------------------------------------------------------------ which line fits a purchase
        // What the thing does (resurrection, shielding ...) is funnier than how rare it is, so it wins most of the time; otherwise the rarity decides,
        // and when there is nothing for either, the plain "thank you".
        MerchantEvent PurchaseEvent(ShopItemDefinition item, ItemQuality quality)
        {
            MerchantEvent byQuality = quality == ItemQuality.Legendary ? MerchantEvent.LegendaryPurchase :
                                      quality == ItemQuality.Magical ? MerchantEvent.MagicalPurchase : MerchantEvent.NormalPurchase;

            MerchantEvent byItem;
            bool hasItemLine = ItemEvent(item, out byItem) && _data.Has(byItem);

            double chanceItem = quality == ItemQuality.Normal ? 0.7 : 0.5;     // a Legendary buy is worth a word about the rarity
            if (hasItemLine && _rng.NextDouble() < chanceItem) return byItem;
            if (_data.Has(byQuality)) return byQuality;
            return hasItemLine ? byItem : MerchantEvent.PurchaseOk;
        }

        static bool ItemEvent(ShopItemDefinition item, out MerchantEvent evt)
        {
            evt = MerchantEvent.PurchaseOk;
            if (item == null) return false;
            switch (item.effect)
            {
                case ItemEffectKind.ResurrectHero:         evt = MerchantEvent.ResurrectionPurchase; return true;
                case ItemEffectKind.DamageReduction:       evt = MerchantEvent.ShieldingPurchase; return true;
                case ItemEffectKind.HealthRegen:           evt = MerchantEvent.RegenerationPurchase; return true;
                case ItemEffectKind.DamageBoost:           evt = MerchantEvent.EmpowermentPurchase; return true;
                case ItemEffectKind.PermanentStat:
                case ItemEffectKind.TalentPoint:
                case ItemEffectKind.CodexFragment:         evt = MerchantEvent.PermanentUpgradePurchase; return true;
                case ItemEffectKind.FighterQualityUpgrade: evt = MerchantEvent.HeroQualityUpgradePurchase; return true;
            }
            return false;
        }
    }
}

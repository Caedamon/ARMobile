// File: Assets/Scripts/Game/Merchant/MerchantDialogue.cs
using System;
using System.Collections.Generic;
using Economy;
using UnityEngine;

namespace Game
{
    /// <summary>Everything a merchant can react to. Both shops (the 2D window and the AR stall) speak in these events.</summary>
    public enum MerchantEvent
    {
        ShopOpened, ReturningCustomer, Idle, Browse, Recommend,
        PurchaseOk, NormalPurchase, MagicalPurchase, LegendaryPurchase,
        ResurrectionPurchase, ShieldingPurchase, RegenerationPurchase, EmpowermentPurchase,
        PermanentUpgradePurchase, HeroQualityUpgradePurchase,
        InsufficientGold, StackFull,
        ClosedWithPurchase, ClosedWithoutPurchase,
        PlayerLosesHero, PlayerResurrectsHero
    }

    /// <summary>
    /// A merchant's name, portrait and every line he can say, as plain data. No UI and no shop rules in here: the shops ask MerchantTalk what to say
    /// and just show it. Murray is the first merchant; another one would be another asset of this kind.
    /// Edit the lines on Assets/Resources/MerchantDialogue.asset (made by Tools > Kaiju > Shop > Set Up AR Shop). An event without lines there falls back
    /// to the built-in lines below, so a missing entry is never silent.
    /// Words in curly brackets are filled in:  {item} = the scroll's name,  {quality} = Normal / Magical / Legendary,  {price} = its price,  {gold} = what the player carries.
    /// </summary>
    [CreateAssetMenu(fileName = "MerchantDialogue", menuName = "Kaiju/Merchant Dialogue")]
    public sealed class MerchantDialogue : ScriptableObject
    {
        public const string ResourceName = "MerchantDialogue";

        [Serializable]
        public sealed class EventLines
        {
            public MerchantEvent evt;
            [TextArea(1, 3)] public string[] lines;
        }

        [Header("Who")]
        public string merchantName = "Murray";
        public string title = "Merchant of Questionable Morality";
        [Tooltip("The picture in the 2D shop (made by the setup tool from the Skeleton Minion model; drop in any sprite to replace it).")]
        public Sprite portrait;
        [Tooltip("The model id of the AR shopkeeper in the Fighter Catalog.")]
        public string modelId = "Skeleton_Minion";

        [Header("What he says (one list per event; a random one is picked, never the same twice in a row)")]
        public List<EventLines> events = DefaultEvents();

        // ------------------------------------------------------------------ access
        static MerchantDialogue _current;
        static Dictionary<MerchantEvent, string[]> _defaults;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _current = null; _defaults = null; }

        /// <summary>The asset in Resources, or a default Murray when there is none.</summary>
        public static MerchantDialogue Current
        {
            get
            {
                if (_current == null)
                {
                    _current = Resources.Load<MerchantDialogue>(ResourceName);
                    if (_current == null)
                    {
                        _current = CreateInstance<MerchantDialogue>();
                        _current.hideFlags = HideFlags.HideAndDontSave;
                    }
                }
                return _current;
            }
        }

        readonly int[] _last = new int[64];
        bool _lastInit;

        string[] LinesOf(MerchantEvent evt)
        {
            if (events != null)
                foreach (var e in events)
                    if (e != null && e.evt == evt && e.lines != null && e.lines.Length > 0) return e.lines;
            string[] d;
            return Defaults().TryGetValue(evt, out d) ? d : null;
        }

        /// <summary>True when there is at least one line for the event.</summary>
        public bool Has(MerchantEvent evt)
        {
            var l = LinesOf(evt);
            return l != null && l.Length > 0;
        }

        /// <summary>A line for the event (never the one used last for it), with the {words} filled in. Null when there are none.</summary>
        public string Pick(MerchantEvent evt, System.Random rng, string item = null, ItemQuality? quality = null, int price = 0)
        {
            var list = LinesOf(evt);
            if (list == null || list.Length == 0) return null;
            if (!_lastInit) { for (int i = 0; i < _last.Length; i++) _last[i] = -1; _lastInit = true; }

            int k = (int)evt;
            int n = list.Length;
            int idx = rng.Next(n);
            if (n > 1 && idx == _last[k]) idx = (idx + 1 + rng.Next(n - 1)) % n;
            _last[k] = idx;
            return Fill(list[idx], item, quality, price);
        }

        static string Fill(string line, string item, ItemQuality? quality, int price)
        {
            if (string.IsNullOrEmpty(line) || line.IndexOf('{') < 0) return line;
            return line.Replace("{item}", item ?? "scroll")
                       .Replace("{quality}", quality.HasValue ? ItemQualities.Label(quality.Value) : "")
                       .Replace("{price}", price.ToString("N0"))
                       .Replace("{gold}", Wallet.Gold.ToString("N0"));
        }

        // ------------------------------------------------------------------ Murray's lines
        static Dictionary<MerchantEvent, string[]> Defaults()
        {
            if (_defaults == null)
            {
                _defaults = new Dictionary<MerchantEvent, string[]>();
                foreach (var e in DefaultEvents()) _defaults[e.evt] = e.lines;
            }
            return _defaults;
        }

        static EventLines L(MerchantEvent evt, params string[] lines) { return new EventLines { evt = evt, lines = lines }; }

        static List<EventLines> DefaultEvents()
        {
            return new List<EventLines>
            {
                L(MerchantEvent.ShopOpened,
                    "BEHOLD! You stand before Murray, future ruler of all creation! Would you care to purchase something?",
                    "Welcome, welcome! Mind the bones. They are mine, and I intend to use them again.",
                    "A customer! Splendid. My conquest of the realm will not fund itself.",
                    "Enter, mortal, and tremble! Then browse. Then pay.",
                    "You stand in the presence of greatness. The prices, sadly, are also great."),

                L(MerchantEvent.ReturningCustomer,
                    "Ah, you've survived! How unexpectedly inconvenient for my resurrection business.",
                    "You again! Still breathing, I see. A shame for the funeral side of my plans.",
                    "Back so soon? Your survival is bad for my undertaking. Your shopping is excellent for my treasury."),

                L(MerchantEvent.Idle,
                    "One day, all shall kneel before me. Until then, everything is reasonably priced.",
                    "Of course all my items are legit!",
                    "I was once a terrifying warlord, you know. The details are... classified. Mostly because I forgot them.",
                    "The Empire fell, but I remain. Admittedly, I was already dead, so it was easier.",
                    "Cultivation? Decades of meditation? Please. Just buy a scroll.",
                    "I have commanded armies. In my head, mostly, but they were very obedient armies.",
                    "No refunds. Not even for the recently deceased.",
                    "I would offer you a chair, but I need them all for my future throne room.",
                    "Gold. Shiny, heavy, wonderful Gold. Do keep handing it to me."),

                L(MerchantEvent.Browse,
                    "Ah, the {item}! A fine eye you have.",
                    "That option works wonders!",
                    "{item}, hm? Popular with the living.",
                    "Look it over. Touch nothing you cannot afford.",
                    "Considering is free. Owning is not."),

                L(MerchantEvent.Recommend,
                    "Have you tried the {item} yet? I highly recommend it!",
                    "Between us? The {item} is dreadfully underrated. I recommend it purely for the profit.",
                    "A discerning customer would consider the {item}. A wealthy one would buy two."),

                L(MerchantEvent.PurchaseOk,
                    "Splendid! Your Gold is now my Gold. How efficient!",
                    "A fine contribution to my war chest.",
                    "Pleasure doing business! Mine especially."),

                L(MerchantEvent.NormalPurchase,
                    "An excellent investment in your continued existence.",
                    "Simple. Reliable. Much like my plans, if you ignore the part where they never work.",
                    "A sound choice, for a person of modest ambitions."),

                L(MerchantEvent.MagicalPurchase,
                    "Ah! Magic. The preferred solution of those lacking natural talent.",
                    "A shimmer of magic! It adds a certain sparkle to the sale.",
                    "Magic! The Empire built its glory on it, then promptly lost it. Be careful."),

                L(MerchantEvent.LegendaryPurchase,
                    "A magnificent artefact! Almost worthy of my own greatness.",
                    "Legendary! I owned one of those once. Or dreamed it. Worth every coin either way.",
                    "Careful with that one. It has opinions."),

                L(MerchantEvent.ResurrectionPurchase,
                    "Death is but a minor inconvenience for those with sufficient funds!",
                    "Cheating death for a price. I respect that. I tried it myself.",
                    "Handle with care. I know how it feels to be brought back. Personally."),

                L(MerchantEvent.ShieldingPurchase,
                    "Afraid of getting hurt? How delightfully mortal of you.",
                    "A ward against harm. Wise. Pain is only fun for the one doing the hitting.",
                    "Protection! Because your skin is so very... unreliable."),

                L(MerchantEvent.RegenerationPurchase,
                    "Flesh maintenance. Such a tiresome biological necessity.",
                    "Regrowing flesh! Disgusting. I do not miss it for a second.",
                    "Your body does all the work. I merely take the credit, and the Gold."),

                L(MerchantEvent.EmpowermentPurchase,
                    "Power! Now you are speaking my language.",
                    "Hit harder, win faster, spend sooner. I approve of every step of that plan.",
                    "Strength in a scroll. Why lift anything heavy when you can simply buy it?"),

                L(MerchantEvent.PermanentUpgradePurchase,
                    "More muscle? An overrated concept. I manage perfectly well without any.",
                    "A permanent improvement! An investment worthy of an overlord.",
                    "Knowledge that lasts. The scholars of the old Empire would be proud. Briefly, before they turned on you."),

                L(MerchantEvent.HeroQualityUpgradePurchase,
                    "Improving upon nature's mistakes, are we?",
                    "Upgrading your champion? Bold. Do remember who funded it."),

                L(MerchantEvent.InsufficientGold,
                    "Your ambition is admirable. Your financial situation is not.",
                    "I accept Gold. Not promises, not courage, and certainly not exposure.",
                    "That is {price} Gold. You have {gold}. Mathematics is a cruel mistress.",
                    "Come back when your purse is as heavy as my ambitions."),

                L(MerchantEvent.StackFull,
                    "You cannot carry any more of those! Even I have limits. Mostly pocket-related.",
                    "Your bag is full of those already. Greedy! I approve."),

                L(MerchantEvent.ClosedWithPurchase,
                    "Another contribution towards my inevitable world domination!",
                    "My treasury thanks you. My future subjects thank you. Mostly my treasury.",
                    "A pleasure! Do spend wisely. Or rather, spend here."),

                L(MerchantEvent.ClosedWithoutPurchase,
                    "FEAR MY WRATH! ...And do come again.",
                    "Leaving empty-handed? Cowardice! ...Come back with Gold.",
                    "Hmph! Window shoppers. The overlord notes your name."),

                L(MerchantEvent.PlayerLosesHero,
                    "My condolences. Might I interest you in a resurrection scroll?",
                    "Another one for the graveyard! I shall hold a minute of silence. At a very reasonable price."),

                L(MerchantEvent.PlayerResurrectsHero,
                    "Welcome back! Try to make it last this time.",
                    "Back from the dead! I shall take the credit.")
            };
        }
    }
}

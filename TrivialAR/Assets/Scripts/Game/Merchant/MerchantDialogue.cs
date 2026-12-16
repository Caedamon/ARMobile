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

    /// <summary>What Murray can comment on in the Hall of Legends (his ordinary shop events above are separate and unchanged).</summary>
    public enum HallEvent
    {
        Entering,            // the hall opens
        HeroSelected,        // an unowned legend was picked (the general pool; each archetype also has its own, see hallArchetypes)
        ReturnToStone,       // the previous legend went back to stone as another was picked
        Purchase,            // a legend was bought (or hired again)
        InsufficientGold,    // Buy or Hire was tapped without the gold for it
        AlreadyUnlocked,     // an owned legend was picked
        LeaveWithoutBuying   // the hall was left without buying anything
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

        [Serializable]
        public sealed class HallEventLines
        {
            public HallEvent evt;
            [TextArea(1, 3)] public string[] lines;
        }

        /// <summary>Murray's lines about one archetype package in the Hall of Legends (one pool per package, however many appearances it has).</summary>
        [Serializable]
        public sealed class HallArchetypeLines
        {
            [Tooltip("The archetype id, as on the Hall of Legends package (Farmer, 4GTN, OrcBrute ...).")]
            public string archetypeId;
            [TextArea(1, 3)] public string[] lines;
        }

        /// <summary>How chatty Murray is in the Hall of Legends: the chance of a comment for each event, and the pause between ordinary comments.</summary>
        [Serializable]
        public sealed class HallChances
        {
            [Range(0f, 1f)] public float entering = 1f;
            [Tooltip("Picking a legend the player does not own yet.")]
            [Range(0f, 1f)] public float unownedSelection = 0.6f;
            [Tooltip("When a comment on an unowned legend comes: the chance it is from that archetype's own pool (otherwise the general Hero Selected pool).")]
            [Range(0f, 1f)] public float archetypePoolShare = 0.8f;
            [Tooltip("The previous legend going back to stone as another is picked. When this comment comes, the new legend gets none.")]
            [Range(0f, 1f)] public float returnToStone = 0.25f;
            [Range(0f, 1f)] public float purchase = 1f;
            [Range(0f, 1f)] public float insufficientGold = 1f;
            [Tooltip("Picking a legend the player already owns.")]
            [Range(0f, 1f)] public float alreadyUnlocked = 0.4f;
            [Range(0f, 1f)] public float leaveWithoutBuying = 0.4f;
            [Tooltip("Seconds between ordinary comments (purchases and too little gold do not wait).")]
            [Min(0f)] public float cooldownSeconds = 5f;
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

        [Header("Hall of Legends (separate from the shop lines above)")]
        public HallChances hallChances = new HallChances();
        [Tooltip("General pools. An event without lines here uses the built-in lines.")]
        public List<HallEventLines> hallEvents = DefaultHallEvents();
        [Tooltip("One pool per archetype package. A new archetype only needs an entry here; one without an entry gets the general Hero Selected lines.")]
        public List<HallArchetypeLines> hallArchetypes = DefaultHallArchetypes();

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

        // ------------------------------------------------------------------ the Hall of Legends pools
        [NonSerialized] readonly Dictionary<string, List<int>> _bags = new Dictionary<string, List<int>>();
        [NonSerialized] readonly Dictionary<string, int> _bagLast = new Dictionary<string, int>();

        /// <summary>The lines for a hall event: the asset's, else the built-in ones.</summary>
        public string[] HallLines(HallEvent evt)
        {
            if (hallEvents != null)
                foreach (var e in hallEvents)
                    if (e != null && e.evt == evt && HasAny(e.lines)) return e.lines;
            foreach (var e in DefaultHallEvents()) if (e.evt == evt) return e.lines;
            return null;
        }

        /// <summary>Murray's own pool for an archetype package: the asset's entry, else a built-in one. Null when it has none (use the general pool).</summary>
        public string[] HallArchetypePool(string archetypeId)
        {
            if (string.IsNullOrEmpty(archetypeId)) return null;
            if (hallArchetypes != null)
                foreach (var a in hallArchetypes)
                    if (a != null && string.Equals(a.archetypeId, archetypeId, StringComparison.OrdinalIgnoreCase) && HasAny(a.lines)) return a.lines;
            foreach (var a in DefaultHallArchetypes())
                if (string.Equals(a.archetypeId, archetypeId, StringComparison.OrdinalIgnoreCase)) return a.lines;
            return null;
        }

        static bool HasAny(string[] lines)
        {
            if (lines == null) return false;
            foreach (var l in lines) if (!string.IsNullOrEmpty(l) && l.Trim().Length > 0) return true;
            return false;
        }

        /// <summary>
        /// A line from a pool, going through every unused line before any comes round again, and never the same line twice in a row.
        /// Each pool (by key) keeps its own track. index >= 0 picks that line instead (for testing). Null when the pool is empty.
        /// </summary>
        public string PickCycled(string poolKey, string[] lines, System.Random rng, int index = -1)
        {
            if (lines == null) return null;
            var usable = new List<int>();
            for (int i = 0; i < lines.Length; i++) if (!string.IsNullOrEmpty(lines[i]) && lines[i].Trim().Length > 0) usable.Add(i);
            if (usable.Count == 0) return null;
            if (index >= 0) return lines[usable[Mathf.Clamp(index, 0, usable.Count - 1)]].Trim();

            poolKey = poolKey ?? "";
            List<int> bag;
            if (!_bags.TryGetValue(poolKey, out bag)) { bag = new List<int>(); _bags[poolKey] = bag; }
            bag.RemoveAll(i => i >= lines.Length || !usable.Contains(i));   // the lines were edited meanwhile
            int last;
            if (!_bagLast.TryGetValue(poolKey, out last)) last = -1;
            if (bag.Count == 0)
            {
                bag.AddRange(usable);
                if (bag.Count > 1) bag.Remove(last);   // a fresh round never starts with the line just said
            }
            int pick = bag[rng.Next(bag.Count)];
            bag.Remove(pick);
            _bagLast[poolKey] = pick;
            return lines[pick].Trim();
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

        // ------------------------------------------------------------------ Murray's lines in the Hall of Legends
        static HallEventLines H(HallEvent evt, params string[] lines) { return new HallEventLines { evt = evt, lines = lines }; }
        static HallArchetypeLines A(string archetypeId, params string[] lines) { return new HallArchetypeLines { archetypeId = archetypeId, lines = lines }; }

        static List<HallEventLines> DefaultHallEvents()
        {
            return new List<HallEventLines>
            {
                H(HallEvent.Entering,
                    "Welcome to the Hall of Legends! Curated by the magnificent Murray!",
                    "Behold my collection! Every great empire must start somewhere.",
                    "Welcome, future patron of my inevitable world domination!",
                    "Enter freely! Leaving with your gold is considerably less encouraged.",
                    "Legends, warriors and questionable business opportunities await!",
                    "Welcome to the finest collection of heroes this side of the grave.",
                    "Admire the statues! I assure you, most of them are perfectly safe.",
                    "Murray welcomes you to his magnificent establishment!",
                    "Ah, a customer! I mean, a distinguished patron of heroic endeavours.",
                    "Welcome! Please refrain from touching anything you cannot afford."),
                H(HallEvent.HeroSelected,
                    "Behold! Another potential employee of my future empire!",
                    "An excellent choice! I say that about all my merchandise.",
                    "Ah, a discerning customer with exceptionally good financial potential.",
                    "Marvel at their magnificence! Then marvel at the price.",
                    "Go on, admire the merchandise. Admiration is still free.",
                    "Such loyalty! Such courage! Such an opportunity for profit!",
                    "Hand-picked by yours truly. Figuratively speaking, of course.",
                    "Every legendary warrior deserves an equally legendary merchant.",
                    "Observe the craftsmanship! I polished those statues myself.",
                    "Soon, all shall kneel before Murray! You're welcome to practise."),
                H(HallEvent.ReturnToStone,
                    "Back to stone with you! Our customer wishes to browse.",
                    "Next! There's no shortage of legendary individuals around here.",
                    "Don't take it personally. Take it as an opportunity to petrify.",
                    "Another one? My magnificent collection has overwhelmed you!",
                    "Return to your pedestal. Try not to look disappointed.",
                    "I see we're browsing rather than spending. Fascinating.",
                    "Decisions, decisions. My patience is almost as eternal as I am.",
                    "Back into the collection! No sulking on the pedestal.",
                    "Perhaps the next one will loosen your purse strings.",
                    "At this rate, I'll start charging for the entertainment."),
                H(HallEvent.Purchase,
                    "Excellent! Another step towards my inevitable world domination!",
                    "A legendary purchase from a legendary merchant!",
                    "Your hero awaits. Your gold, meanwhile, belongs to Murray!",
                    "Pleasure doing business with you, future subject of my empire.",
                    "A wise investment! Particularly from my perspective.",
                    "Another satisfied customer. My reign draws ever closer!",
                    "May your warrior bring you glory and your victories bring me gold.",
                    "Sold! Witness the unstoppable might of legitimate commerce!",
                    "You acquire a warrior. I acquire wealth. Everybody wins!",
                    "Remember, Murray accepts no responsibility for heroic stupidity."),
                H(HallEvent.InsufficientGold,
                    "Ah. A legendary appetite and a decidedly ordinary purse.",
                    "Your ambition is admirable. Your financial situation is not.",
                    "Unfortunately, loyalty cannot be purchased with good intentions.",
                    "I accept gold, not promises of future greatness.",
                    "Come back when your purse makes a more convincing noise.",
                    "Even forbidden magic cannot make that transaction work.",
                    "World domination cannot be funded by imaginary money.",
                    "I'd offer you credit, but I have standards. Very profitable standards.",
                    "Perhaps conquer a few more things and return?",
                    "Back to stone with you! This one is poor."),
                H(HallEvent.AlreadyUnlocked,
                    "You already own this legend. Would you like to buy something else?",
                    "Ah, one of my previous masterpieces of commerce!",
                    "Admiring your investment? A perfectly respectable pastime.",
                    "Already yours! Unfortunately, I cannot charge you for it again.",
                    "Your excellent taste has previously been established.",
                    "A familiar face! Unlike your gold, which I have already spent.",
                    "Look upon your purchase and admire my entrepreneurial brilliance.",
                    "Still magnificent, isn't it? I sell only the finest.",
                    "You've already unlocked this archetype. My other offers await!",
                    "Yes, yes. Very impressive. Now, shall we discuss another purchase?"),
                H(HallEvent.LeaveWithoutBuying,
                    "Leaving already? My empire won't finance itself!",
                    "May your adventures be profitable. Particularly when you return.",
                    "Farewell! I'll be here, plotting entirely legitimate business ventures.",
                    "Remember, heroes come and go. Murray's prices are eternal.",
                    "Come back soon! Preferably considerably wealthier.",
                    "Fine! I'll just stand here looking magnificently sinister.",
                    "Another visitor escapes my irresistible salesmanship.",
                    "I shall return to plotting your... I mean, our financial success.",
                    "Go forth and earn gold! You know where to spend it.",
                    "One day, all shall kneel before Murray! Until then, do visit again.")
            };
        }

        // The packages on sale now. A new archetype needs no code: add an entry on the asset (or here, for a built-in default).
        static List<HallArchetypeLines> DefaultHallArchetypes()
        {
            return new List<HallArchetypeLines>
            {
                A("Farmer",
                    "Behold! The terrifying agricultural division of my future empire!",
                    "Two farmers! Finally, someone qualified to dig graves.",
                    "Centuries of forbidden necromancy, and I've summoned vegetable enthusiasts.",
                    "Buy them both! Even world domination requires a balanced diet.",
                    "They once conquered an entire field. Admittedly, it was full of potatoes.",
                    "Never underestimate someone who knows how to dispose of weeds.",
                    "I asked for warriors of legend. Apparently, there was a misunderstanding.",
                    "Fear their pitchforks! Tremble before their reasonably priced produce!",
                    "They've promised me a pumpkin throne when I conquer the world.",
                    "Two farmers, one price. I'm practically giving agriculture away!"),
                A("Cleric",
                    "A cleric? In MY establishment? Nobody mention the necromancy.",
                    "Excellent healer. Terrible company for a respectable skeleton.",
                    "I've asked him not to smite the management.",
                    "He keeps calling me an abomination. I prefer entrepreneur.",
                    "Divine intervention is available at a surprisingly reasonable price!",
                    "He heals the living. I offer considerably better deals to the dead.",
                    "His holy water is strictly prohibited near the merchandise.",
                    "He claims my soul needs saving. Bold of him to assume I have one.",
                    "A warrior of faith! Please direct all donations towards Murray.",
                    "Buy him quickly. His presence is making my bones itch."),
                A("Engineer",
                    "He builds things that explode. I find this deeply reassuring.",
                    "I asked for a throne. He built a cannon. An excellent improvement!",
                    "The warranty does not cover explosions, fires or unexpected flight.",
                    "A genius! Although his definition of safe concerns even me.",
                    "His inventions are almost as dangerous as my business practices.",
                    "He wanted to install wheels on me. We are no longer discussing it.",
                    "Every evil empire needs an engineering department.",
                    "He assures me the turret cannot turn against us. How disappointing.",
                    "Apparently, gunpowder is cheaper than forbidden magic.",
                    "Buy him! Preferably before he discovers what's inside my shop."),
                A("Lorekeeper",
                    "He knows forbidden secrets. I know where he keeps his wallet.",
                    "Thousands of years of knowledge, and he still won't buy anything.",
                    "He claims my plans for world domination lack academic credibility.",
                    "An excellent scholar. His lectures have defeated stronger men.",
                    "He read my autobiography. Both pages.",
                    "He insists I am historically insignificant. History shall regret that.",
                    "Knowledge is power! Unfortunately, gold pays the rent.",
                    "He knows seventeen ways to defeat me. I've banned sixteen.",
                    "He keeps correcting my ancient curses. Absolutely insufferable.",
                    "I call it forbidden knowledge. He calls it overdue library books."),
                A("4GTN",
                    "Two mechanical warriors! Neither requires food, sleep or dental care.",
                    "One is pristine. The other has what we call historical character.",
                    "The rusty one isn't damaged. He's authentically ancient!",
                    "They refuse to acknowledge me as their supreme commander. For now.",
                    "One has polished armour. The other has an excellent excuse not to.",
                    "Ancient killing machines! Finally, some respectable merchandise.",
                    "They've been programmed for loyalty. I find this concept fascinating.",
                    "Neither appreciates my jokes. Clearly, their software is defective.",
                    "Two droids, one price! Even I occasionally demonstrate generosity.",
                    "I've asked them to calculate my chances of world domination. Rude machines."),
                A("OrcBrute",
                    "Behold! Subtlety in its purest and most enormous form.",
                    "He once defeated a door. The door was already open.",
                    "An excellent warrior, provided your strategy involves breaking everything.",
                    "He calls me Little Bone Man. I shall overlook this indignity.",
                    "I explained world domination to him. He asked if it involved smashing.",
                    "His negotiation skills are remarkably similar to his combat skills.",
                    "He doesn't understand interest rates. My favourite sort of customer.",
                    "All muscle, no unnecessary complications. Such as thinking.",
                    "I told him to break a leg. Never again.",
                    "Buy him! I cannot afford another reinforced shop counter."),
                A("Monstrosity",
                    "A magnificent creation! Some assembly was required.",
                    "He is living proof that spare parts should never be thrown away.",
                    "An absolute masterpiece of questionable craftsmanship.",
                    "I offered him a job. He ate the application.",
                    "Several previous owners. Technically.",
                    "He's remarkably gentle, considering the number of people he's made from.",
                    "Don't stare at the stitches. He's rather sensitive about them.",
                    "I assure you, every limb was acquired through entirely plausible means.",
                    "He makes me look positively well preserved.",
                    "Every evil empire needs a monster. Mine has a recruitment programme!"),
                A("SpaceRanger",
                    "He comes from beyond the stars! His money is still perfectly acceptable.",
                    "I asked him to take me to the moon. Apparently, I'm excess baggage.",
                    "He calls my magic primitive. I call his technology unnecessarily expensive.",
                    "An interstellar warrior! My ambitions suddenly seem rather modest.",
                    "He insists on calling me an unidentified life form. How flattering.",
                    "He has conquered the stars. I have conquered several market stalls.",
                    "His weapons are from the future. My prices are timeless.",
                    "He asked where the nearest spaceport was. I pointed at a windmill.",
                    "He says my plans violate several galactic laws. Excellent!",
                    "Buy him! Together, we shall expand my business beyond this miserable planet.")
            };
        }
    }
}

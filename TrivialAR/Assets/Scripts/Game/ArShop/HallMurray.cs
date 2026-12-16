// File: Assets/Scripts/Game/ArShop/HallMurray.cs
using Combat;
using Economy;
using Fighters;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Murray as the curator of the Hall of Legends: the same shopkeeper puppet as the AR stall (ArShopKeeper, with small talk off) standing at
    /// the edge of the hall floor, with his own speech bubble. He only comments on what the player does there, with the chances, pools and
    /// cooldown from the MerchantDialogue asset (Hall of Legends section). His lines are chosen here; nothing about archetypes is hard-coded:
    /// a package's pool is looked up by its archetype id, and a package without one gets the general Hero Selected lines.
    ///
    /// The rules:
    ///  - one Murray bubble at a time; a new selection (or a group change) cancels whatever he was about to say about the old one;
    ///  - his comment on a selected legend waits until its heroes have said their own lines (the hall tells him: OnHeroesFinished);
    ///  - when switching, either the "back to stone" comment or the one on the new legend, never both;
    ///  - ordinary comments respect the cooldown; a purchase and too little gold do not, and they win over anything pending or showing;
    ///  - leaving never waits for him: the game shows his farewell as a toast while the hall closes.
    /// </summary>
    public sealed class HallMurray : MonoBehaviour
    {
        [Header("Testing (editor, play mode): set these, then use this component's ⋮ menu")]
        [Tooltip("The event to force.")]
        public HallEvent testEvent = HallEvent.Entering;
        [Tooltip("Hero Selected only: an archetype id (Farmer, 4GTN ...) to use its own pool. Empty = the general pool.")]
        public string testArchetypeId = "";
        [Tooltip("-1 = a line picked as the game would; 0 or more = that line of the pool.")]
        public int testLine = -1;

        MerchantDialogue _data;
        FighterCatalog _catalog;
        AnimationPack _pack;
        ArShopKeeper _keeper;
        ShopBubble _bubble;
        readonly System.Random _rng = new System.Random();

        float _lastOrdinary = -999f;      // when his last ordinary comment started
        float _protectedUntil;            // a purchase / too-little-gold line is up until then: ordinary business does not hush it
        LegendPackage _pendingFor;        // a comment waiting for this package's heroes to finish speaking
        string _pendingLine;
        bool _bought;                     // something was bought this visit (no "leaving without buying" then)

        static readonly Color Paper = new Color(1f, 0.97f, 0.88f, 1f), Ink = new Color(0.16f, 0.11f, 0.08f, 1f);

        MerchantDialogue.HallChances Chances
        {
            get { return _data != null && _data.hallChances != null ? _data.hallChances : new MerchantDialogue.HallChances(); }
        }

        public void Init(FighterCatalog catalog, AnimationPack pack)
        {
            _data = MerchantDialogue.Current;
            _catalog = catalog;
            _pack = pack;
        }

        // ------------------------------------------------------------------ the puppet
        /// <summary>(Re)builds Murray on the floor of the group on show. content = the hall content; floorRadius in its units.</summary>
        public void Place(Transform content, float floorTop, float floorRadius, HallOfLegendsData data, int layer)
        {
            if (content == null || data == null) return;
            if (_bubble == null)
            {
                _bubble = ShopBubble.Create(transform, 0.001f, Paper, Ink);
                _bubble.name = "MurrayBubble";
                SetLayer(_bubble.transform, layer);
            }
            if (_bubble.IsShowing) _bubble.Hide();

            var slot = new GameObject("Murray");
            slot.layer = layer;
            slot.transform.SetParent(content, false);
            slot.transform.localPosition = new Vector3(data.murrayPosition.x * floorRadius, floorTop, data.murrayPosition.y * floorRadius);
            slot.transform.localRotation = Quaternion.Euler(0f, data.murrayYaw, 0f);
            slot.transform.localScale = Vector3.one * Mathf.Max(0.05f, data.characterScale) * Mathf.Max(0.1f, data.murrayScale);

            string modelId = _data != null ? _data.modelId : "Skeleton_Minion";
            var prefab = ArShopKeeper.FindPrefab(_catalog, modelId);
            float prefabScale = prefab != null ? Mathf.Max(0.0001f, prefab.transform.localScale.x) : 1f;
            float scaleMul = data.modelScale > 0f ? data.modelScale / prefabScale : 1f;   // he ends up the size of a legend

            _keeper = slot.AddComponent<ArShopKeeper>();
            _keeper.smallTalk = false;
            _keeper.Build(_catalog, modelId, _pack, slot.transform, scaleMul, _bubble, new MerchantTalk());
            SetLayer(slot.transform, layer);

            // the bubble about one and a half times as wide as he is tall (it is 380 canvas pixels wide)
            float h = Mathf.Max(0.01f, _keeper.HasModel ? _keeper.Height : 0.1f);
            float worldPixel = h * 1.7f / 380f;
            _bubble.transform.localScale = Vector3.one * worldPixel / Mathf.Max(0.0001f, transform.lossyScale.x);
        }

        static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            foreach (Transform c in t) SetLayer(c, layer);
        }

        // ------------------------------------------------------------------ what happens in the hall
        /// <summary>The hall has opened.</summary>
        public void OnEnter()
        {
            _bought = false;
            if (Roll(Chances.entering)) SayOrdinary(Pick(HallEvent.Entering));
        }

        /// <summary>The group on show changed: anything pending is forgotten and he stops mid-sentence (unless it was a purchase line).</summary>
        public void OnGroupChanged()
        {
            CancelPending();
            HushOrdinary();
        }

        /// <summary>
        /// A legend was picked (old = the one going back to stone, or null). One roll: either a comment on the old one now, or a comment on the
        /// new one later (after its heroes have spoken). Picking the same legend again never comes here (the hall ignores it).
        /// </summary>
        public void OnSelect(LegendPackage old, LegendPackage now)
        {
            CancelPending();
            HushOrdinary();
            if (now == null) return;
            var c = Chances;

            if (old != null && Roll(c.returnToStone) && CooledDown())
            {
                SayOrdinary(Pick(HallEvent.ReturnToStone));
                return;   // not both in the same transition
            }

            if (ArchetypeUnlocks.IsUnlocked(now.archetypeId))
            {
                if (Roll(c.alreadyUnlocked)) Queue(now, Pick(HallEvent.AlreadyUnlocked));
                return;
            }
            if (!Roll(c.unownedSelection)) return;
            string line = null;
            if (_rng.NextDouble() < c.archetypePoolShare) line = PickArchetype(now.archetypeId);
            if (string.IsNullOrEmpty(line)) line = Pick(HallEvent.HeroSelected);   // no pool of its own, or the 20%
            Queue(now, line);
        }

        /// <summary>The selected legend's heroes have finished their lines: his waiting comment, if it is still about them.</summary>
        public void OnHeroesFinished(LegendPackage package)
        {
            if (_pendingFor == null || _pendingFor != package) return;
            var line = _pendingLine;
            CancelPending();
            if (CooledDown()) SayOrdinary(line);
        }

        /// <summary>A purchase (or a re-hire) went through.</summary>
        public void OnPurchase()
        {
            _bought = true;
            CancelPending();
            if (Roll(Chances.purchase)) SayImportant(Pick(HallEvent.Purchase));
        }

        /// <summary>Buy or Hire was tapped without enough gold (nothing was spent or unlocked).</summary>
        public void OnInsufficientGold()
        {
            CancelPending();
            if (Roll(Chances.insufficientGold)) SayImportant(Pick(HallEvent.InsufficientGold));
        }

        /// <summary>The hall is closing: his farewell when nothing was bought (null for none). Everything pending is dropped.</summary>
        public string Leave()
        {
            CancelPending();
            if (_keeper != null) _keeper.Hush();
            if (_bought || !Roll(Chances.leaveWithoutBuying)) return null;
            return Pick(HallEvent.LeaveWithoutBuying);
        }

        public string MerchantName { get { return _data != null && !string.IsNullOrEmpty(_data.merchantName) ? _data.merchantName : "Murray"; } }

        // ------------------------------------------------------------------ saying things
        bool Roll(float chance)
        {
            if (chance <= 0f) return false;
            if (chance >= 1f) return true;
            return _rng.NextDouble() < chance;
        }

        bool CooledDown() { return Time.unscaledTime - _lastOrdinary >= Chances.cooldownSeconds; }

        void Queue(LegendPackage p, string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            _pendingFor = p;
            _pendingLine = line;
        }

        void CancelPending() { _pendingFor = null; _pendingLine = null; }

        void HushOrdinary()
        {
            if (_keeper != null && Time.unscaledTime >= _protectedUntil) _keeper.Hush();
        }

        void SayOrdinary(string line)
        {
            if (string.IsNullOrEmpty(line) || _keeper == null) return;
            if (Time.unscaledTime < _protectedUntil) return;   // a purchase line is still up
            _lastOrdinary = Time.unscaledTime;
            _keeper.Say(line);
        }

        void SayImportant(string line)
        {
            if (string.IsNullOrEmpty(line) || _keeper == null) return;
            _keeper.Hush();
            _keeper.Say(line);
            _protectedUntil = Time.unscaledTime + Mathf.Clamp(1.8f + line.Length * 0.05f, 2.4f, 6f);
        }

        string Pick(HallEvent evt, int index = -1)
        {
            if (_data == null) _data = MerchantDialogue.Current;
            return _data.PickCycled("hall." + evt, _data.HallLines(evt), _rng, index);
        }

        string PickArchetype(string archetypeId, int index = -1)
        {
            if (_data == null) _data = MerchantDialogue.Current;
            var pool = _data.HallArchetypePool(archetypeId);
            return pool != null ? _data.PickCycled("hall.archetype." + archetypeId.ToLowerInvariant(), pool, _rng, index) : null;
        }

        // ------------------------------------------------------------------ testing
        [ContextMenu("Murray: say the test event")]
        void TestSay()
        {
            if (!Application.isPlaying) { Debug.Log("[Hall] Murray's test only works in play mode, with the hall open."); return; }
            string line = testEvent == HallEvent.HeroSelected && !string.IsNullOrEmpty(testArchetypeId)
                ? PickArchetype(testArchetypeId, testLine)
                : Pick(testEvent, testLine);
            if (string.IsNullOrEmpty(line)) { Debug.Log("[Hall] Murray has no line for " + testEvent + (string.IsNullOrEmpty(testArchetypeId) ? "" : " / " + testArchetypeId) + "."); return; }
            Debug.Log("[Hall] Murray (" + testEvent + "): " + line);
            SayImportant(line);   // a test ignores the chances and the cooldown
        }

        [ContextMenu("Murray: run the test event as the game would (chances included)")]
        void TestEvent()
        {
            if (!Application.isPlaying) { Debug.Log("[Hall] Murray's test only works in play mode, with the hall open."); return; }
            var stage = GetComponent<HallOfLegendsStage>();
            var pkg = stage != null ? stage.Selected : null;
            switch (testEvent)
            {
                case HallEvent.Entering: OnEnter(); break;
                case HallEvent.Purchase: OnPurchase(); _bought = false; break;
                case HallEvent.InsufficientGold: OnInsufficientGold(); break;
                case HallEvent.LeaveWithoutBuying:
                    var bye = Leave();
                    Debug.Log("[Hall] Murray on leaving: " + (bye ?? "(nothing this time)"));
                    break;
                default:
                    if (pkg == null) { Debug.Log("[Hall] Select a legend first: this event is about the selected one."); break; }
                    OnSelect(testEvent == HallEvent.ReturnToStone ? pkg : null, pkg);
                    OnHeroesFinished(pkg);
                    break;
            }
        }
    }
}

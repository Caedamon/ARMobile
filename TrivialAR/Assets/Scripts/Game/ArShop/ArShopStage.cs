// File: Assets/Scripts/Game/ArShop/ArShopStage.cs
using System;
using System.Collections.Generic;
using AR;
using Combat;
using Economy;
using Fighters;
using UnityEngine;
using Weaponary;

namespace Game
{
    /// <summary>
    /// The AR shop on the table: a counter, a shelf of scrolls, the skeleton shopkeeper and a till.
    ///
    /// Two ways to get one:
    ///  1. A prefab built by Tools > Kaiju > Shop > Set Up AR Shop from your KayKit dungeon models. It has this component on its root plus a few
    ///     marker objects (the keeper's spot, one anchor per shelf, the till lid) that this script fills in.
    ///  2. No prefab: the stall is built from plain boxes and cylinders, so the AR shop works before any model is imported.
    ///
    /// The stall stocks one scroll per item and quality of what ShopStock lists (the same list as the 2D shop, ascension scroll included) on the shelves. Books (tomes, category Books) stand upright on a shelf
    /// of their own as book models, so they read as books and not as more scrolls. Tapping a scroll selects it (it lifts and bobs, the
    /// screen sheet shows its details, the shopkeeper comments). Tapping the shopkeeper makes him talk. Everything is drawn in code; no colliders
    /// or physics are needed: a tap picks the scroll nearest to the finger on the screen.
    /// </summary>
    public sealed class ArShopStage : MonoBehaviour
    {
        [Header("Parts (the setup tool fills these; anything left empty is built from simple shapes)")]
        [Tooltip("Where the shopkeeper stands. Rotate it so his +Z (front) points at the customer.")]
        public Transform keeperSlot;
        [Tooltip("One per shelf, from the top shelf down: a point on the shelf surface. The scrolls are laid along its local X axis.")]
        public Transform[] shelfAnchors;
        [Tooltip("Optional: the lid of the till (a chest). It swings open when something is bought. It must turn around its hinge (its own pivot).")]
        public Transform tillLid;
        [Tooltip("How far the till lid opens, in degrees. Use a minus value if it opens the wrong way.")]
        public float lidOpenAngle = 70f;
        [Tooltip("The lid's hinge direction in its own space (the lid turns around this axis). X for most chests; try Z if it swings sideways.")]
        public Vector3 lidAxis = new Vector3(1f, 0f, 0f);

        [Header("Shopkeeper")]
        [Tooltip("The model id in the Fighter Catalog. When there is none by this name, the first model with 'Skeleton' in its id is used.")]
        public string keeperModelId = "Skeleton_Minion";
        [Tooltip("1 = the same size as a fighter on the table. Make him a bit bigger or smaller to fit the counter. The setup tool sets this to follow the stall's scale (stall 0.12 = 2).")]
        public float keeperScale = 1f;

        [Header("Scrolls")]
        [Tooltip("Optional: a model to use for every scroll (e.g. the KayKit map_rolled). Empty = a rolled paper made from a cylinder.")]
        public GameObject scrollModel;
        [Tooltip("Length of a scroll in the stall's own units (before the stall is scaled down).")]
        public float scrollLength = 0.45f;
        [Tooltip("How wide a shelf is, in the same units.")]
        public float shelfWidth = 1.7f;
        [Tooltip("A shelf split by a post in the middle (the double bookcase) has 2 compartments: the scrolls fill the left one first, then the right one.")]
        public int compartments = 1;
        [Tooltip("The width of the post between two compartments, in the same units.")]
        public float postGap = 0.3f;
        [Tooltip("How many scrolls stand next to each other in one compartment before the next compartment is used.")]
        public int perCompartment = 3;
        [Tooltip("The most room between two scrolls on a shelf.")]
        public float scrollSpacingMax = 0.62f;
        [Tooltip("How high a selected scroll lifts.")]
        public float selectedLift = 0.22f;

        [Header("Books (tomes)")]
        [Tooltip("Models for the books, used in turn (e.g. the KayKit book_brown, book_grey, book_tan). An item's own AR Prefab wins. Empty = a book made from boxes.")]
        public GameObject[] bookModels;
        [Tooltip("Which shelf the books stand on, counted from the top (0). The scrolls share the other shelves. With only one shelf they share it.")]
        public int bookShelf = 1;
        [Tooltip("Height of a standing book in the stall's own units (the KayKit books are 0.5 and fit the bookcase as they are).")]
        public float bookHeight = 0.5f;
        [Tooltip("Room between two books on the shelf, in the same units.")]
        public float bookGap = 0.06f;
        [Tooltip("Turns every book around its upright axis, in degrees. Use 180 if the books show their pages instead of their spines.")]
        public float bookYaw = 0f;

        [Header("Speech bubble and look")]
        [Tooltip("Metres per canvas pixel of the speech bubble, for a stall at scale 0.06 (0.00035 = about 13 cm wide). It grows and shrinks with the stall's scale.")]
        public float bubblePixelSize = 0.00035f;
        public Color bubblePaper = new Color(1f, 0.97f, 0.88f, 1f);
        public Color bubbleInk = new Color(0.16f, 0.11f, 0.08f, 1f);
        [Tooltip("Scale given to a stall built from boxes (the models of the prefab version come with their own scale).")]
        public float fallbackScale = 0.12f;

        /// <summary>A scroll was selected (by a tap, or from the quality chips).</summary>
        public event Action<ShopItemDefinition, ItemQuality> ScrollSelected;
        /// <summary>The selected scroll was tapped again: nothing is selected now.</summary>
        public event Action ScrollDeselected;

        /// <summary>The shop screen's test of "this screen point is on a button / the sheet": taps there are not taps on the stall.</summary>
        public Func<Vector2, bool> BlockTap;
        public bool Interactive { get; set; }
        public ArShopKeeper Keeper { get; private set; }
        public ShopItemDefinition SelectedItem { get { return _selected != null ? _selected.item : null; } }
        public ItemQuality SelectedQuality { get { return _selected != null ? _selected.quality : ItemQuality.Normal; } }

        sealed class Scroll
        {
            public ShopItemDefinition item;
            public ItemQuality quality;
            public bool isBook;
            public float width;               // a book's thickness along the shelf (scrolls use scrollLength)
            public Transform root, visual;
            public Vector3 restPos;
            public float lift, hopT, phase;
            public QualityAura aura;
        }

        readonly List<Scroll> _scrolls = new List<Scroll>();
        readonly List<Material> _materials = new List<Material>();
        Scroll _selected;
        ShopBubble _bubble;
        float _lidT = -1f;
        Quaternion _lidRest;
        bool _opened;
        static Material _template;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _template = null; }

        // ------------------------------------------------------------------ open
        /// <summary>Sets the stall up: builds what is missing, stocks the shelves and puts the shopkeeper behind the counter.</summary>
        public void Open(IList<ShopItemDefinition> items, FighterCatalog catalog, AnimationPack pack, MerchantTalk talk)
        {
            if (_opened) return;
            _opened = true;

            if (!HasParts()) BuildFallback();
            if (tillLid != null) _lidRest = tillLid.localRotation;

            float bubbleSize = bubblePixelSize * Mathf.Max(0.01f, transform.lossyScale.x) / 0.06f;     // the bubble follows the stall's size
            _bubble = ShopBubble.Create(transform.parent, bubbleSize, bubblePaper, bubbleInk);
            Restock(items);

            Keeper = keeperSlot.GetComponent<ArShopKeeper>();
            if (Keeper == null) Keeper = keeperSlot.gameObject.AddComponent<ArShopKeeper>();
            float inverse = 1f / Mathf.Max(0.0001f, keeperSlot.lossyScale.x);   // the model keeps its own world size, whatever the stall's scale
            Keeper.Build(catalog, keeperModelId, pack, keeperSlot, keeperScale * inverse, _bubble, talk);

            Interactive = true;
        }

        bool HasParts()
        {
            if (keeperSlot == null || shelfAnchors == null || shelfAnchors.Length == 0) return false;
            foreach (var a in shelfAnchors) if (a != null) return true;
            return false;
        }

        void OnDestroy()
        {
            ClearScrolls();
            if (_bubble != null) Destroy(_bubble.gameObject);
            foreach (var m in _materials) if (m != null) Destroy(m);
            _materials.Clear();
        }

        /// <summary>
        /// Puts these items on the shelves (whatever was there goes; nothing is selected afterwards). The list is ShopStock.ForHero, the same one
        /// the 2D shop shows: Gold scrolls and books, and the hero's next ascension scroll (paid in Gems).
        /// </summary>
        public void Restock(IList<ShopItemDefinition> items)
        {
            var sorted = new List<ShopItemDefinition>();
            if (items != null) foreach (var i in items) if (i != null && !sorted.Contains(i)) sorted.Add(i);
            sorted.Sort(ShopStock.Compare);
            StockShelves(sorted);
        }

        // ------------------------------------------------------------------ the scrolls
        void StockShelves(List<ShopItemDefinition> items)
        {
            ClearScrolls();
            var anchors = new List<Transform>();
            foreach (var a in shelfAnchors) if (a != null) anchors.Add(a);
            if (anchors.Count == 0) return;

            var scrollItems = new List<ShopItemDefinition>();
            var bookItems = new List<ShopItemDefinition>();
            foreach (var it in items) (IsBook(it) ? bookItems : scrollItems).Add(it);

            // the books get a shelf of their own (when there is more than one), the scrolls take turns on the rest
            int booksOn = anchors.Count > 1 && bookItems.Count > 0 ? Mathf.Clamp(bookShelf, 0, anchors.Count - 1) : -1;
            var scrollShelves = new List<int>();
            for (int i = 0; i < anchors.Count; i++) if (i != booksOn) scrollShelves.Add(i);

            var perShelf = new List<Scroll>[anchors.Count];
            for (int i = 0; i < perShelf.Length; i++) perShelf[i] = new List<Scroll>();

            for (int i = 0; i < scrollItems.Count; i++)
            {
                // the emptiest scroll shelf (the first of them on a tie), so a new item never piles up on one shelf
                int shelf = scrollShelves[0];
                foreach (int sh in scrollShelves) if (perShelf[sh].Count < perShelf[shelf].Count) shelf = sh;
                for (int q = 0; q < 3; q++)
                {
                    var quality = (ItemQuality)q;
                    if (!scrollItems[i].Offers(quality)) continue;
                    var s = MakeScroll(scrollItems[i], quality, anchors[shelf], 0);
                    perShelf[shelf].Add(s);
                    _scrolls.Add(s);
                }
            }

            var bookList = new List<Scroll>();
            int bookShelfIndex = booksOn >= 0 ? booksOn : 0;
            for (int i = 0; i < bookItems.Count; i++)
            {
                for (int q = 0; q < 3; q++)
                {
                    var quality = (ItemQuality)q;
                    if (!bookItems[i].Offers(quality)) continue;
                    var s = MakeScroll(bookItems[i], quality, anchors[bookShelfIndex], i);
                    if (booksOn >= 0) bookList.Add(s); else perShelf[bookShelfIndex].Add(s);   // one shelf only: they stand among the scrolls
                    _scrolls.Add(s);
                }
            }

            for (int i = 0; i < anchors.Count; i++) LayoutShelf(perShelf[i]);
            LayoutBooks(bookList);
        }

        static bool IsBook(ShopItemDefinition item) { return ShopStock.IsBook(item); }

        // The books stand side by side like on a real bookcase, filling the compartments evenly (left one first).
        void LayoutBooks(List<Scroll> list)
        {
            int n = list.Count;
            if (n == 0) return;

            float pitch = 0.05f;
            foreach (var b in list) pitch = Mathf.Max(pitch, b.width + bookGap);
            int comps = Mathf.Max(1, compartments);
            float gap = comps > 1 ? postGap : 0f;
            float cw = (shelfWidth - gap * (comps - 1)) / comps;
            int cap = Mathf.Max(1, Mathf.FloorToInt(cw * 0.9f / pitch));
            int perComp = Mathf.Max(1, Mathf.Min(cap, Mathf.CeilToInt(n / (float)comps)));
            int perRow = perComp * comps;
            int rows = Mathf.CeilToInt(n / (float)perRow);
            const float rowGap = 0.4f;

            for (int index = 0; index < n; index++)
            {
                int r = index / perRow;
                int inRow = Mathf.Min(perRow, n - r * perRow);
                int k = index % perRow;
                int c = k / perComp;
                int j = k % perComp;
                int cnt = Mathf.Min(perComp, inRow - c * perComp);
                float centre = -shelfWidth * 0.5f + cw * 0.5f + c * (cw + gap);
                var s = list[index];
                s.restPos = new Vector3(centre + (j - (cnt - 1) * 0.5f) * pitch, 0f, (r - (rows - 1) * 0.5f) * rowGap);
                s.root.localPosition = s.restPos;
                float yaw = ((index * 37) % 11 - 5) * 0.8f;                   // not quite straight, but the same every time
                s.root.localRotation = Quaternion.Euler(0f, yaw, 0f);
                s.phase = index * 1.7f;
            }
        }

        void LayoutShelf(List<Scroll> list)
        {
            int n = list.Count;
            if (n == 0) return;

            // compartments side by side, the scrolls fill them from the left: with a post in the middle, Normal and Magical go left and Legendary right
            int comps = Mathf.Max(1, compartments);
            float gap = comps > 1 ? postGap : 0f;
            float cw = (shelfWidth - gap * (comps - 1)) / comps;
            int fit = Mathf.Max(1, Mathf.FloorToInt((cw - scrollLength) / (scrollLength * 1.15f)) + 1);
            int cap = Mathf.Max(1, Mathf.Min(fit, perCompartment));
            int perRow = cap * comps;
            int rows = Mathf.CeilToInt(n / (float)perRow);
            const float rowGap = 0.26f;

            for (int r = 0; r < rows; r++)
            {
                int start = r * perRow;
                int inRow = Mathf.Min(perRow, n - start);
                int placed = 0;
                for (int c = 0; c < comps; c++)
                {
                    int cnt = Mathf.Min(cap, inRow - placed);
                    if (cnt <= 0) break;
                    float centre = -shelfWidth * 0.5f + cw * 0.5f + c * (cw + gap);
                    float spacing = cnt > 1 ? Mathf.Min(scrollSpacingMax, (cw - scrollLength) / (cnt - 1)) : 0f;
                    float x0 = centre - spacing * (cnt - 1) * 0.5f;
                    for (int k = 0; k < cnt; k++)
                    {
                        int index = start + placed + k;
                        var s = list[index];
                        s.restPos = new Vector3(x0 + k * spacing, 0f, (r - (rows - 1) * 0.5f) * rowGap);
                        s.root.localPosition = s.restPos;
                        float yaw = ((index * 37) % 11 - 5) * 1.4f;               // a little untidy, but the same every time
                        s.root.localRotation = Quaternion.Euler(0f, yaw, 0f);
                        s.phase = index * 1.7f;
                    }
                    placed += cnt;
                }
            }
        }

        Scroll MakeScroll(ShopItemDefinition item, ItemQuality quality, Transform anchor, int bookIndex)
        {
            var s = new Scroll { item = item, quality = quality, isBook = IsBook(item) };
            var root = new GameObject((s.isBook ? "Book_" : "Scroll_") + item.Id + "_" + quality);
            root.transform.SetParent(anchor, false);
            s.root = root.transform;

            var visual = new GameObject("Visual").transform;
            visual.SetParent(s.root, false);
            s.visual = visual;
            if (s.isBook)
            {
                GameObject model = item.arPrefab;
                if (model == null && bookModels != null && bookModels.Length > 0) model = bookModels[bookIndex % bookModels.Length];
                if (model != null) FitBook(visual, model); else BuildPlainBook(visual, item);
                AddBookBand(visual, item);
                Bounds bb;
                s.width = LocalBounds(visual, visual, out bb) ? bb.size.x : bookHeight * 0.4f;
            }
            else
            {
                GameObject model = item.arPrefab != null ? item.arPrefab : scrollModel;
                if (model != null) { FitModel(visual, model); AddSeal(visual, item); } else BuildPaperScroll(visual, item, quality);
            }

            s.aura = QualityAura.Attach(s.visual, ItemQualities.AsWeaponQuality(quality), true);
            return s;
        }

        void ClearScrolls()
        {
            foreach (var s in _scrolls)
            {
                if (s == null) continue;
                QualityAura.Detach(s.aura);
                s.aura = null;
                if (s.root != null) Destroy(s.root.gameObject);
            }
            _scrolls.Clear();
            _selected = null;
        }

        // a rolled paper from two cylinders and a seal
        void BuildPaperScroll(Transform visual, ShopItemDefinition item, ItemQuality quality)
        {
            var paper = new Color(0.93f, 0.88f, 0.72f);
            Color ribbon = RibbonColour(item);
            float d = 0.2f;
            Prim(PrimitiveType.Cylinder, visual, "Roll", new Vector3(0f, d * 0.5f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(d, scrollLength * 0.5f, d), paper);
            Prim(PrimitiveType.Cylinder, visual, "Ribbon", new Vector3(0f, d * 0.5f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(d * 1.12f, 0.05f, d * 1.12f), ribbon);
            Prim(PrimitiveType.Sphere, visual, "Seal", new Vector3(0f, d * 1.02f, 0f), Quaternion.identity, new Vector3(0.09f, 0.05f, 0.09f), SealColour(item));
        }

        // The scrolls are told apart by a coloured ribbon and wax seal (the item's picture is only shown in the info sheet).
        void AddSeal(Transform visual, ShopItemDefinition item)
        {
            Bounds b;
            if (!LocalBounds(visual, visual, out b)) return;
            Prim(PrimitiveType.Cube, visual, "Ribbon", b.center, Quaternion.identity,
                 new Vector3(Mathf.Max(0.03f, scrollLength * 0.09f), b.size.y * 1.10f, b.size.z * 1.10f), RibbonColour(item));
            Prim(PrimitiveType.Sphere, visual, "Seal", new Vector3(b.center.x, b.max.y + b.size.y * 0.05f, b.center.z), Quaternion.identity,
                 new Vector3(b.size.z * 0.9f, b.size.z * 0.45f, b.size.z * 0.9f), SealColour(item));
        }

        // Shielding blue, Empowerment orange, Regeneration green, Resurrection black with a golden seal; anything new gets a colour from its id.
        static Color RibbonColour(ShopItemDefinition item)
        {
            switch (item.effect)
            {
                case ItemEffectKind.DamageReduction: return new Color(0.20f, 0.42f, 0.85f);
                case ItemEffectKind.DamageBoost:     return new Color(0.92f, 0.40f, 0.10f);
                case ItemEffectKind.HealthRegen:     return new Color(0.22f, 0.68f, 0.30f);
                case ItemEffectKind.ResurrectHero:   return new Color(0.07f, 0.06f, 0.08f);
            }
            int h = 17;
            foreach (char ch in item.Id) h = h * 31 + ch;
            return Color.HSVToRGB(((h & 0x7fffffff) % 360) / 360f, 0.65f, 0.80f);
        }

        static Color SealColour(ShopItemDefinition item)
        {
            if (item.effect == ItemEffectKind.ResurrectHero) return new Color(0.93f, 0.74f, 0.20f);
            Color c = RibbonColour(item);
            return new Color(c.r * 0.65f, c.g * 0.65f, c.b * 0.65f);
        }

        // a model for every scroll: the longest side along the shelf, scaled to scrollLength, standing on the shelf
        void FitModel(Transform visual, GameObject model)
        {
            var m = Instantiate(model, visual);
            m.name = model.name;
            m.transform.localPosition = Vector3.zero;
            m.transform.localRotation = Quaternion.identity;
            foreach (var c in m.GetComponentsInChildren<Collider>()) Destroy(c);

            Bounds b;
            if (!LocalBounds(visual, m.transform, out b)) return;
            Vector3 sz = b.size;
            if (sz.z > sz.x && sz.z >= sz.y) m.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            else if (sz.y > sz.x && sz.y > sz.z) m.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            if (!LocalBounds(visual, m.transform, out b) || b.size.x < 1e-5f) return;

            m.transform.localScale = m.transform.localScale * (scrollLength / b.size.x);
            if (!LocalBounds(visual, m.transform, out b)) return;
            m.transform.localPosition += new Vector3(-b.center.x, -b.min.y, -b.center.z);
        }

        // A book model standing upright as it was made (the KayKit books stand: thin side along X, spine to the front or back),
        // scaled to bookHeight and standing on the shelf.
        void FitBook(Transform visual, GameObject model)
        {
            var m = Instantiate(model, visual);
            m.name = model.name;
            m.transform.localPosition = Vector3.zero;
            m.transform.localRotation = Quaternion.Euler(0f, bookYaw, 0f);
            foreach (var c in m.GetComponentsInChildren<Collider>()) Destroy(c);

            Bounds b;
            if (!LocalBounds(visual, m.transform, out b) || b.size.y < 1e-5f) return;
            m.transform.localScale = m.transform.localScale * (bookHeight / b.size.y);
            if (!LocalBounds(visual, m.transform, out b)) return;
            m.transform.localPosition += new Vector3(-b.center.x, -b.min.y, -b.center.z);
        }

        // no book model: a cover in the item's colour round a block of pages
        void BuildPlainBook(Transform visual, ShopItemDefinition item)
        {
            float h = bookHeight, t = h * 0.36f, w = h * 0.7f;
            Color c = RibbonColour(item);
            Prim(PrimitiveType.Cube, visual, "Cover", new Vector3(0f, h * 0.5f, 0f), Quaternion.Euler(0f, bookYaw, 0f), new Vector3(t, h, w), new Color(c.r * 0.6f, c.g * 0.6f, c.b * 0.6f));
            Prim(PrimitiveType.Cube, visual, "Pages", new Vector3(0f, h * 0.5f, 0f), Quaternion.Euler(0f, bookYaw, 0f), new Vector3(t * 0.82f, h * 0.94f, w * 1.02f), new Color(0.93f, 0.88f, 0.72f));
        }

        // Books are told apart like the scrolls: a band in the item's colour round the middle (seen on the spine and both covers).
        void AddBookBand(Transform visual, ShopItemDefinition item)
        {
            Bounds b;
            if (!LocalBounds(visual, visual, out b)) return;
            Prim(PrimitiveType.Cube, visual, "Band", new Vector3(b.center.x, b.min.y + b.size.y * 0.62f, b.center.z), Quaternion.identity,
                 new Vector3(b.size.x * 1.08f, Mathf.Max(0.03f, b.size.y * 0.08f), b.size.z * 1.04f), RibbonColour(item));
        }

        // the box around everything under 'content', measured in the local space of 'space'
        static bool LocalBounds(Transform space, Transform content, out Bounds bounds)
        {
            bounds = new Bounds();
            bool any = false;
            Matrix4x4 toSpace = space.worldToLocalMatrix;
            foreach (var mf in content.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                Matrix4x4 m = toSpace * mf.transform.localToWorldMatrix;
                Bounds mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + new Vector3((i & 1) == 0 ? -mb.extents.x : mb.extents.x,
                                                         (i & 2) == 0 ? -mb.extents.y : mb.extents.y,
                                                         (i & 4) == 0 ? -mb.extents.z : mb.extents.z);
                    Vector3 p = m.MultiplyPoint3x4(corner);
                    if (!any) { bounds = new Bounds(p, Vector3.zero); any = true; } else bounds.Encapsulate(p);
                }
            }
            return any;
        }

        // ------------------------------------------------------------------ selecting
        /// <summary>Selects the scroll of that item and quality (from outside: the quality chips of the screen).</summary>
        public void Select(ShopItemDefinition item, ItemQuality quality)
        {
            var s = Find(item, quality);
            if (s == null) return;
            SelectScroll(s);
        }

        /// <summary>Same item, another quality.</summary>
        public void SelectQuality(ItemQuality quality)
        {
            if (_selected == null) return;
            Select(_selected.item, quality);
        }

        public void Deselect()
        {
            _selected = null;
        }

        Scroll Find(ShopItemDefinition item, ItemQuality quality)
        {
            foreach (var s in _scrolls) if (s.item == item && s.quality == quality) return s;
            return null;
        }

        void SelectScroll(Scroll s)
        {
            _selected = s;
            s.hopT = 0.0001f;
            if (ScrollSelected != null) ScrollSelected(s.item, s.quality);
        }

        /// <summary>Something was bought (or tried): the till opens and the scroll hops. Call with the result of the purchase.</summary>
        public void PlayPurchase(PurchaseResult result)
        {
            if (result != PurchaseResult.Ok) return;
            if (_selected != null) _selected.hopT = 0.0001f;
            if (tillLid != null)
            {
                _lidT = 0f;
                GameEventSounds.Current.shopChestOpen.Play();   // the till chest swings open (the purchase sound itself comes from ShopService)
            }
        }

        // ------------------------------------------------------------------ every frame
        void Update()
        {
            AnimateScrolls();
            AnimateLid();

            Vector2 tap;
            if (!Interactive || !ARStagePlacer.TryGetTap(out tap)) return;
            if (BlockTap != null && BlockTap(tap)) return;
            HandleTap(tap);
        }

        void AnimateScrolls()
        {
            float dt = Time.deltaTime;
            float t = Time.time;
            foreach (var s in _scrolls)
            {
                if (s.root == null) continue;
                bool sel = s == _selected;
                s.lift = Mathf.Lerp(s.lift, sel ? selectedLift : 0f, 1f - Mathf.Exp(-10f * dt));
                float bob = sel ? Mathf.Sin(t * 3f + s.phase) * 0.03f : 0f;
                float hop = 0f;
                if (s.hopT > 0f)
                {
                    s.hopT += dt;
                    float u = s.hopT / 0.5f;
                    if (u >= 1f) s.hopT = 0f; else hop = Mathf.Sin(u * Mathf.PI) * 0.25f;
                }
                if (s.isBook)   // a book is pulled out towards the customer (it would go through the shelf above if it rose like a scroll)
                    s.root.localPosition = s.restPos + new Vector3(0f, s.lift * 0.15f + (bob + hop) * 0.3f, -s.lift);
                else
                    s.root.localPosition = s.restPos + Vector3.up * (s.lift + bob + hop);
                s.visual.localScale = Vector3.one * Mathf.Lerp(s.visual.localScale.x, sel ? 1.18f : 1f, 1f - Mathf.Exp(-12f * dt));
            }
        }

        void AnimateLid()
        {
            if (tillLid == null || _lidT < 0f) return;
            _lidT += Time.deltaTime;
            const float total = 0.9f;
            float u = _lidT / total;
            if (u >= 1f) { _lidT = -1f; tillLid.localRotation = _lidRest; return; }
            float open = u < 0.25f ? u / 0.25f : (u > 0.7f ? 1f - (u - 0.7f) / 0.3f : 1f);
            Vector3 axis = lidAxis.sqrMagnitude > 1e-6f ? lidAxis.normalized : Vector3.right;
            tillLid.localRotation = _lidRest * Quaternion.AngleAxis(lidOpenAngle * Mathf.SmoothStep(0f, 1f, open), axis);
        }

        // The tap goes to whatever is nearest the finger on the screen (scrolls are small, so no colliders are used).
        void HandleTap(Vector2 tap)
        {
            var cam = Camera.main;
            if (cam == null) return;
            float scrollRadius = Mathf.Max(70f, Screen.height * 0.045f);
            float keeperRadius = Mathf.Max(110f, Screen.height * 0.07f);

            Scroll best = null;
            float bestD = scrollRadius;
            foreach (var s in _scrolls)
            {
                if (s.root == null) continue;
                Vector3 world = s.visual.position + Vector3.up * (0.08f * Mathf.Abs(transform.lossyScale.y));
                Vector3 sp = cam.WorldToScreenPoint(world);
                if (sp.z <= 0f) continue;
                float d = Vector2.Distance(tap, new Vector2(sp.x, sp.y));
                if (d < bestD) { bestD = d; best = s; }
            }

            // the shopkeeper only wins when the finger is clearly on him and no scroll is closer
            if (Keeper != null && Keeper.HasModel)
            {
                Vector3 sp = cam.WorldToScreenPoint(Keeper.BodyCentre);
                if (sp.z > 0f)
                {
                    float d = Vector2.Distance(tap, new Vector2(sp.x, sp.y));
                    if (d < keeperRadius && (best == null || d < bestD * 0.6f)) { Keeper.Poke(); return; }
                }
            }

            if (best == null) return;
            if (best == _selected)
            {
                _selected = null;
                if (ScrollDeselected != null) ScrollDeselected();
                return;
            }
            SelectScroll(best);
        }

        // ------------------------------------------------------------------ the stall from plain shapes
        void BuildFallback()
        {
            if (Mathf.Abs(transform.localScale.x - 1f) < 0.001f) transform.localScale = Vector3.one * fallbackScale;

            var stone = new Color(0.36f, 0.34f, 0.33f);
            var wood = new Color(0.46f, 0.30f, 0.17f);
            var dark = new Color(0.28f, 0.18f, 0.11f);
            var gold = new Color(0.85f, 0.68f, 0.20f);

            // floor, counter (customer side is -Z, towards you) and the rack behind it
            Prim(PrimitiveType.Cube, transform, "Floor", new Vector3(0f, -0.1f, 2f), Quaternion.identity, new Vector3(7.2f, 0.2f, 6.6f), stone);
            Prim(PrimitiveType.Cube, transform, "Counter", new Vector3(0f, 0.5f, 0.4f), Quaternion.identity, new Vector3(6.4f, 1f, 0.9f), wood);
            Prim(PrimitiveType.Cube, transform, "CounterTop", new Vector3(0f, 1.04f, 0.4f), Quaternion.identity, new Vector3(6.7f, 0.1f, 1.15f), dark);

            Prim(PrimitiveType.Cube, transform, "RackBack", new Vector3(-0.8f, 1.5f, 4.2f), Quaternion.identity, new Vector3(4.2f, 3f, 0.2f), dark);
            Prim(PrimitiveType.Cube, transform, "RackPostL", new Vector3(-2.8f, 1.5f, 3.75f), Quaternion.identity, new Vector3(0.2f, 3f, 0.7f), wood);
            Prim(PrimitiveType.Cube, transform, "RackPostR", new Vector3(1.2f, 1.5f, 3.75f), Quaternion.identity, new Vector3(0.2f, 3f, 0.7f), wood);

            float[] plankY = { 2.25f, 1.4f, 0.55f };
            var anchors = new Transform[plankY.Length];
            for (int i = 0; i < plankY.Length; i++)
            {
                Prim(PrimitiveType.Cube, transform, "Shelf" + i, new Vector3(-0.8f, plankY[i] - 0.04f, 3.75f), Quaternion.identity, new Vector3(3.9f, 0.08f, 0.7f), wood);
                var a = new GameObject("ShelfAnchor" + i).transform;
                a.SetParent(transform, false);
                a.localPosition = new Vector3(-0.8f, plankY[i], 3.75f);
                anchors[i] = a;
            }
            shelfAnchors = anchors;
            shelfWidth = 3.4f;

            // the shopkeeper behind the counter, facing the customer
            var slot = new GameObject("KeeperSlot").transform;
            slot.SetParent(transform, false);
            slot.localPosition = new Vector3(2.3f, 0f, 1.7f);
            slot.localRotation = Quaternion.Euler(0f, 180f, 0f);
            keeperSlot = slot;

            // the till on the counter: a chest with a lid that swings on its back edge
            var till = new GameObject("Till").transform;
            till.SetParent(transform, false);
            till.localPosition = new Vector3(-2.4f, 1.09f, 0.4f);
            Prim(PrimitiveType.Cube, till, "TillBody", new Vector3(0f, 0.25f, 0f), Quaternion.identity, new Vector3(1.1f, 0.5f, 0.7f), dark);
            var hinge = new GameObject("TillLid").transform;
            hinge.SetParent(till, false);
            hinge.localPosition = new Vector3(0f, 0.5f, 0.35f);
            Prim(PrimitiveType.Cube, hinge, "Lid", new Vector3(0f, 0.07f, -0.35f), Quaternion.identity, new Vector3(1.14f, 0.14f, 0.74f), gold);
            tillLid = hinge;
            lidOpenAngle = 70f;
            lidAxis = Vector3.right;

            // the ones that make it look lived-in
            Prim(PrimitiveType.Cylinder, transform, "BarrelL", new Vector3(-3.3f, 0.7f, 2.6f), Quaternion.identity, new Vector3(1f, 0.7f, 1f), dark);
            Prim(PrimitiveType.Cylinder, transform, "BarrelR", new Vector3(3.0f, 0.7f, 3.4f), Quaternion.identity, new Vector3(1f, 0.7f, 1f), dark);
            Prim(PrimitiveType.Cube, transform, "Crate", new Vector3(3.0f, 0.45f, 2.9f), Quaternion.Euler(0f, 18f, 0f), new Vector3(0.9f, 0.9f, 0.9f), wood);
        }

        GameObject Prim(PrimitiveType type, Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 scale, Color colour)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = NewMaterial(colour);
            return go;
        }

        Material NewMaterial(Color c)
        {
            if (_template == null)
            {
                var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _template = probe.GetComponent<Renderer>().sharedMaterial;   // whatever material the render pipeline gives a new primitive
                Destroy(probe);
            }
            var m = new Material(_template);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            _materials.Add(m);
            return m;
        }
    }
}

// File: Assets/Scripts/Game/ArShop/ArVaultStage.cs
using System;
using System.Collections.Generic;
using AR;
using Economy;
using TMPro;
using UnityEngine;
using Weaponary;

namespace Game
{
    /// <summary>
    /// The AR Inventory: a treasure table on the real table, showing off what the player owns. Showcase only (nothing is bought or used here).
    ///  - every scroll the player owns lies on the front of the table, every book stands at the back: one per item and quality, with its
    ///    quality glow and a floating "x3" for how many,
    ///  - coin stacks at the left end that grow with the Gold, beside an open chest on the ground,
    ///  - gems at the right end, one per Gem (up to a dozen).
    /// Tapping a scroll or book lifts it and raises ItemSelected (the screen sheet in ShopUI.Vault shows it); tapping it again puts it back.
    ///
    /// The prefab made by Tools > Kaiju > Shop > Set Up AR Inventory only carries this component with its model fields filled in; the table is laid
    /// out here, in code, every time it opens (so it always matches the save). Any model left empty is made from simple shapes instead.
    /// Distances below are in the table's own units (a KayKit model unit, before the root is scaled down).
    /// </summary>
    public sealed class ArVaultStage : MonoBehaviour
    {
        [Header("Models (the setup tool fills these; empty = simple shapes)")]
        [Tooltip("The table everything is laid out on (e.g. KayKit table_long). It is turned so its long side runs left to right and scaled to Table Length.")]
        public GameObject tableModel;
        [Tooltip("A chest that stands on the ground at the left end of the table (e.g. chest_gold).")]
        public GameObject chestModel;
        [Tooltip("Coin stacks from small to large (e.g. coin_stack_small, coin_stack_medium, coin_stack_large). More Gold, more (and bigger) stacks.")]
        public GameObject[] coinModels;
        [Tooltip("Gem models (e.g. Gem_Small, Gem_Medium, Gem_Large), used in turn: one gem per Gem owned, up to Max Gems.")]
        public GameObject[] gemModels;
        [Tooltip("A model for every scroll (e.g. map_rolled). An item's own AR Prefab wins.")]
        public GameObject scrollModel;
        [Tooltip("Models for the books, used in turn (e.g. book_brown, book_grey, book_tan). An item's own AR Prefab wins.")]
        public GameObject[] bookModels;
        [Tooltip("Optional: something on the table between the items and the coins (e.g. candle_triple).")]
        public GameObject candleModel;

        [Header("Sizes (table units)")]
        [Tooltip("Scale of the whole table on the real one when the root is not scaled (0.1 = a 1-unit-high table is 10 cm high).")]
        public float stageScale = 0.1f;
        [Tooltip("Length of the table, left to right.")]
        public float tableLength = 5f;
        [Tooltip("Length of a scroll.")]
        public float scrollLength = 0.45f;
        [Tooltip("Room between two scrolls (they lie pointing at you).")]
        public float scrollPitch = 0.27f;
        [Tooltip("Height of a standing book.")]
        public float bookHeight = 0.5f;
        [Tooltip("Room between two books.")]
        public float bookGap = 0.06f;
        [Tooltip("Turns every book around its upright axis, in degrees. Use 180 if the books show their pages instead of their spines.")]
        public float bookYaw = 0f;
        [Tooltip("How high a tapped item lifts.")]
        public float selectedLift = 0.25f;
        [Tooltip("Height of a coin stack.")]
        public float coinHeight = 0.28f;
        [Tooltip("Size of one gem.")]
        public float gemSize = 0.16f;
        [Tooltip("The most gems shown (one per Gem owned).")]
        public int maxGems = 12;

        [Header("Labels")]
        public Color countColour = new Color(1f, 0.82f, 0.25f, 1f);
        public Color gemColour = new Color(0.40f, 0.70f, 1f, 1f);

        /// <summary>An item was tapped (it lifts).</summary>
        public event Action<ShopItemDefinition, ItemQuality> ItemSelected;
        /// <summary>The lifted item was tapped again (nothing is lifted now).</summary>
        public event Action ItemDeselected;
        /// <summary>The screen's test of "this point is on the sheet or a button": taps there are not taps on the table.</summary>
        public Func<Vector2, bool> BlockTap;

        // Gold amounts at which one more coin stack appears.
        static readonly int[] CoinSteps = { 1, 100, 300, 750, 1500, 3000, 6000, 12000, 25000 };

        sealed class Piece
        {
            public ShopItemDefinition item;
            public ItemQuality quality;
            public bool isBook;
            public float width;
            public Transform root, visual;
            public Vector3 restPos;
            public float lift, phase;
            public QualityAura aura;
        }

        readonly List<Piece> _pieces = new List<Piece>();
        readonly List<Transform> _labels = new List<Transform>();
        readonly List<Transform> _gems = new List<Transform>();
        readonly List<Material> _materials = new List<Material>();
        Piece _selected;
        float _top, _depth, _centreZ;
        bool _opened;
        static Material _template;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _template = null; }

        // ------------------------------------------------------------------ start
        /// <summary>Puts the table where the hub stage stands, facing the camera, and lays it out. Null when the table is not placed yet.</summary>
        public static ArVaultStage Begin(ARStagePlacer placer, ArVaultStage prefab)
        {
            if (placer == null || !placer.HasPlacement) return null;
            Vector3 point = placer.StageOrigin;
            Vector3 dir = Vector3.forward;
            var cam = Camera.main;
            if (cam != null)
            {
                dir = point - cam.transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude < 1e-4f) { dir = cam.transform.forward; dir.y = 0f; }
                if (dir.sqrMagnitude < 1e-4f) dir = Vector3.forward;
            }
            Quaternion rot = Quaternion.LookRotation(dir.normalized, Vector3.up);   // +Z away from you, like every stage

            GameObject go;
            if (prefab != null) go = placer.InstantiateAt(prefab.gameObject, point, rot);
            else
            {
                var template = new GameObject("ArInventory");
                template.AddComponent<ArVaultStage>();
                go = placer.InstantiateAt(template, point, rot);
                Destroy(template);
            }
            if (go == null) return null;
            go.name = "ArInventory";
            var stage = go.GetComponent<ArVaultStage>();
            if (stage == null)
            {
                Debug.LogError("[Inventory] The AR Inventory prefab has no ArVaultStage component on its root.", prefab);
                Destroy(go);
                return null;
            }
            stage.Open();
            return stage;
        }

        void Open()
        {
            if (_opened) return;
            _opened = true;
            if (Mathf.Abs(transform.localScale.x - 1f) < 0.001f) transform.localScale = Vector3.one * stageScale;

            BuildTable();
            var owned = Inventory.All();
            var scrolls = new List<Piece>();
            var books = new List<Piece>();
            int bookIndex = 0;
            foreach (var o in owned)
            {
                bool isBook = o.item.category == ShopCategory.Books;
                var p = MakePiece(o.item, o.quality, isBook, isBook ? bookIndex++ : 0);
                (isBook ? books : scrolls).Add(p);
                _pieces.Add(p);
                AddLabel(p.root, "x" + o.count, isBook ? bookHeight + 0.18f : 0.32f, 0.5f, countColour);
            }

            float half = tableLength * 0.5f;
            float left = -half + 1.0f, right = half - 1.0f;                  // the ends belong to the coins and the gems
            LayoutRow(scrolls, left, right, _centreZ - _depth * 0.28f, -1f, scrollPitch, 0.5f);
            LayoutRow(books, left, right, _centreZ + _depth * 0.22f, 1f, -1f, 0.34f);

            BuildCoins(new Vector3(-half + 0.5f, _top, _centreZ));
            BuildGems(new Vector3(half - 0.5f, _top, _centreZ));
            if (candleModel != null) PutModel(candleModel, transform, new Vector3(-half + 0.5f, _top, _centreZ + _depth * 0.3f), 0.35f, 0f);
        }

        void OnDestroy()
        {
            foreach (var p in _pieces) { QualityAura.Detach(p.aura); p.aura = null; }
            _pieces.Clear();
            foreach (var m in _materials) if (m != null) Destroy(m);
            _materials.Clear();
        }

        // ------------------------------------------------------------------ the table and the chest
        void BuildTable()
        {
            _centreZ = 0.6f;
            if (tableModel != null)
            {
                var t = Instantiate(tableModel, transform);
                t.name = "Table";
                StripColliders(t);
                t.transform.localPosition = Vector3.zero;
                t.transform.localRotation = Quaternion.identity;
                Bounds b;
                if (LocalBounds(transform, t.transform, out b))
                {
                    if (b.size.z > b.size.x) { t.transform.localRotation = Quaternion.Euler(0f, 90f, 0f); LocalBounds(transform, t.transform, out b); }
                    if (b.size.x > 1e-4f) t.transform.localScale *= tableLength / b.size.x;
                    LocalBounds(transform, t.transform, out b);
                    t.transform.localPosition += new Vector3(-b.center.x, -b.min.y, _centreZ - b.center.z);
                    LocalBounds(transform, t.transform, out b);
                    _top = b.max.y;
                    _depth = b.size.z;
                }
            }
            else
            {
                var wood = new Color(0.46f, 0.30f, 0.17f);
                var dark = new Color(0.30f, 0.19f, 0.11f);
                _top = 1f; _depth = 2f;
                Prim(PrimitiveType.Cube, transform, "TableTop", new Vector3(0f, _top - 0.06f, _centreZ), Quaternion.identity, new Vector3(tableLength, 0.12f, _depth), wood);
                float lx = tableLength * 0.5f - 0.2f, lz = _depth * 0.5f - 0.2f;
                foreach (var c in new[] { new Vector2(-lx, -lz), new Vector2(lx, -lz), new Vector2(-lx, lz), new Vector2(lx, lz) })
                    Prim(PrimitiveType.Cube, transform, "Leg", new Vector3(c.x, (_top - 0.12f) * 0.5f, _centreZ + c.y), Quaternion.identity, new Vector3(0.16f, _top - 0.12f, 0.16f), dark);
            }
            if (_depth < 0.8f) _depth = 0.8f;

            // the chest beside the table, on the ground, turned a little towards you
            Vector3 chestAt = new Vector3(-tableLength * 0.5f - 0.75f, 0f, _centreZ);
            if (chestModel != null) PutModel(chestModel, transform, chestAt, 0.9f, 160f);
            else
            {
                var dark = new Color(0.30f, 0.19f, 0.11f);
                Prim(PrimitiveType.Cube, transform, "Chest", chestAt + new Vector3(0f, 0.3f, 0f), Quaternion.Euler(0f, 20f, 0f), new Vector3(1f, 0.6f, 0.7f), dark);
                Prim(PrimitiveType.Cube, transform, "ChestGold", chestAt + new Vector3(0f, 0.62f, 0f), Quaternion.Euler(0f, 20f, 0f), new Vector3(0.9f, 0.06f, 0.6f), new Color(0.95f, 0.75f, 0.2f));
            }
        }

        // ------------------------------------------------------------------ scrolls and books
        Piece MakePiece(ShopItemDefinition item, ItemQuality quality, bool isBook, int bookIndex)
        {
            var p = new Piece { item = item, quality = quality, isBook = isBook };
            p.root = new GameObject((isBook ? "Book_" : "Scroll_") + item.Id + "_" + quality).transform;
            p.root.SetParent(transform, false);
            p.visual = new GameObject("Visual").transform;
            p.visual.SetParent(p.root, false);

            if (isBook)
            {
                GameObject model = item.arPrefab;
                if (model == null && bookModels != null && bookModels.Length > 0) model = bookModels[bookIndex % bookModels.Length];
                if (model != null) FitBook(p.visual, model); else BuildPlainBook(p.visual, item);
                AddBand(p.visual, item, false);
                Bounds bb;
                p.width = LocalBounds(p.visual, p.visual, out bb) ? bb.size.x : bookHeight * 0.4f;
            }
            else
            {
                GameObject model = item.arPrefab != null ? item.arPrefab : scrollModel;
                if (model != null) { FitScroll(p.visual, model); AddBand(p.visual, item, true); }
                else BuildPaperScroll(p.visual, item);
                p.width = scrollPitch;
                p.visual.localRotation = Quaternion.Euler(0f, 90f, 0f);    // the scroll points at you, so many fit side by side
            }
            p.aura = QualityAura.Attach(p.visual, ItemQualities.AsWeaponQuality(quality), true);
            return p;
        }

        // Lays pieces side by side between left and right; extra rows go towards the middle of the table (zStep -1 = front row first, +1 = back row first).
        void LayoutRow(List<Piece> list, float left, float right, float z0, float zStep, float pitch, float rowGap)
        {
            int n = list.Count;
            if (n == 0) return;
            if (pitch <= 0f) { pitch = 0.05f; foreach (var p in list) pitch = Mathf.Max(pitch, p.width + bookGap); }
            float width = Mathf.Max(pitch, right - left);
            int perRow = Mathf.Max(1, Mathf.FloorToInt(width / pitch));
            float mid = (left + right) * 0.5f;
            for (int i = 0; i < n; i++)
            {
                int row = i / perRow;
                int inRow = Mathf.Min(perRow, n - row * perRow);
                int k = i % perRow;
                var p = list[i];
                p.restPos = new Vector3(mid + (k - (inRow - 1) * 0.5f) * pitch, _top, z0 - zStep * row * rowGap);
                p.root.localPosition = p.restPos;
                p.root.localRotation = Quaternion.Euler(0f, ((i * 37) % 11 - 5) * 1.2f, 0f);   // a little untidy, the same every time
                p.phase = i * 1.7f;
            }
        }

        void FitScroll(Transform visual, GameObject model)
        {
            var m = Instantiate(model, visual);
            m.name = model.name;
            StripColliders(m);
            m.transform.localPosition = Vector3.zero;
            m.transform.localRotation = Quaternion.identity;
            Bounds b;
            if (!LocalBounds(visual, m.transform, out b)) return;
            Vector3 sz = b.size;
            if (sz.z > sz.x && sz.z >= sz.y) m.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            else if (sz.y > sz.x && sz.y > sz.z) m.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            if (!LocalBounds(visual, m.transform, out b) || b.size.x < 1e-5f) return;
            m.transform.localScale *= scrollLength / b.size.x;
            if (!LocalBounds(visual, m.transform, out b)) return;
            m.transform.localPosition += new Vector3(-b.center.x, -b.min.y, -b.center.z);
        }

        void FitBook(Transform visual, GameObject model)
        {
            var m = Instantiate(model, visual);
            m.name = model.name;
            StripColliders(m);
            m.transform.localPosition = Vector3.zero;
            m.transform.localRotation = Quaternion.Euler(0f, bookYaw, 0f);
            Bounds b;
            if (!LocalBounds(visual, m.transform, out b) || b.size.y < 1e-5f) return;
            m.transform.localScale *= bookHeight / b.size.y;
            if (!LocalBounds(visual, m.transform, out b)) return;
            m.transform.localPosition += new Vector3(-b.center.x, -b.min.y, -b.center.z);
        }

        void BuildPaperScroll(Transform visual, ShopItemDefinition item)
        {
            float d = 0.2f;
            Prim(PrimitiveType.Cylinder, visual, "Roll", new Vector3(0f, d * 0.5f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(d, scrollLength * 0.5f, d), new Color(0.93f, 0.88f, 0.72f));
            Prim(PrimitiveType.Cylinder, visual, "Ribbon", new Vector3(0f, d * 0.5f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(d * 1.12f, 0.05f, d * 1.12f), ItemColour(item));
        }

        void BuildPlainBook(Transform visual, ShopItemDefinition item)
        {
            float h = bookHeight, t = h * 0.36f, w = h * 0.7f;
            Color c = ItemColour(item);
            Prim(PrimitiveType.Cube, visual, "Cover", new Vector3(0f, h * 0.5f, 0f), Quaternion.Euler(0f, bookYaw, 0f), new Vector3(t, h, w), new Color(c.r * 0.6f, c.g * 0.6f, c.b * 0.6f));
            Prim(PrimitiveType.Cube, visual, "Pages", new Vector3(0f, h * 0.5f, 0f), Quaternion.Euler(0f, bookYaw, 0f), new Vector3(t * 0.82f, h * 0.94f, w * 1.02f), new Color(0.93f, 0.88f, 0.72f));
        }

        // A band in the item's colour, so two scrolls (or books) can be told apart (the same colours as the shop's ribbons).
        void AddBand(Transform visual, ShopItemDefinition item, bool scroll)
        {
            Bounds b;
            if (!LocalBounds(visual, visual, out b)) return;
            if (scroll)
                Prim(PrimitiveType.Cube, visual, "Ribbon", b.center, Quaternion.identity,
                     new Vector3(Mathf.Max(0.03f, scrollLength * 0.09f), b.size.y * 1.1f, b.size.z * 1.1f), ItemColour(item));
            else
                Prim(PrimitiveType.Cube, visual, "Band", new Vector3(b.center.x, b.min.y + b.size.y * 0.62f, b.center.z), Quaternion.identity,
                     new Vector3(b.size.x * 1.08f, Mathf.Max(0.03f, b.size.y * 0.08f), b.size.z * 1.04f), ItemColour(item));
        }

        static Color ItemColour(ShopItemDefinition item)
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

        // ------------------------------------------------------------------ Gold and Gems
        void BuildCoins(Vector3 centre)
        {
            int gold = Wallet.Gold;
            int stacks = 0;
            foreach (int step in CoinSteps) if (gold >= step) stacks++;
            for (int i = 0; i < stacks; i++)
            {
                // a little heap: the first stack in the middle, the others round it, bigger ones later
                float a = i * 2.4f, r = i == 0 ? 0f : 0.18f + 0.07f * i;
                Vector3 at = centre + new Vector3(Mathf.Cos(a) * r * 0.8f, 0f, Mathf.Sin(a) * r);
                float h = coinHeight * (0.7f + 0.1f * Mathf.Min(i, 6));
                GameObject model = coinModels != null && coinModels.Length > 0 ? coinModels[Mathf.Min(coinModels.Length - 1, i * coinModels.Length / Mathf.Max(1, CoinSteps.Length))] : null;
                if (model != null) PutModel(model, transform, at, h, i * 47f);
                else Prim(PrimitiveType.Cylinder, transform, "Coins", at + new Vector3(0f, h * 0.5f, 0f), Quaternion.identity, new Vector3(0.16f, h * 0.5f, 0.16f), new Color(0.95f, 0.75f, 0.2f));
            }
            AddLabel(transform, gold.ToString("N0") + " Gold", centre.y + coinHeight * 1.6f + 0.2f, 1.2f, countColour, new Vector3(centre.x, 0f, centre.z));
        }

        void BuildGems(Vector3 centre)
        {
            int gems = GemWallet.Gems;
            int shown = Mathf.Min(Mathf.Max(0, maxGems), gems);
            for (int i = 0; i < shown; i++)
            {
                float a = i * 2.4f, r = i == 0 ? 0f : 0.12f + 0.05f * i;
                Vector3 at = centre + new Vector3(Mathf.Cos(a) * r * 0.8f, 0f, Mathf.Sin(a) * r);
                GameObject model = gemModels != null && gemModels.Length > 0 ? gemModels[i % gemModels.Length] : null;
                Transform g;
                if (model != null) g = PutModel(model, transform, at, gemSize, i * 61f);
                else g = Prim(PrimitiveType.Cube, transform, "Gem", at + new Vector3(0f, gemSize * 0.6f, 0f), Quaternion.Euler(45f, i * 61f, 45f), Vector3.one * gemSize * 0.7f, GemColour(i)).transform;
                if (g != null) _gems.Add(g);
            }
            if (gems > 0)
                AddLabel(transform, gems.ToString("N0") + (gems == 1 ? " Gem" : " Gems"), centre.y + gemSize + 0.4f, 1.2f, gemColour, new Vector3(centre.x, 0f, centre.z));
        }

        static Color GemColour(int i)
        {
            return BossDifficulties.Colour((BossDifficulty)(i % 3));
        }

        // ------------------------------------------------------------------ floating labels (always turned to the camera)
        void AddLabel(Transform parent, string text, float height, float width, Color colour, Vector3 offset = default(Vector3))
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = offset + Vector3.up * height;
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.color = colour;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.rectTransform.sizeDelta = new Vector2(width, width * 0.32f);
            tmp.enableAutoSizing = true;                    // the text fills its little box, whatever the font's point size means in metres
            tmp.fontSizeMin = 0.05f;
            tmp.fontSizeMax = 40f;
            _labels.Add(go.transform);
        }

        // ------------------------------------------------------------------ every frame
        void Update()
        {
            AnimatePieces();
            Vector2 tap;
            if (!ARStagePlacer.TryGetTap(out tap)) return;
            if (BlockTap != null && BlockTap(tap)) return;
            HandleTap(tap);
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            foreach (var l in _labels)
            {
                if (l == null) continue;
                Vector3 look = l.position - cam.transform.position;
                if (look.sqrMagnitude > 1e-6f) l.rotation = Quaternion.LookRotation(look, Vector3.up);
            }
        }

        void AnimatePieces()
        {
            float dt = Time.deltaTime, t = Time.time;
            foreach (var p in _pieces)
            {
                if (p.root == null) continue;
                bool sel = p == _selected;
                p.lift = Mathf.Lerp(p.lift, sel ? selectedLift : 0f, 1f - Mathf.Exp(-10f * dt));
                float bob = sel ? Mathf.Sin(t * 3f + p.phase) * 0.03f : 0f;
                p.root.localPosition = p.restPos + Vector3.up * (p.lift + bob);
                p.visual.localScale = Vector3.one * Mathf.Lerp(p.visual.localScale.x, sel ? 1.18f : 1f, 1f - Mathf.Exp(-12f * dt));
            }
            for (int i = 0; i < _gems.Count; i++)
                if (_gems[i] != null) _gems[i].Rotate(0f, (20f + 4f * (i % 3)) * dt, 0f, Space.Self);   // a slow turn, so they catch the light
        }

        void HandleTap(Vector2 tap)
        {
            var cam = Camera.main;
            if (cam == null) return;
            float radius = Mathf.Max(70f, Screen.height * 0.045f);
            Piece best = null;
            float bestD = radius;
            foreach (var p in _pieces)
            {
                if (p.root == null) continue;
                Vector3 sp = cam.WorldToScreenPoint(p.visual.position + Vector3.up * (0.1f * Mathf.Abs(transform.lossyScale.y)));
                if (sp.z <= 0f) continue;
                float d = Vector2.Distance(tap, new Vector2(sp.x, sp.y));
                if (d < bestD) { bestD = d; best = p; }
            }
            if (best == null) return;
            if (best == _selected)
            {
                _selected = null;
                if (ItemDeselected != null) ItemDeselected();
                return;
            }
            _selected = best;
            if (ItemSelected != null) ItemSelected(best.item, best.quality);
        }

        // ------------------------------------------------------------------ helpers
        // A model standing on 'at' (its underside there), scaled so its height is 'height', turned by yaw.
        Transform PutModel(GameObject model, Transform parent, Vector3 at, float height, float yaw)
        {
            var m = Instantiate(model, parent);
            m.name = model.name;
            StripColliders(m);
            m.transform.localPosition = Vector3.zero;
            m.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Bounds b;
            if (LocalBounds(parent, m.transform, out b) && b.size.y > 1e-5f)
            {
                m.transform.localScale *= height / b.size.y;
                LocalBounds(parent, m.transform, out b);
                m.transform.localPosition += new Vector3(at.x - b.center.x, at.y - b.min.y, at.z - b.center.z);
            }
            else m.transform.localPosition = at;
            return m.transform;
        }

        static void StripColliders(GameObject go)
        {
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
        }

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
                _template = probe.GetComponent<Renderer>().sharedMaterial;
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

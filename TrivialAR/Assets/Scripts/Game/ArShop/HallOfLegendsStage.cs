// File: Assets/Scripts/Game/ArShop/HallOfLegendsStage.cs
using System;
using System.Collections.Generic;
using AR;
using Combat;
using Fighters;
using TMPro;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The Hall of Legends on the table: a stone floor, a semicircle of stone pedestals with its open side towards the player, and on every
    /// pedestal the marble statue(s) of one archetype package (both Farmers share one). Tapping a statue or its pedestal selects the whole package:
    /// the pedestal glows, PackageSelected tells the screen, and its statues wake: the marble cracks off, they step down, walk to the presentation
    /// area and kneel in front of the player (LegendStatue). Selecting another package sends them back to their pedestal, where they turn to
    /// stone again.
    ///
    /// Everything is laid out here, in code, from HallOfLegendsData, in hall units (one KayKit model unit); the root is then scaled down by the
    /// asset's Stage Scale. The hall's local space: origin = the middle of the semicircle, +Z = away from the player, +X = the player's right.
    /// When the visible packages do not fit in one semicircle (Max Packages Per Group, Max Arc Radius) they are split into groups that the
    /// screen's arrows step through; only the group on show is built.
    /// The editor preview scene uses the same class (HallOfLegendsPreview), so what you see there is what the game builds.
    /// </summary>
    public sealed class HallOfLegendsStage : MonoBehaviour
    {
        const float FloorTop = 0.03f;
        const float GlowMargin = 0.6f;

        /// <summary>A package was selected (tapped). Null = nothing is selected any more (a new group).</summary>
        public event Action<LegendPackage> PackageSelected;
        /// <summary>The group on show changed: index and count.</summary>
        public event Action<int, int> GroupChanged;
        /// <summary>The screen's test of "this point is on a button or the sheet": taps there are not taps on the hall.</summary>
        public Func<Vector2, bool> BlockTap;

        public HallOfLegendsData Data { get; private set; }
        public int Group { get; private set; }
        public int GroupCount { get { return _groups.Count; } }
        public int PackageCount { get { return _packages.Count; } }
        public float Radius { get; private set; }
        public LegendPackage Selected { get { return _selected != null ? _selected.package : null; } }
        public IList<LegendPackage> GroupPackages { get { return Group < _groups.Count ? _groups[Group].AsReadOnly() : new List<LegendPackage>().AsReadOnly(); } }

        sealed class Node
        {
            public LegendPackage package;
            public Transform root;
            public float width, depth, height, reach;
            public readonly List<LegendStatue> statues = new List<LegendStatue>();
            public Renderer glow;
            public float glowLevel;
        }

        List<LegendPackage> _packages = new List<LegendPackage>();
        readonly List<List<LegendPackage>> _groups = new List<List<LegendPackage>>();
        readonly List<Node> _nodes = new List<Node>();
        readonly List<Material> _materials = new List<Material>();
        MaterialPropertyBlock _block;
        Transform _content;
        Node _selected;
        Material _statueMat, _stoneMat, _glowMat;

        // stone chips flying off a statue as it breaks free (or settles back)
        struct Chip { public Transform t; public Vector3 v, spin, size; public float life; public bool dust; }
        readonly List<Chip> _chips = new List<Chip>();

        // the speech bubble over the kneeling legend (one for the hall, made when first needed)
        static readonly Color BubblePaper = new Color(1f, 0.97f, 0.88f, 1f), BubbleInk = new Color(0.16f, 0.11f, 0.08f, 1f);
        ShopBubble _bubble;
        LegendStatue _speaker;
        // the heroes' lines after they kneel: one after the other (a pair takes turns), then Murray's comment
        Node _speechNode;
        readonly List<LegendStatue> _speechOrder = new List<LegendStatue>();
        int _speechIndex;
        float _speechNextAt;
        float _floorRadius;

        /// <summary>Murray, the curator (null when the hall has him switched off, or before AddMurray).</summary>
        public HallMurray Murray { get; private set; }
        Vector3 _speakerTop;     // the top of the speaker's head, in its own Root space
        float _bubbleLift;
        static Material _fallbackTemplate;

        static readonly int HallMatrixId = Shader.PropertyToID("_KaijuHallWorldToLocal");
        static readonly int HallSpaceId = Shader.PropertyToID("_KaijuHallSpace");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        static readonly int EdgeId = Shader.PropertyToID("_Edge");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _fallbackTemplate = null; }

        // ------------------------------------------------------------------ start
        /// <summary>Puts the hall where the hub stage stands, its open side towards the camera, and builds the first group. Null when the table
        /// is not placed yet or nothing is on show.</summary>
        public static HallOfLegendsStage Begin(ARStagePlacer placer, HallOfLegendsData data, ExpansionCharacters expansion)
        {
            if (placer == null || !placer.HasPlacement || data == null) return null;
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

            var template = new GameObject("HallOfLegends");
            template.AddComponent<HallOfLegendsStage>();
            var go = placer.InstantiateAt(template, point, rot);
            Destroy(template);
            if (go == null) return null;
            go.name = "HallOfLegends";
            go.transform.localScale = Vector3.one * data.stageScale;
            var stage = go.GetComponent<HallOfLegendsStage>();
            stage.Open(data, expansion, data.EffectivePreview, 0);
            if (stage.PackageCount == 0) { Destroy(go); return null; }
            return stage;
        }

        /// <summary>Shows the packages visible in this mode, starting with the given group. Safe to call again (everything is rebuilt).</summary>
        public void Open(HallOfLegendsData data, ExpansionCharacters expansion, LegendPreviewMode mode, int group)
        {
            Data = data;
            _packages = data != null ? data.Visible(expansion, mode) : new List<LegendPackage>();
            SplitIntoGroups();
            Group = Mathf.Clamp(group, 0, Mathf.Max(0, _groups.Count - 1));
            BuildGroup();
            if (GroupChanged != null) GroupChanged(Group, _groups.Count);
        }

        /// <summary>The arrows: the next (+1) or previous (-1) group, round and round.</summary>
        public void StepGroup(int delta)
        {
            if (_groups.Count <= 1) return;
            Group = ((Group + delta) % _groups.Count + _groups.Count) % _groups.Count;
            BuildGroup();
            if (GroupChanged != null) GroupChanged(Group, _groups.Count);
        }

        void OnDestroy()
        {
            ClearContent();
            foreach (var m in _materials) LegendStatue.Kill(m);
            _materials.Clear();
            Shader.SetGlobalFloat(HallSpaceId, 0f);
        }

        // ------------------------------------------------------------------ groups and the semicircle
        // Normal-sized legends and large ones never share a group: the normal ones come first, then the large ones. Each size fills its
        // groups in order while the packages still fit: at most Max Packages Per Group, and the pedestals (with their gaps) within the arc
        // angle at the largest radius allowed (too many of one size simply spill into another group of that size).
        void SplitIntoGroups()
        {
            _groups.Clear();
            var normal = new List<LegendPackage>();
            var large = new List<LegendPackage>();
            foreach (var p in _packages) (p.HasLarge ? large : normal).Add(p);
            FillGroups(normal);
            FillGroups(large);
        }

        void FillGroups(List<LegendPackage> packages)
        {
            var current = new List<LegendPackage>();
            foreach (var p in packages)
            {
                current.Add(p);
                float r;
                bool fits = current.Count <= Mathf.Max(1, Data.maxPackagesPerGroup) && RadiusFor(current, out r);
                if (!fits && current.Count > 1)
                {
                    current.RemoveAt(current.Count - 1);
                    _groups.Add(current);
                    current = new List<LegendPackage> { p };
                }
            }
            if (current.Count > 0) _groups.Add(current);
        }

        // The smallest radius (from the minimum up, or the fixed one) at which these pedestals fit inside the arc angle without touching:
        // each pedestal takes the angle its front corners need, the gaps are measured along the front edge.
        bool RadiusFor(List<LegendPackage> list, out float radius)
        {
            float arc = Mathf.Max(10f, Data.arcAngle) * Mathf.Deg2Rad;
            float maxDepth = 0f;
            foreach (var p in list) maxDepth = Mathf.Max(maxDepth, Data.DepthOf(p) + 0.15f);
            float clear = PresentationClearance() + maxDepth * 0.5f;

            if (Data.arcRadius > 0f)
            {
                radius = Mathf.Max(Data.arcRadius, clear);
                return AngleNeeded(list, radius) <= arc + 1e-4f || list.Count == 1;
            }
            float r = Mathf.Max(Data.minArcRadius, clear);
            float max = Mathf.Max(r, Data.maxArcRadius);
            for (; r <= max + 1e-4f; r += 0.1f)
                if (AngleNeeded(list, r) <= arc) { radius = r; return true; }
            radius = max;
            return list.Count == 1;   // one package always fits (it stands in the middle)
        }

        float AngleNeeded(List<LegendPackage> list, float r)
        {
            float a = 0f, maxDepth = 0f;
            foreach (var p in list)
            {
                float d = Data.DepthOf(p) + 0.15f;
                maxDepth = Mathf.Max(maxDepth, d);
                a += 2f * Mathf.Atan2((Data.WidthOf(p) + 0.15f) * 0.5f, Mathf.Max(0.1f, r - d * 0.5f));
            }
            float front = Mathf.Max(0.1f, r - maxDepth * 0.5f);
            a += (list.Count - 1) * Data.pedestalSpacing / front;
            return a;
        }

        // How far the presentation area reaches from the middle (plus a little room), so no pedestal stands in it.
        float PresentationClearance()
        {
            Vector2 c = Data.presentationCentre, s = Data.presentationSize * 0.5f;
            return new Vector2(Mathf.Abs(c.x) + s.x, Mathf.Abs(c.y) + s.y).magnitude + 0.3f;
        }

        // ------------------------------------------------------------------ building
        void BuildGroup()
        {
            ClearContent();
            _selected = null;
            if (PackageSelected != null) PackageSelected(null);
            if (Data == null) return;
            EnsureMaterials();

            var content = new GameObject("Content");
            content.layer = gameObject.layer;
            content.hideFlags = gameObject.hideFlags;
            content.transform.SetParent(transform, false);
            _content = content.transform;

            var list = Group < _groups.Count ? _groups[Group] : new List<LegendPackage>();
            float radius;
            RadiusFor(list, out radius);
            Radius = radius;

            float maxDepth = 0.5f;
            foreach (var p in list) maxDepth = Mathf.Max(maxDepth, Data.DepthOf(p) + 0.15f);
            _floorRadius = radius + maxDepth * 0.5f + 0.6f;
            BuildFloor(_floorRadius);

            // centres along the arc, from the player's left to the right, the whole row centred on the middle
            float total = AngleNeeded(list, radius);
            float front = Mathf.Max(0.1f, radius - maxDepth * 0.5f);
            float theta = -total * 0.5f;
            foreach (var p in list)
            {
                float d = Data.DepthOf(p) + 0.15f;
                float half = Mathf.Atan2((Data.WidthOf(p) + 0.15f) * 0.5f, Mathf.Max(0.1f, radius - d * 0.5f));
                theta += half;
                BuildNode(p, theta, radius);
                theta += half + Data.pedestalSpacing / front;
            }

            if (Murray != null) { Murray.OnGroupChanged(); PlaceMurray(); }
            if (Application.isEditor || Debug.isDebugBuild) ReportProblems();
            PushHallSpace(transform);
        }

        void ClearContent()
        {
            _chips.Clear();   // they are under the content, which goes below
            StopSpeaking();
            foreach (var n in _nodes) foreach (var s in n.statues) s.Destroy();
            _nodes.Clear();
            _selected = null;
            if (_content != null) LegendStatue.Kill(_content.gameObject);
            _content = null;
        }

        void BuildFloor(float radius)
        {
            Prim(PrimitiveType.Cylinder, _content, "Floor", new Vector3(0f, FloorTop * 0.5f, 0f), Quaternion.identity,
                             new Vector3(radius * 2f, FloorTop * 0.5f, radius * 2f), _stoneMat);
            // the floor is the same plain white marble as the pedestals (no tint)

            Vector2 c = Data.presentationCentre, s = Data.presentationSize;
            var area = Prim(PrimitiveType.Cube, _content, "PresentationArea", new Vector3(c.x, FloorTop + 0.01f, c.y), Quaternion.identity,
                            new Vector3(Mathf.Max(0.1f, s.x), 0.02f, Mathf.Max(0.1f, s.y)), _stoneMat);
            Tint(area, new Color(0.80f, 0.77f, 0.72f, 1f));
        }

        void BuildNode(LegendPackage p, float theta, float radius)
        {
            var n = new Node { package = p, width = Data.WidthOf(p), depth = Data.DepthOf(p), height = Data.HeightOf(p) };
            var root = new GameObject("Pedestal " + p.Name);
            root.layer = gameObject.layer;
            root.transform.SetParent(_content, false);
            Vector3 at = new Vector3(Mathf.Sin(theta), 0f, Mathf.Cos(theta)) * radius;
            root.transform.localPosition = at;
            root.transform.localRotation = Quaternion.LookRotation(-at.normalized, Vector3.up);   // its front (+Z) towards the middle and the player
            n.root = root.transform;

            // stone: a wide foot, the block, a cap
            float w = n.width, d = n.depth, h = n.height, top = FloorTop + h;
            Prim(PrimitiveType.Cube, n.root, "Foot", new Vector3(0f, FloorTop + 0.04f, 0f), Quaternion.identity, new Vector3(w + 0.15f, 0.08f, d + 0.15f), _stoneMat);
            Prim(PrimitiveType.Cube, n.root, "Block", new Vector3(0f, FloorTop + h * 0.5f, 0f), Quaternion.identity, new Vector3(w, Mathf.Max(0.02f, h - 0.1f), d), _stoneMat);
            Prim(PrimitiveType.Cube, n.root, "Cap", new Vector3(0f, top - 0.04f, 0f), Quaternion.identity, new Vector3(w + 0.08f, 0.08f, d + 0.08f), _stoneMat);

            // the glow (off until selected)
            if (_glowMat != null)
            {
                float gw = w + 0.15f + GlowMargin * 2f, gd = d + 0.15f + GlowMargin * 2f;
                var g = Prim(PrimitiveType.Quad, n.root, "Glow", new Vector3(0f, FloorTop + 0.005f, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector3(gw, gd, 1f), _glowMat);
                n.glow = g.GetComponent<Renderer>();
                n.glow.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                n.glow.receiveShadows = false;
                n.glow.enabled = false;
                SetGlow(n, 0f, (w + 0.15f) / gw, (d + 0.15f) / gd);
            }

            AddPlates(n);

            // the statues
            n.reach = top + 2.5f * Mathf.Max(0.3f, Data.characterScale) * (p.HasLarge ? 1.4f : 1f);
            foreach (var m in p.models)
            {
                if (m == null || m.prefab == null) continue;
                var s = LegendStatue.Build(m, n.root, top, Data.statueLift, Data.characterScale, Data.modelScale, _statueMat, gameObject.layer);
                if (s == null) continue;
                n.statues.Add(s);
                Bounds b;
                if (StatueBounds(s, n.root, out b)) n.reach = Mathf.Max(n.reach, b.max.y + 0.1f);
            }
            if (gameObject.hideFlags != HideFlags.None) SetHideFlags(n.root, gameObject.hideFlags);
            _nodes.Add(n);
        }

        // the nameplate on the front face (+ "Unlocked" when bought)
        void AddPlates(Node n)
        {
            var p = n.package;
            float w = n.width, d = n.depth, h = n.height;
            bool unlocked = Economy.ArchetypeUnlocks.IsUnlocked(p.archetypeId);
            float plateH = Mathf.Max(0.05f, h - 0.2f);
            AddPlate(n.root, p.Name.ToUpperInvariant(), new Vector3(0f, FloorTop + 0.1f + plateH * (unlocked ? 0.68f : 0.5f), d * 0.5f + 0.012f),
                     new Vector2(w * 0.9f, plateH * (unlocked ? 0.55f : 0.8f)), Data.nameColour, FontStyles.Bold);
            if (unlocked)
                AddPlate(n.root, "Unlocked", new Vector3(0f, FloorTop + 0.1f + plateH * 0.2f, d * 0.5f + 0.012f),
                         new Vector2(w * 0.6f, plateH * 0.32f), Data.unlockedColour, FontStyles.Normal);
        }

        /// <summary>After a purchase: the package's nameplate gets its "Unlocked" line (nothing else is rebuilt, so a kneeling legend stays).</summary>
        public void RefreshUnlocked(LegendPackage package)
        {
            foreach (var n in _nodes)
            {
                if (n.package != package || n.root == null) continue;
                for (int i = n.root.childCount - 1; i >= 0; i--)
                {
                    var c = n.root.GetChild(i);
                    if (c.name == "Nameplate") LegendStatue.Kill(c.gameObject);
                }
                AddPlates(n);
            }
        }

        void AddPlate(Transform parent, string text, Vector3 pos, Vector2 size, Color colour, FontStyles style)
        {
            var go = new GameObject("Nameplate");
            go.layer = gameObject.layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // TextMeshPro reads from its -Z side; the pedestal's front is +Z
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.color = colour;
            tmp.fontStyle = style;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.rectTransform.sizeDelta = size;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 0.05f;
            tmp.fontSizeMax = 40f;
            tmp.characterSpacing = style == FontStyles.Bold ? 6f : 0f;
        }

        // The development log: statues that may stand in each other or hang over the pedestal's edge, and anything that went wrong building them.
        void ReportProblems()
        {
            foreach (var n in _nodes)
            {
                float hw = (n.width + 0.08f) * 0.5f, hd = (n.depth + 0.08f) * 0.5f;
                for (int i = 0; i < n.statues.Count; i++)
                {
                    var s = n.statues[i];
                    string who = n.package.Name + " / " + (string.IsNullOrEmpty(s.Model.label) ? s.Model.modelId : s.Model.label);
                    if (!string.IsNullOrEmpty(s.Problem)) Debug.LogWarning("[Hall of Legends] " + who + ": " + s.Problem);
                    Rect f = s.Footprint;
                    if (f.width > 0f && (f.xMin < -hw - 0.15f || f.xMax > hw + 0.15f || f.yMin < -hd - 0.15f || f.yMax > hd + 0.15f))
                        Debug.LogWarning("[Hall of Legends] " + who + " may reach over the edge of its pedestal (" + n.width.ToString("0.00") + " x " + n.depth.ToString("0.00") +
                                         "). Move it (Pedestal Position) or widen the pedestal.");
                    for (int k = i + 1; k < n.statues.Count; k++)
                    {
                        Rect g = n.statues[k].Footprint;
                        if (f.width > 0f && g.width > 0f && f.Overlaps(g))
                        {
                            float ox = Mathf.Min(f.xMax, g.xMax) - Mathf.Max(f.xMin, g.xMin);
                            float oz = Mathf.Min(f.yMax, g.yMax) - Mathf.Max(f.yMin, g.yMin);
                            if (ox > 0.05f && oz > 0.05f)
                                Debug.LogWarning("[Hall of Legends] " + n.package.Name + ": " + s.Model.label + " and " + n.statues[k].Model.label +
                                                 " may stand in each other (their outlines overlap by about " + ox.ToString("0.00") + " x " + oz.ToString("0.00") +
                                                 "). Check them in the preview scene and move them apart if they do.");
                        }
                    }
                }
            }
        }

        // ------------------------------------------------------------------ selection
        /// <summary>Selects a package of the group on show (null = none). The editor preview passes instant to light the glow at once.</summary>
        public void Select(LegendPackage package, bool instant = false)
        {
            Node node = null;
            foreach (var n in _nodes) if (n.package == package) { node = n; break; }
            if (node == _selected) return;
            var old = _selected;
            _selected = node;
            if (Application.isPlaying)
            {
                StopSpeaking();
                if (Murray != null) Murray.OnSelect(old != null ? old.package : null, node != null ? node.package : null);
                if (old != null)
                {
                    bool any = false;
                    foreach (var st in old.statues) if (st.Return()) { Dust(st, 10); Chips(st, 4); any = true; }
                    if (any) PlayOnce(old.package.returnSound);
                }
                if (node != null) Present(node);
            }
            if (instant) foreach (var n in _nodes) { n.glowLevel = n == node ? 1f : 0f; SetGlow(n, n.glowLevel, -1f, -1f); }
            if (node != null && node.package.selectSound != null && Application.isPlaying) GameAudio.PlayEffect(node.package.selectSound);
            if (PackageSelected != null) PackageSelected(node != null ? node.package : null);
        }

        // The package's statues wake and walk to the presentation area. Each has its own spot there: its Presentation Position, or (when that is
        // left at 0,0 and the pedestal holds more than one) the same left/right place it has on the pedestal, so a pair stays a pair.
        void Present(Node node)
        {
            if (_content == null || node.root == null) return;
            Vector2 c = Data.presentationCentre;
            float floorY = FloorTop + Data.statueLift;
            float speed = Data.walkSpeed * Mathf.Max(0.3f, Data.characterScale);
            bool pair = node.statues.Count > 1;
            foreach (var st in node.statues)
            {
                var m = st.Model;
                Vector2 off = m.presentationPosition;
                if (off == Vector2.zero && pair) off = new Vector2(m.pedestalPosition.x * 1.3f, 0f);
                Vector3 spot = new Vector3(c.x + off.x, floorY + m.heightAdjust, c.y + off.y);
                // off the front of the pedestal, in line with where it stood
                Vector3 front = new Vector3(st.HomePosition.x, floorY + m.heightAdjust, node.depth * 0.5f + 0.45f * Mathf.Max(0.3f, Data.characterScale));
                Vector3 stepOff = _content.InverseTransformPoint(node.root.TransformPoint(front));
                stepOff.y = floorY + m.heightAdjust;
                st.Awaken(_content, stepOff, spot, speed, 180f + m.presentationYaw);
            }
        }

        // What a statue's Tick reported: chips and sounds.
        void OnMoment(Node n, LegendStatue st, LegendStatue.Moment moment)
        {
            var m = st.Model;
            switch (moment)
            {
                case LegendStatue.Moment.Cracked:
                    Chips(st, 14);
                    PlayOnce(m.awakenSound != null ? m.awakenSound : n.package.awakenSound);
                    var fx = m.awakenEffect != null ? m.awakenEffect : n.package.awakenEffect;
                    if (fx != null && st.Root != null)
                    {
                        var e = Instantiate(fx, st.Root.position, st.Root.rotation, _content);
                        Destroy(e, 5f);
                    }
                    break;
                case LegendStatue.Moment.Arrived:
                    PlayOnce(m.acknowledgeSound);
                    if (n == _selected && _speechNode != n && AllKneeling(n)) StartSpeech(n);
                    break;
                case LegendStatue.Moment.Settled:
                    Chips(st, 6);
                    PlayOnce(n.package.returnSound);
                    break;
            }
        }

        // ------------------------------------------------------------------ speech
        // Shows a hero's line over its head; returns how long it stays up (0 when nothing was shown).
        float Speak(LegendStatue st, string line)
        {
            if (string.IsNullOrEmpty(line) || st == null || st.Root == null || _content == null) return 0f;
            Bounds b;
            if (!StatueBounds(st, _content, out b)) return 0f;
            Vector3 top = _content.TransformPoint(new Vector3(b.center.x, b.max.y, b.center.z));
            float height = Mathf.Max(0.01f, b.size.y * _content.lossyScale.y);   // the legend's height in the world

            if (_bubble == null)
            {
                _bubble = ShopBubble.Create(transform, 0.001f, BubblePaper, BubbleInk);
                _bubble.name = "LegendBubble";
                _bubble.gameObject.layer = gameObject.layer;
            }
            // about one and a half times as wide as the legend is tall (the bubble is 380 canvas pixels wide)
            float worldPixel = height * 1.5f / 380f;
            _bubble.transform.localScale = Vector3.one * worldPixel / Mathf.Max(0.0001f, transform.lossyScale.x);
            _speaker = st;
            _speakerTop = st.Root.InverseTransformPoint(top);
            _bubbleLift = height * 0.12f;
            float seconds = Mathf.Clamp(1.8f + line.Length * 0.05f, 2.4f, 6f);   // ShopBubble's own reading time
            FollowSpeaker();
            _bubble.Show(line, seconds);
            return seconds;
        }

        static bool AllKneeling(Node n)
        {
            int live = 0;
            foreach (var st in n.statues)
            {
                if (st == null || st.Root == null) continue;
                if (st.State != LegendStatue.Phase.Kneeling) return false;
                live++;
            }
            return live > 0;
        }

        // Everyone of the package is kneeling: they speak in turn (a pair in a random order), and Murray may comment once they are done.
        void StartSpeech(Node n)
        {
            _speechNode = n;
            _speechOrder.Clear();
            foreach (var st in n.statues) if (st != null && st.Root != null) _speechOrder.Add(st);
            for (int i = _speechOrder.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                var t = _speechOrder[i]; _speechOrder[i] = _speechOrder[j]; _speechOrder[j] = t;
            }
            _speechIndex = 0;
            _speechNextAt = Time.unscaledTime;
        }

        void UpdateSpeech()
        {
            if (_speechNode == null) return;
            if (_speechNode != _selected) { _speechNode = null; return; }   // picked something else meanwhile: drop the rest
            if (Time.unscaledTime < _speechNextAt) return;
            if (_speechIndex < _speechOrder.Count)
            {
                var st = _speechOrder[_speechIndex++];
                AudioClip voice;
                var line = _speechNode.package.PickKneelLine(st.Model, out voice);
                float shown = Speak(st, line);
                PlayOnce(voice);
                _speechNextAt = Time.unscaledTime + shown + (shown > 0f ? Data.speechGap : 0f);
                return;
            }
            var done = _speechNode.package;
            _speechNode = null;
            if (Murray != null) Murray.OnHeroesFinished(done);
        }

        // ------------------------------------------------------------------ Murray
        /// <summary>Puts Murray, the curator, at the edge of the hall (unless the hall asset has him switched off) and lets him greet the player.</summary>
        public void AddMurray(FighterCatalog catalog, AnimationPack pack)
        {
            if (Data == null || !Data.murray || Murray != null) return;
            Murray = gameObject.AddComponent<HallMurray>();
            Murray.Init(catalog, pack);
            PlaceMurray();
            Murray.OnEnter();
        }

        void PlaceMurray()
        {
            if (Murray != null && _content != null) Murray.Place(_content, FloorTop, _floorRadius, Data, gameObject.layer);
        }

        void FollowSpeaker()
        {
            if (_bubble == null || !_bubble.IsShowing) return;
            if (_speaker == null || _speaker.Root == null || _speaker.State != LegendStatue.Phase.Kneeling) { StopSpeaking(); return; }
            _bubble.transform.position = _speaker.Root.TransformPoint(_speakerTop) + Vector3.up * _bubbleLift;
        }

        void StopSpeaking()
        {
            _speaker = null;
            _speechNode = null;
            if (_bubble != null && _bubble.IsShowing) _bubble.Hide();
        }

        static void PlayOnce(AudioClip clip)
        {
            if (clip != null && Application.isPlaying) GameAudio.PlayEffect(clip);
        }

        // A burst of small stone chips from the statue's body, falling and shrinking away.
        void Chips(LegendStatue st, int count)
        {
            if (_content == null || st.Root == null) return;
            Bounds b;
            if (!StatueBounds(st, _content, out b)) b = new Bounds(_content.InverseTransformPoint(st.Root.position) + Vector3.up * 0.5f, Vector3.one * 0.5f);
            float k = Mathf.Max(0.3f, Data.characterScale);
            for (int i = 0; i < count; i++)
            {
                var p = new Vector3(UnityEngine.Random.Range(b.min.x, b.max.x), UnityEngine.Random.Range(b.min.y + b.size.y * 0.2f, b.max.y), UnityEngine.Random.Range(b.min.z, b.max.z));
                var size = Vector3.one * UnityEngine.Random.Range(0.05f, 0.13f) * k;
                var go = Prim(PrimitiveType.Cube, _content, "Chip", p, UnityEngine.Random.rotation, size, _statueMat != null ? _statueMat : _stoneMat);
                var r = go.GetComponent<Renderer>();
                if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Vector3 outward = p - b.center; outward.y = 0f;
                if (outward.sqrMagnitude < 1e-4f) outward = UnityEngine.Random.insideUnitSphere;
                outward.y = 0f;
                var v = outward.normalized * UnityEngine.Random.Range(0.8f, 1.8f) * k + Vector3.up * UnityEngine.Random.Range(1.0f, 2.2f) * k;
                _chips.Add(new Chip { t = go.transform, v = v, spin = UnityEngine.Random.insideUnitSphere * 540f, size = size, life = 0f });
            }
        }

        // A quick puff of pale stone dust around the statue's feet and body, so snapping back to stone reads as magic, not a glitch.
        void Dust(LegendStatue st, int count)
        {
            if (_content == null || st.Root == null) return;
            Bounds b;
            if (!StatueBounds(st, _content, out b)) b = new Bounds(_content.InverseTransformPoint(st.Root.position) + Vector3.up * 0.5f, Vector3.one * 0.5f);
            float k = Mathf.Max(0.3f, Data.characterScale);
            for (int i = 0; i < count; i++)
            {
                var p = new Vector3(UnityEngine.Random.Range(b.min.x, b.max.x), UnityEngine.Random.Range(b.min.y, b.min.y + b.size.y * 0.7f), UnityEngine.Random.Range(b.min.z, b.max.z));
                var size = Vector3.one * UnityEngine.Random.Range(0.18f, 0.32f) * k;
                var go = Prim(PrimitiveType.Sphere, _content, "Dust", p, Quaternion.identity, size, _statueMat != null ? _statueMat : _stoneMat);
                var r = go.GetComponent<Renderer>();
                if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Vector3 outward = p - b.center; outward.y = 0f;
                if (outward.sqrMagnitude < 1e-4f) outward = UnityEngine.Random.insideUnitSphere;
                outward.y = 0f;
                var v = outward.normalized * UnityEngine.Random.Range(0.3f, 0.7f) * k + Vector3.up * UnityEngine.Random.Range(0.2f, 0.5f) * k;
                _chips.Add(new Chip { t = go.transform, v = v, spin = Vector3.zero, size = size, life = 0f, dust = true });
            }
        }

        void UpdateChips(float dt)
        {
            float floor = FloorTop + 0.02f;
            for (int i = _chips.Count - 1; i >= 0; i--)
            {
                var c = _chips[i];
                if (c.t == null) { _chips.RemoveAt(i); continue; }
                c.life += dt;
                if (c.dust) c.v *= Mathf.Max(0f, 1f - 3f * dt);   // dust drifts and slows; chips fall
                else c.v += Vector3.down * 6f * dt;
                var p = c.t.localPosition + c.v * dt;
                if (p.y < floor) { p.y = floor; c.v = new Vector3(c.v.x * 0.5f, -c.v.y * 0.25f, c.v.z * 0.5f); }
                c.t.localPosition = p;
                c.t.localRotation *= Quaternion.Euler(c.spin * dt);
                float fade = c.dust ? Mathf.Clamp01(1f - c.life / 0.7f) : Mathf.Clamp01(1f - (c.life - 0.6f) / 0.5f);
                c.t.localScale = c.size * fade * (c.dust ? 1f + c.life * 1.5f : 1f);   // dust swells as it thins
                if (c.life > 1.1f) { LegendStatue.Kill(c.t.gameObject); _chips.RemoveAt(i); continue; }
                _chips[i] = c;
            }
        }

        // ------------------------------------------------------------------ every frame
        void Update()
        {
            float dt = Time.deltaTime, t = Time.time;
            if (Application.isPlaying)
            {
                foreach (var n in _nodes)
                    foreach (var st in n.statues)
                    {
                        var moment = st.Tick(dt);
                        if (moment != LegendStatue.Moment.None) OnMoment(n, st, moment);
                    }
                UpdateChips(dt);
                FollowSpeaker();
                UpdateSpeech();
            }
            foreach (var n in _nodes)
            {
                float target = n == _selected ? 1f : 0f;
                n.glowLevel = Mathf.MoveTowards(n.glowLevel, target, dt * 3f);
                SetGlow(n, n.glowLevel * (n == _selected ? 0.85f + 0.15f * Mathf.Sin(t * 3f) : 1f), -1f, -1f);
            }

            Vector2 tap;
            if (!ARStagePlacer.TryGetTap(out tap)) return;
            if (BlockTap != null && BlockTap(tap)) return;
            var hit = NodeAt(tap);
            if (hit != null) Select(hit.package);     // tapping the selected package again does nothing
        }

        void LateUpdate()
        {
            PushHallSpace(transform);
        }

        /// <summary>Tells the statue shader where the hall is, so the marble veins are fixed to the hall (and stay the same size whatever its scale).</summary>
        public static void PushHallSpace(Transform hall)
        {
            if (hall == null) return;
            Shader.SetGlobalMatrix(HallMatrixId, hall.worldToLocalMatrix);
            Shader.SetGlobalFloat(HallSpaceId, 1f);
        }

        void SetGlow(Node n, float level, float edgeX, float edgeY)
        {
            if (n.glow == null) return;
            if (_block == null) _block = new MaterialPropertyBlock();
            n.glow.GetPropertyBlock(_block);
            _block.SetColor(ColorId, Data.glowColour);
            _block.SetFloat(IntensityId, Mathf.Max(0f, level) * 1.6f);
            if (edgeX > 0f) _block.SetVector(EdgeId, new Vector4(edgeX, edgeY, 0f, 0f));
            n.glow.SetPropertyBlock(_block);
            n.glow.enabled = level > 0.005f;
        }

        // A tap: the nearest pedestal whose box (the stone and the statues on it) the camera ray passes through; failing that, the pedestal
        // whose middle is nearest the finger on the screen (small statues far away are hard to hit exactly).
        Node NodeAt(Vector2 tap)
        {
            var cam = Camera.main;
            if (cam == null) return null;
            Ray ray = cam.ScreenPointToRay(tap);
            Node best = null;
            float bestT = float.MaxValue;
            foreach (var n in _nodes)
            {
                if (n.root == null) continue;
                Vector3 o = n.root.InverseTransformPoint(ray.origin);
                Vector3 d = n.root.InverseTransformVector(ray.direction);
                float hw = (n.width + 0.15f) * 0.5f + 0.1f, hd = (n.depth + 0.15f) * 0.5f + 0.1f;
                float tHit;
                if (RayBox(o, d, new Vector3(-hw, 0f, -hd), new Vector3(hw, n.reach, hd), out tHit) && tHit < bestT) { bestT = tHit; best = n; }
            }
            if (best != null) return best;

            float radius = Mathf.Max(80f, Screen.height * 0.06f), bestD = radius;
            foreach (var n in _nodes)
            {
                if (n.root == null) continue;
                Vector3 sp = cam.WorldToScreenPoint(n.root.TransformPoint(new Vector3(0f, n.reach * 0.5f, 0f)));
                if (sp.z <= 0f) continue;
                float dist = Vector2.Distance(tap, new Vector2(sp.x, sp.y));
                if (dist < bestD) { bestD = dist; best = n; }
            }
            return best;
        }

        static bool RayBox(Vector3 o, Vector3 d, Vector3 min, Vector3 max, out float t)
        {
            float t0 = 0f, t1 = float.MaxValue;
            t = 0f;
            for (int i = 0; i < 3; i++)
            {
                if (Mathf.Abs(d[i]) < 1e-8f)
                {
                    if (o[i] < min[i] || o[i] > max[i]) return false;
                    continue;
                }
                float inv = 1f / d[i];
                float a = (min[i] - o[i]) * inv, b = (max[i] - o[i]) * inv;
                if (a > b) { float x = a; a = b; b = x; }
                t0 = Mathf.Max(t0, a);
                t1 = Mathf.Min(t1, b);
                if (t0 > t1) return false;
            }
            t = t0;
            return true;
        }

        // ------------------------------------------------------------------ materials and helpers
        void EnsureMaterials()
        {
            _statueMat = Data.statueMaterial;
            _stoneMat = Data.pedestalMaterial != null ? Data.pedestalMaterial : Data.statueMaterial;
            if (_stoneMat == null) _stoneMat = FallbackStone();
            _glowMat = Data.glowMaterial;
            if (_glowMat == null)
            {
                var sh = Shader.Find("Kaiju/HallGlow");
                if (sh != null) { _glowMat = new Material(sh) { name = "HallGlow (temporary)", hideFlags = HideFlags.DontSave }; _materials.Add(_glowMat); }
            }
            if (_statueMat == null) Debug.LogWarning("[Hall of Legends] No statue material is set in HallOfLegends: run Tools > Kaiju > Shop > Hall of Legends > Set Up Hall of Legends.");
        }

        Material FallbackStone()
        {
            if (_fallbackTemplate == null)
            {
                var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _fallbackTemplate = probe.GetComponent<Renderer>().sharedMaterial;
                LegendStatue.Kill(probe);
            }
            var m = new Material(_fallbackTemplate) { name = "HallStone (temporary)", hideFlags = HideFlags.DontSave };
            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, new Color(0.78f, 0.76f, 0.72f));
            _materials.Add(m);
            return m;
        }

        void Tint(GameObject go, Color c)
        {
            var r = go.GetComponent<Renderer>();
            if (r == null || r.sharedMaterial == null || !r.sharedMaterial.HasProperty(BaseColorId)) return;
            if (_block == null) _block = new MaterialPropertyBlock();
            _block.Clear();
            _block.SetColor(BaseColorId, c * r.sharedMaterial.GetColor(BaseColorId));
            r.SetPropertyBlock(_block);
            _block.Clear();
        }

        GameObject Prim(PrimitiveType type, Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.layer = gameObject.layer;
            var col = go.GetComponent<Collider>();
            if (col != null) LegendStatue.Kill(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            if (gameObject.hideFlags != HideFlags.None) go.hideFlags = gameObject.hideFlags;
            return go;
        }

        static bool StatueBounds(LegendStatue s, Transform space, out Bounds bounds)
        {
            bounds = new Bounds();
            bool any = false;
            if (s.Root == null) return false;
            foreach (var r in s.Root.GetComponentsInChildren<Renderer>())
            {
                Bounds wb = r.bounds;
                Vector3 lo = space.InverseTransformPoint(wb.min), hi = space.InverseTransformPoint(wb.max);
                if (!any) { bounds = new Bounds(lo, Vector3.zero); any = true; } else bounds.Encapsulate(lo);
                bounds.Encapsulate(hi);
            }
            return any;
        }

        static void SetHideFlags(Transform t, HideFlags flags)
        {
            t.gameObject.hideFlags = flags;
            for (int i = 0; i < t.childCount; i++) SetHideFlags(t.GetChild(i), flags);
        }
    }
}

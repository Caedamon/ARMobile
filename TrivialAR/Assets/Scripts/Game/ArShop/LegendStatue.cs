// File: Assets/Scripts/Game/ArShop/LegendStatue.cs
using System.Collections.Generic;
using Fighters;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Weaponary;

namespace Game
{
    /// <summary>
    /// One marble statue in the Hall of Legends: a copy of a fighter model, stripped of every script, collider and physics part (FighterBust.Strip),
    /// frozen in one frame of an animation, holding its display weapon and props, and standing with its lowest point on the pedestal top.
    /// A dormant statue runs nothing: this is a plain class (no Update), the Animator is switched off once the pose is set, and nothing has physics.
    /// The model's own materials are never changed: only the copy's renderer slots are pointed at the marble, and the original slot lists are kept,
    /// so RestoreOriginalMaterials (Phase B: the statue awakens) puts back exactly what every renderer had, slot for slot.
    /// </summary>
    public sealed class LegendStatue
    {
        /// <summary>Where a statue is in its presentation (Phase B).</summary>
        public enum Phase { Stone, Awakening, Walking, Kneeling, Returning }
        /// <summary>What happened during one Tick, for the hall's effects and sounds.</summary>
        public enum Moment { None, Cracked, Arrived, Settled }

        public LegendModel Model { get; private set; }
        /// <summary>The holder: positioned and turned on the pedestal. The model copy is its only child.</summary>
        public Transform Root { get; private set; }
        /// <summary>The model's Animator, switched off (kept for Phase B).</summary>
        public Animator Animator { get; private set; }
        public bool IsMarble { get; private set; }
        /// <summary>Where the statue's bones reach on the pedestal top (pedestal space, x/z), for the overlap check.</summary>
        public Rect Footprint { get; private set; }
        /// <summary>Anything that went wrong while building (null = nothing), for the development log.</summary>
        public string Problem { get; private set; }

        readonly List<Renderer> _renderers = new List<Renderer>();
        readonly List<Material[]> _originals = new List<Material[]>();

        // ---- the presentation (Phase B)
        public Phase State { get; private set; }
        /// <summary>The statue's place on its pedestal (pedestal space), where it returns to.</summary>
        public Vector3 HomePosition { get { return _homePos; } }
        Transform _home;
        Vector3 _homePos;
        Quaternion _homeRot;
        Material _marble;
        PlayableGraph _graph;
        AnimationClipPlayable _playable;
        AnimationClip _clip;
        float _clipTime, _stopAt;
        bool _loop, _cracked;
        Vector3[] _path;          // in the walk space: start on the pedestal, the step off its front, the spot in the presentation area
        int _segment;
        float _segmentDone, _speed, _turnT;
        bool _backwards;
        Quaternion _faceRot;

        static readonly HumanBodyBones[] FeetBones = { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftToes, HumanBodyBones.RightToes };

        /// <summary>
        /// Builds the statue on a pedestal.
        /// </summary>
        /// <param name="space">The pedestal's transform: +Z faces the player, y = 0 is the floor.</param>
        /// <param name="top">Height of the pedestal top in that space.</param>
        /// <param name="scale">The hall's Character Scale (multiplied by the model's own scale).</param>
        /// <param name="marble">The statue material. Null = the model keeps its own look (a warning in the log).</param>
        /// <param name="modelScale">Replaces the prefab root's own scale (the arena's 0.1).</param>
        /// <param name="lift">Height of the feet above the top (the hall's Statue Lift).</param>
        public static LegendStatue Build(LegendModel model, Transform space, float top, float lift, float scale, float modelScale, Material marble, int layer)
        {
            if (model == null || model.prefab == null || space == null) return null;
            var s = new LegendStatue { Model = model };

            var holder = new GameObject("Statue " + (string.IsNullOrEmpty(model.label) ? model.prefab.name : model.label));
            holder.SetActive(false);   // nothing in the copy wakes up while it is stripped
            holder.layer = layer;
            holder.transform.SetParent(space, false);
            // pedestalPosition.x is "your right" as you face the pedestal: that is the pedestal's own -X
            holder.transform.localPosition = new Vector3(-model.pedestalPosition.x, top, model.pedestalPosition.y);
            holder.transform.localRotation = Quaternion.Euler(0f, model.yaw, 0f);
            holder.transform.localScale = Vector3.one * Mathf.Max(0.05f, model.scale) * Mathf.Max(0.05f, scale);
            s.Root = holder.transform;

            var go = Object.Instantiate(model.prefab, holder.transform, false);
            go.name = model.prefab.name;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            if (modelScale > 0f) go.transform.localScale = Vector3.one * modelScale;
            FighterBust.Strip(go);
            holder.SetActive(true);
            if (!holder.activeInHierarchy) s.Warn("the hall was inactive while the statue was built, so it could not be posed");

            s.Animator = go.GetComponentInChildren<Animator>(true);
            // The fighter's own Animator Controller would play its idle every frame on top of the hall's clips (the last one to write
            // the bones wins), so the copy loses it: from here on only the hall's clips move it.
            if (s.Animator != null) s.Animator.runtimeAnimatorController = null;
            bool human = s.Animator != null && s.Animator.isHuman && s.Animator.avatar != null;

            // How far the sole of the foot is below the foot bones, measured in the model's own saved pose (standing, feet on its floor).
            float sole = 0f;
            float restBottom;
            bool hasMesh = MeshBottom(go, space, out restBottom);
            if (human && hasMesh)
            {
                float feet;
                if (LowestOf(s.Animator, FeetBones, space, out feet)) sole = feet - restBottom;
                float height = Mathf.Max(0.1f, HeightOf(go, space));
                sole = Mathf.Clamp(sole, 0f, 0.25f * height);
            }

            // the frozen pose
            if (model.statueClip != null)
            {
                if (!human) s.Warn("its model has no Humanoid rig, so it keeps its own pose");
                else if (holder.activeInHierarchy)
                {
                    if (!model.statueClip.isHumanMotion) s.Warn("its statue clip '" + model.statueClip.name + "' is not a Humanoid clip; the pose may not change");
                    FighterBust.ApplyPose(s.Animator, model.statueClip, Mathf.Clamp01(model.statueTime) * model.statueClip.length);
                }
            }
            if (s.Animator != null) s.Animator.enabled = false;   // nothing animates a dormant statue (Phase B switches it back on)

            // things held for show (never a weapon: stripped of every script, nothing equipped or granted)
            if (model.displayWeapon != null) s.AttachWeapon(go, model.displayWeapon);
            if (model.props != null) foreach (var p in model.props) s.AttachProp(go, p);
            SetLayer(holder.transform, layer);

            // marble on every slot of every renderer (the copy's slots only; the original materials are never touched)
            foreach (var r in holder.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                s._renderers.Add(r);
                s._originals.Add(r.sharedMaterials);
            }
            if (marble != null) s.ApplyMarble(marble);
            else s.Warn("no statue material is set, so it keeps its own colours");

            // stand it on the pedestal top: its lowest point (posed bones, the sole below the feet) goes to 'top'
            // stand it on the pedestal top: its own origin (the feet of every KayKit model), or, when asked, its lowest posed point
            float lowest = top;
            if (model.snapLowestPoint && !(human && LowestPosed(s.Animator, space, sole, out lowest)))
            {
                float bottom;
                lowest = hasMesh && MeshBottom(go, space, out bottom) ? bottom : top;
            }
            var lp = holder.transform.localPosition;
            lp.y += top - lowest + lift + model.heightAdjust;
            holder.transform.localPosition = lp;

            s.Footprint = human ? BoneFootprint(s.Animator, space, sole) : MeshFootprint(go, space);
            s._home = space;
            s._homePos = holder.transform.localPosition;
            s._homeRot = holder.transform.localRotation;
            s._marble = marble;
            s.State = Phase.Stone;
            return s;
        }

        /// <summary>Points every renderer slot at the marble (the slot count stays as it was).</summary>
        public void ApplyMarble(Material marble)
        {
            if (marble == null) return;
            for (int i = 0; i < _renderers.Count; i++)
            {
                var r = _renderers[i];
                if (r == null) continue;
                int n = Mathf.Max(1, _originals[i] != null ? _originals[i].Length : 1);
                var slots = new Material[n];
                for (int k = 0; k < n; k++) slots[k] = marble;
                r.sharedMaterials = slots;
            }
            IsMarble = true;
        }

        /// <summary>Puts back exactly the material slots every renderer had before the marble.</summary>
        public void RestoreOriginalMaterials()
        {
            for (int i = 0; i < _renderers.Count; i++)
                if (_renderers[i] != null) _renderers[i].sharedMaterials = _originals[i];
            IsMarble = false;
        }

        public void Destroy()
        {
            StopClip();
            if (Root != null) Kill(Root.gameObject);
            Root = null;
            _renderers.Clear();
            _originals.Clear();
        }

        /// <summary>Destroy in play mode, DestroyImmediate in the editor preview.</summary>
        internal static void Kill(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
        }

        void Warn(string what)
        {
            Problem = string.IsNullOrEmpty(Problem) ? what : Problem + "; " + what;
        }

        // ------------------------------------------------------------------ the presentation (Phase B)
        /// <summary>
        /// Wakes the statue: it plays its awaken clip on the pedestal (the stone cracks off part way through: its own colours come back), steps
        /// off the front of the pedestal, walks to its spot in the presentation area, turns to the player and kneels (the acknowledge clip, held at
        /// Kneel Time). Positions are in walkSpace (the hall's content); floorY is the height its feet walk at.
        /// </summary>
        public void Awaken(Transform walkSpace, Vector3 stepOff, Vector3 spot, float speed, float faceYaw)
        {
            if (Root == null || State != Phase.Stone || walkSpace == null) return;
            Root.SetParent(walkSpace, true);
            _path = new[] { Root.localPosition, stepOff, spot };
            _speed = Mathf.Max(0.1f, speed);
            _faceRot = Quaternion.Euler(0f, faceYaw, 0f);
            _cracked = false;
            State = Phase.Awakening;
            Play(Model.awakenClip, false, -1f);
            if (_clip == null) _stopAt = 0.6f;   // no clip: a short shudder in place, then the crack
        }

        /// <summary>Puts an awake statue back at once: on its pedestal, in its pose, in marble. True when it was awake (so the hall shows the puff).</summary>
        public bool Return()
        {
            if (Root == null || State == Phase.Stone) return false;
            Settle();   // no walk back: straight onto the pedestal as stone (the hall covers the change with a puff of dust)
            return true;
        }

        /// <summary>Moves the presentation on by dt seconds. Returns what happened, so the hall can play its effects and sounds.</summary>
        public Moment Tick(float dt)
        {
            if (Root == null || State == Phase.Stone) return Moment.None;
            Moment moment = Moment.None;
            Advance(dt);
            switch (State)
            {
                case Phase.Awakening:
                    if (_clip == null) _clipTime += dt;
                    float crackAt = (_clip != null ? _clip.length : 0.6f) * 0.35f;
                    if (_clip == null) Root.localPosition = _path[0] + new Vector3(Mathf.Sin(_clipTime * 70f), 0f, Mathf.Cos(_clipTime * 63f)) * 0.01f;
                    if (!_cracked && _clipTime >= crackAt) { _cracked = true; RestoreOriginalMaterials(); moment = Moment.Cracked; }
                    if (_clipTime >= (_clip != null ? _clip.length : 0.6f))
                    {
                        if (_clip == null) Root.localPosition = _path[0];
                        _segment = 0; _segmentDone = 0f; _backwards = false;
                        State = Phase.Walking;
                        Play(Model.walkClip, true, -1f);
                    }
                    break;

                case Phase.Walking:
                case Phase.Returning:
                    if (Walk(dt))
                    {
                        if (State == Phase.Walking)
                        {
                            State = Phase.Kneeling;
                            _turnT = 0f;
                            var kneel = Model.acknowledgeClip != null ? Model.acknowledgeClip : Model.presentIdleClip;
                            if (Model.acknowledgeClip != null) Play(kneel, false, Mathf.Clamp01(Model.kneelTime));
                            else Play(kneel, true, -1f);
                            moment = Moment.Arrived;
                        }
                        else { Settle(); moment = Moment.Settled; }
                    }
                    break;

                case Phase.Kneeling:
                    _turnT = Mathf.Min(1f, _turnT + dt * 2.5f);
                    Root.localRotation = Quaternion.Slerp(Root.localRotation, _faceRot, _turnT);
                    break;
            }
            return moment;
        }

        // One step along the path. The first stretch (off the pedestal, or back up onto it) eases the height between the pedestal top and
        // the floor; the feet face the way they walk. True when the end is reached.
        bool Walk(float dt)
        {
            float step = _speed * dt;
            while (step > 0f && _segment < _path.Length - 1)
            {
                Vector3 a = _path[_segment], b = _path[_segment + 1];
                Vector3 flatA = new Vector3(a.x, 0f, a.z), flatB = new Vector3(b.x, 0f, b.z);
                float len = Mathf.Max(0.001f, Vector3.Distance(flatA, flatB));
                float take = Mathf.Min(step, len - _segmentDone);
                _segmentDone += take;
                step -= take;
                float f = _segmentDone / len;
                Vector3 p = Vector3.Lerp(flatA, flatB, f);
                float ease = f * f * (3f - 2f * f);
                p.y = Mathf.Lerp(a.y, b.y, ease);
                Root.localPosition = p;
                Vector3 dir = flatB - flatA;
                if (dir.sqrMagnitude > 1e-6f)
                    Root.localRotation = Quaternion.RotateTowards(Root.localRotation, Quaternion.LookRotation(dir.normalized, Vector3.up), 540f * dt);
                if (_segmentDone >= len - 1e-4f) { _segment++; _segmentDone = 0f; }
            }
            return _segment >= _path.Length - 1;
        }

        // Back on the pedestal: its own place, its statue pose, marble, nothing running.
        void Settle()
        {
            StopClip();
            if (Root == null) return;
            Root.SetParent(_home, false);
            Root.localPosition = _homePos;
            Root.localRotation = _homeRot;
            if (Animator != null)
            {
                Animator.enabled = true;
                if (Model.statueClip != null && Animator.isHuman) FighterBust.ApplyPose(Animator, Model.statueClip, Mathf.Clamp01(Model.statueTime) * Model.statueClip.length);
                Animator.enabled = false;
            }
            if (_marble != null) ApplyMarble(_marble);
            _path = null;
            State = Phase.Stone;
        }

        // The clip player: one graph at a time, moved on by hand (so a held kneel stays exactly where it stopped).
        void Play(AnimationClip clip, bool loop, float holdFraction)
        {
            StopClip();
            _clip = clip;
            _clipTime = 0f;
            _loop = loop;
            _stopAt = clip != null ? (holdFraction >= 0f ? holdFraction * clip.length : clip.length) : 0f;
            if (clip == null || Animator == null) { _clip = null; return; }
            try
            {
                Animator.enabled = true;
                Animator.applyRootMotion = false;
                Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                _playable = AnimationPlayableUtilities.PlayClip(Animator, clip, out _graph);
                _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                _playable.SetTime(0f);
                _graph.Evaluate(0f);
            }
            catch (System.Exception e)
            {
                Warn("could not play " + clip.name + ": " + e.Message);
                StopClip();
                _clip = null;
            }
        }

        void Advance(float dt)
        {
            if (_clip == null || !_graph.IsValid()) return;
            _clipTime += dt;
            float len = Mathf.Max(0.01f, _clip.length);
            float t = _loop ? Mathf.Repeat(_clipTime, len) : Mathf.Min(_clipTime, _stopAt);
            _playable.SetTime(t);
            _graph.Evaluate(0f);
        }

        void StopClip()
        {
            if (_graph.IsValid()) _graph.Destroy();
        }

        // ------------------------------------------------------------------ held things
        void AttachWeapon(GameObject model, WeaponDefinition def)
        {
            if (def.visualPrefab != null)
            {
                var socket = FindSocket(model, "handslot.r", HumanBodyBones.RightHand);
                if (socket == null) Warn("no right hand socket for " + def.name);
                else
                {
                    var w = Attach(def.visualPrefab, socket);
                    WeaponPlacements.Place place;
                    if (WeaponPlacements.TryRight(def.visualPrefab.name, out place)) { w.localRotation = place.rot; w.localPosition = place.pos; }
                    else { w.localRotation = Quaternion.Euler(def.mainEuler); w.localPosition = def.mainOffset; }
                    w.localRotation = w.localRotation * Quaternion.Euler(Model.weaponEuler);
                    w.localPosition += Model.weaponOffset;
                }
            }
            bool offhand = def.weaponClass == WeaponClass.DualOneHand || def.weaponClass == WeaponClass.OneHandAndShield || def.weaponClass == WeaponClass.ShieldOnly;
            if (offhand && def.offhandVisualPrefab != null)
            {
                var socket = FindSocket(model, "handslot.l", HumanBodyBones.LeftHand);
                if (socket != null)
                {
                    var w = Attach(def.offhandVisualPrefab, socket);
                    WeaponPlacements.Place place;
                    if (WeaponPlacements.TryLeft(def.offhandVisualPrefab.name, out place)) { w.localRotation = place.rot; w.localPosition = place.pos; }
                    else { w.localRotation = Quaternion.Euler(def.offhandEuler); w.localPosition = def.offhandOffset; }
                    w.localRotation = w.localRotation * Quaternion.Euler(Model.offhandEuler);
                    w.localPosition += Model.offhandOffset;
                }
            }
        }

        void AttachProp(GameObject model, LegendProp prop)
        {
            if (prop == null || prop.model == null) return;
            string at = string.IsNullOrEmpty(prop.attachTo) ? "handslot.r" : prop.attachTo;
            Transform socket = FindDeep(model.transform, at);
            if (socket == null && Animator != null && Animator.isHuman)
            {
                HumanBodyBones bone;
                if (System.Enum.TryParse(at, true, out bone) && bone != HumanBodyBones.LastBone) socket = Animator.GetBoneTransform(bone);
            }
            if (socket == null) { Warn("prop " + prop.model.name + ": no bone or socket called '" + at + "'"); return; }
            var t = Attach(prop.model, socket);
            t.localPosition = prop.localPosition;
            t.localRotation = Quaternion.Euler(prop.localEuler);
            t.localScale = t.localScale * Mathf.Max(0.01f, prop.scale);
        }

        static Transform Attach(GameObject prefab, Transform socket)
        {
            var go = Object.Instantiate(prefab, socket, false);
            go.name = prefab.name;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            FighterBust.Strip(go);
            return go.transform;
        }

        Transform FindSocket(GameObject model, string socketName, HumanBodyBones fallback)
        {
            var t = FindDeep(model.transform, socketName);
            if (t != null) return t;
            return Animator != null && Animator.isHuman ? Animator.GetBoneTransform(fallback) : null;
        }

        static Transform FindDeep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (string.Equals(t.name, name, System.StringComparison.OrdinalIgnoreCase)) return t;
            return null;
        }

        static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++) SetLayer(t.GetChild(i), layer);
        }

        // ------------------------------------------------------------------ measuring (all in the pedestal's space)
        static bool LowestOf(Animator a, HumanBodyBones[] bones, Transform space, out float lowest)
        {
            lowest = float.MaxValue;
            foreach (var b in bones)
            {
                var t = a.GetBoneTransform(b);
                if (t != null) lowest = Mathf.Min(lowest, space.InverseTransformPoint(t.position).y);
            }
            return lowest < float.MaxValue;
        }

        // Lowest point of the posed body: a foot's sole, or any other bone a little below its centre (a knee or a hand on the ground).
        static bool LowestPosed(Animator a, Transform space, float sole, out float lowest)
        {
            lowest = float.MaxValue;
            for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
            {
                var bone = (HumanBodyBones)i;
                var t = a.GetBoneTransform(bone);
                if (t == null) continue;
                bool foot = System.Array.IndexOf(FeetBones, bone) >= 0;
                float y = space.InverseTransformPoint(t.position).y - (foot ? sole : sole * 0.6f);
                lowest = Mathf.Min(lowest, y);
            }
            return lowest < float.MaxValue;
        }

        static Rect BoneFootprint(Animator a, Transform space, float pad)
        {
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
            {
                var t = a.GetBoneTransform((HumanBodyBones)i);
                if (t == null) continue;
                var p = space.InverseTransformPoint(t.position);
                minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z);
            }
            if (minX > maxX) return new Rect();
            pad = Mathf.Max(pad, 0.05f);
            return Rect.MinMaxRect(minX - pad, minZ - pad, maxX + pad, maxZ + pad);
        }

        static Rect MeshFootprint(GameObject go, Transform space)
        {
            Bounds b;
            if (!SpaceBounds(go, space, out b)) return new Rect();
            return Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z);
        }

        static bool MeshBottom(GameObject go, Transform space, out float bottom)
        {
            Bounds b;
            bool any = SpaceBounds(go, space, out b);
            bottom = any ? b.min.y : 0f;
            return any;
        }

        static float HeightOf(GameObject go, Transform space)
        {
            Bounds b;
            return SpaceBounds(go, space, out b) ? b.size.y : 0f;
        }

        // The renderers' world boxes, turned into the given space (the hall only ever turns about the vertical, so heights stay exact).
        static bool SpaceBounds(GameObject go, Transform space, out Bounds bounds)
        {
            bounds = new Bounds();
            bool any = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                Bounds wb = r.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = wb.center + new Vector3((i & 1) == 0 ? -wb.extents.x : wb.extents.x,
                                                         (i & 2) == 0 ? -wb.extents.y : wb.extents.y,
                                                         (i & 4) == 0 ? -wb.extents.z : wb.extents.z);
                    Vector3 p = space.InverseTransformPoint(corner);
                    if (!any) { bounds = new Bounds(p, Vector3.zero); any = true; } else bounds.Encapsulate(p);
                }
            }
            return any;
        }
    }
}

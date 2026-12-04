using System.Collections.Generic;
using Combat;
using Fighters;
using UnityEngine;
using Weaponary;

namespace Game
{
    /// <summary>
    /// The table-top display: a floor disc plus "puppet" fighters that only stand and idle.
    /// Used for the 3-fighter selection (ShowCandidates) and for the hub (ShowSingle).
    /// On the selection screen the waiting heroes of the roster pass the time at the camp spots around the edge (ShowRosterCamp);
    /// the Roster button calls them into the circle instead of the recruits (SetRosterMode).
    /// Stage space: +Z points away from the viewer, so puppets are rotated 180 degrees to face the camera.
    /// </summary>
    public sealed class RosterStage : MonoBehaviour
    {
        sealed class Slot
        {
            public FighterData data;
            public GameObject puppet;
            public Vector3 homePos;
            public float baseScale;     // the prefab's own scale (0.05)
            public float homeScaleMul;  // 1 = normal
        }

        /// <summary>One thing a waiting hero can do at a camp spot: an animation in place of the idle, a prop beside them, maybe a tool in hand. Silent.</summary>
        [System.Serializable]
        public sealed class CampActivity
        {
            public string label = "Activity";
            [Tooltip("Played in place of the idle. Empty (and Own Weapon off) = this activity is skipped.")]
            public AnimationClip clip;
            [Tooltip("Play once and stay in the last pose. Off = repeat it.")]
            public bool holdLastFrame;
            [Tooltip("Seconds of rest between two repeats (a breather between swings), picked between X and Y. Only for clips that do not loop by themselves.")]
            public Vector2 restSeconds = Vector2.zero;
            [Tooltip("The hero takes their own weapon (picked like on the selection screen) and uses its attack animation; the clip above is the fallback.")]
            public bool ownWeapon;
            [Tooltip("A weapon put in their hand for the job (woodcutter's axe, knife). Ignored with Own Weapon.")]
            public WeaponDefinition tool;
            [Tooltip("Any other model put in the right hand (a fishing rod). At the fighter's scale.")]
            public GameObject handProp;
            public Vector3 handPropOffset;
            public Vector3 handPropEuler;

            [Header("Hero")]
            [Tooltip("Turn of the hero in degrees. 0 = facing you.")]
            public float heroYaw;
            [Tooltip("Shift of the hero from the spot, in fighter units (a fighter is about 2 tall). Y lifts them onto a bed or a bench.")]
            public Vector3 heroOffset;

            [Header("Prop")]
            public GameObject prop;
            [Tooltip("Where the prop stands, from the spot, in fighter units: +Z in front of the hero, +X to the hero's right.")]
            public Vector3 propOffset;
            [Tooltip("Turn of the prop in degrees, on top of the hero's turn.")]
            public float propYaw;
            [Tooltip("1 = the prop at the fighter's scale (KayKit props match KayKit characters).")]
            public float propScale = 1f;
            [Tooltip("Optional: replaces every material of the prop (a model that came in without its own).")]
            public Material propMaterial;
        }

        const float SlotSpacing = 0.22f;
        const float PuppetY = 0.01f;
        const float SelectedScaleMul = 1.35f;
        static readonly Vector3 DefaultFront = new Vector3(0f, PuppetY, -0.14f);

        [Header("Layout (move these child objects in the prefab)")]
        [SerializeField] Transform[] candidateSlots;   // where the candidates stand
        [SerializeField] Transform frontSlot;          // where the inspected candidate steps to
        [SerializeField] Transform hubSlot;            // where your fighter stands in the hub
        [Tooltip("Leave empty to build a plain floor disc in code.")]
        [SerializeField] GameObject floorObject;

        [Header("Name labels")]
        [Tooltip("Empty space between the top of the head and the bottom of the name label (fighter-local units). Bigger = higher.")]
        [SerializeField] float nameplateGap = 0.15f;

        [Header("Standing poses (the idle of a fighter on the table, by what he holds)")]
        [Tooltip("The Animation Pack of the arena. Empty = found in the scene (the arena's fighter spawner has it).")]
        [SerializeField] AnimationPack animationPack;
        [Tooltip("Two-handed weapons: the two-handed stance from the pack (both hands on the weapon). Tick off to use the normal idle.")]
        [SerializeField] bool twoHandStance = true;
        [Tooltip("Sword + shield and dual wield: the raised-guard stance (the unarmed combat idle from the pack, both arms up and apart), so the weapons do not cross each other. Tick off to use the normal idle. Or drag your own clips onto the two fields below.")]
        [SerializeField] bool guardStance = true;
        [Tooltip("Your own idle clip for a fighter with a shield (overrides the guard stance). Empty = guard stance.")]
        [SerializeField] AnimationClip shieldIdle;
        [Tooltip("Your own idle clip for a dual-wielding fighter (overrides the guard stance). Empty = guard stance.")]
        [SerializeField] AnimationClip dualIdle;

        [Header("Roster camp (selection screen). Filled by Tools > Kaiju > Game > Set Up Roster Camp")]
        [Tooltip("Where the waiting heroes of the roster pass the time (move these child objects in the prefab). Empty = four spots around the edge of the floor.")]
        public Transform[] campSpots;
        [Tooltip("What they do there. Each hero gets a different one, picked at random every time the screen opens. Silent.")]
        public List<CampActivity> campActivities = new List<CampActivity>();
        [Tooltip("Relaxed standing poses for the roster heroes when the Roster button calls them into the circle (one per hero, in turn). Empty = the normal idle.")]
        public List<AnimationClip> atEaseClips = new List<AnimationClip>();
        [Tooltip("Roster heroes in the circle hold a weapon of their style. Off = they stand at ease, empty-handed (a shield and a sword would cross in a relaxed pose).")]
        public bool rosterHoldWeapons = false;

        public const int CampSpotCount = 4;
        public static readonly Vector3[] DefaultCampSpots =
        {
            new Vector3(-0.32f, PuppetY, 0.26f), new Vector3(0.32f, PuppetY, 0.26f),
            new Vector3(-0.36f, PuppetY, -0.10f), new Vector3(0.36f, PuppetY, -0.10f)
        };
        public static readonly float[] DefaultCampYaw = { -25f, 25f, -50f, 50f };   // turned a little towards the middle

        Vector3 FrontPos { get { return frontSlot != null ? frontSlot.localPosition : DefaultFront; } }

        FighterCatalog _catalog;
        List<WeaponDefinition> _showcase;
        LoadoutPool _pool;
        readonly System.Random _rng = new System.Random();
        readonly List<Slot> _slots = new List<Slot>();
        readonly List<Slot> _heroSlots = new List<Slot>();        // the roster heroes in the circle (shown by the Roster button)
        readonly List<GameObject> _camp = new List<GameObject>();  // the roster heroes at the camp spots, and their props
        bool _rosterMode;
        int _selected = -1;

        public int SelectedIndex { get { return _selected; } }
        /// <summary>True while the roster heroes stand in the circle (the recruits are hidden).</summary>
        public bool ShowingRoster { get { return _rosterMode; } }
        List<Slot> Active { get { return _rosterMode ? _heroSlots : _slots; } }

        public void Init(FighterCatalog catalog, List<WeaponDefinition> showcaseWeapons, LoadoutPool loadoutPool = null)
        {
            _catalog = catalog;
            _showcase = showcaseWeapons;
            _pool = loadoutPool;
            if (floorObject == null) BuildFloor();
        }

        void BuildFloor()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            floor.name = "Floor";
            var col = floor.GetComponent<Collider>();
            if (col != null) Destroy(col);
            floor.transform.SetParent(transform, false);
            floor.transform.localPosition = new Vector3(0f, 0.003f, 0f);
            floor.transform.localScale = new Vector3(0.9f, 0.003f, 0.9f);
            var rend = floor.GetComponent<Renderer>();
            if (rend != null) rend.material.color = new Color(0.10f, 0.11f, 0.15f);
        }

        // ------------------------------------------------------------------ content
        public void ShowCandidates(List<FighterData> list)
        {
            ClearPuppets();
            int n = list.Count;
            for (int i = 0; i < n; i++) AddSlot(_slots, list[i], CirclePos(i, n), 1f, false);
            _selected = -1;
        }

        Vector3 CirclePos(int i, int n)
        {
            float x = (i - (n - 1) * 0.5f) * SlotSpacing;
            float z = 0.12f - 0.06f * Mathf.Abs(i - (n - 1) * 0.5f);   // gentle arc, outer fighters closer to the viewer
            Vector3 pos = new Vector3(x, PuppetY, z);
            if (candidateSlots != null && n <= candidateSlots.Length && i < candidateSlots.Length && candidateSlots[i] != null) pos = candidateSlots[i].localPosition;
            return pos;
        }

        // ------------------------------------------------------------------ the roster camp (selection screen)
        /// <summary>
        /// The waiting heroes of the roster (at most four): each one goes to a camp spot and does something mundane there, and a second,
        /// hidden copy stands ready in the circle for the Roster button. Call after ShowCandidates.
        /// </summary>
        public void ShowRosterCamp(List<FighterData> heroes)
        {
            foreach (var s in _heroSlots) if (s.puppet != null) Destroy(s.puppet);
            _heroSlots.Clear();
            foreach (var go in _camp) if (go != null) Destroy(go);
            _camp.Clear();

            var list = new List<FighterData>();
            if (heroes != null)
                foreach (var h in heroes)
                    if (h != null && list.Count < CampSpotCount) list.Add(h);

            var acts = new List<CampActivity>();
            if (campActivities != null)
                foreach (var a in campActivities)
                    if (a != null && (a.clip != null || a.ownWeapon)) acts.Add(a);
            for (int i = acts.Count - 1; i > 0; i--) { int j = _rng.Next(i + 1); var t = acts[i]; acts[i] = acts[j]; acts[j] = t; }
            if (list.Count > 0 && acts.Count == 0)
                Debug.LogWarning("[Roster] No camp activities on the RosterStage, so the roster heroes just stand at the camp. Run Tools > Kaiju > Game > Set Up Roster Camp.");

            _atEaseNext = _rng.Next(4);
            int n = list.Count;
            for (int i = 0; i < n; i++)
            {
                AddSlot(_heroSlots, list[i], CirclePos(i, n), 1f, true);
                Vector3 spot;
                float yaw;
                CampSpot(i, out spot, out yaw);
                SpawnCampHero(list[i], spot, yaw, acts.Count > 0 ? acts[i % acts.Count] : null);
            }
            SetRosterMode(false);
        }

        /// <summary>true: the roster heroes leave the camp and stand in the circle, the recruits step away. false: the other way round.</summary>
        public void SetRosterMode(bool on)
        {
            _rosterMode = on;
            _selected = -1;
            foreach (var s in _slots) if (s.puppet != null) s.puppet.SetActive(!on);
            foreach (var go in _camp) if (go != null) go.SetActive(!on);
            foreach (var s in _heroSlots)
            {
                if (s.puppet == null) continue;
                s.puppet.SetActive(on);
                s.puppet.transform.localPosition = s.homePos;
                s.puppet.transform.localScale = Vector3.one * (s.baseScale * s.homeScaleMul);
            }
        }

        void CampSpot(int i, out Vector3 pos, out float yaw)
        {
            int k = i % CampSpotCount;
            if (campSpots != null && i < campSpots.Length && campSpots[i] != null)
            {
                pos = campSpots[i].localPosition;
                yaw = campSpots[i].localEulerAngles.y;
                return;
            }
            pos = DefaultCampSpots[k];
            yaw = DefaultCampYaw[k];
        }

        // A hero at a camp spot: no name label, nothing to tap, no sounds, the activity's clip in place of the idle.
        void SpawnCampHero(FighterData d, Vector3 spot, float spotYaw, CampActivity act)
        {
            var model = _catalog != null ? _catalog.Find(d.modelId) : null;
            var prefab = model != null ? model.playerPrefab : null;
            if (prefab == null) return;   // the circle copy has already reported it

            var go = Instantiate(prefab, transform);
            go.name = prefab.name + " (camp)";
            float s = go.transform.localScale.x;
            var spotRot = Quaternion.Euler(0f, 180f + spotYaw, 0f);
            var heroRot = spotRot * Quaternion.Euler(0f, act != null ? act.heroYaw : 0f, 0f);
            go.transform.localRotation = heroRot;
            go.transform.localPosition = spot + (act != null ? spotRot * (act.heroOffset * s) : Vector3.zero);

            var identity = go.GetComponent<FighterIdentity>();
            if (identity == null) identity = go.AddComponent<FighterIdentity>();
            identity.Apply(d);

            Puppetize(go, false);
            Quieten(go);

            var anim = go.GetComponent<Animator>();
            var holder = go.GetComponent<WeaponHolder>();
            AnimationClip clip = act != null ? act.clip : null;
            if (act != null && holder != null)
            {
                if (act.ownWeapon)
                {
                    var def = PickShowcaseWeapon(d);
                    if (def != null)
                    {
                        holder.Equip(def);
                        if (def.attackClips != null && def.attackClips.Count > 0)
                        {
                            var swing = def.attackClips[_rng.Next(def.attackClips.Count)];
                            if (swing != null) clip = swing;
                        }
                    }
                }
                else if (act.tool != null) holder.Equip(act.tool);
            }
            if (act != null && act.handProp != null) AttachHandProp(go, holder, act);
            if (anim != null && clip != null) OverrideIdle(anim, clip);

            var loop = go.AddComponent<RosterCampLoop>();
            loop.Init(act != null && act.holdLastFrame, act != null ? act.restSeconds : Vector2.zero);
            _camp.Add(go);

            if (act != null && act.prop != null)
            {
                var p = Instantiate(act.prop, transform);
                p.name = act.prop.name + " (camp)";
                p.transform.localRotation = heroRot * Quaternion.Euler(0f, act.propYaw, 0f);
                p.transform.localPosition = spot + heroRot * (act.propOffset * s);
                p.transform.localScale = act.prop.transform.localScale * (s * Mathf.Max(0.01f, act.propScale));
                foreach (var c in p.GetComponentsInChildren<Collider>(true)) Destroy(c);
                foreach (var a in p.GetComponentsInChildren<AudioSource>(true)) { a.mute = true; a.enabled = false; }
                if (act.propMaterial != null)
                    foreach (var r in p.GetComponentsInChildren<Renderer>(true))
                    {
                        var mats = r.sharedMaterials;
                        for (int m = 0; m < mats.Length; m++) mats[m] = act.propMaterial;
                        r.sharedMaterials = mats;
                    }
                _camp.Add(p);
            }
        }

        void AttachHandProp(GameObject go, WeaponHolder holder, CampActivity act)
        {
            string socketName = holder != null ? holder.rightSocketName : "handslot.r";
            Transform socket = FindChild(go.transform, socketName);
            if (socket == null)
            {
                var anim = go.GetComponent<Animator>();
                if (anim != null && anim.isHuman) socket = anim.GetBoneTransform(HumanBodyBones.RightHand);
            }
            if (socket == null) return;
            var p = Instantiate(act.handProp, socket);
            p.transform.localPosition = act.handPropOffset;
            p.transform.localRotation = Quaternion.Euler(act.handPropEuler);
            foreach (var c in p.GetComponentsInChildren<Collider>(true)) Destroy(c);
        }

        static Transform FindChild(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var t = FindChild(root.GetChild(i), name);
                if (t != null) return t;
            }
            return null;
        }

        // Camp heroes only act: the fight scripts that could play a voice, a spawn or a cheer are switched off, and so is every sound on them.
        static void Quieten(GameObject go)
        {
            var brain = go.GetComponent<FighterBrain>();      if (brain != null) brain.enabled = false;
            var fa = go.GetComponent<FighterAnimation>();     if (fa != null) fa.enabled = false;
            var ma = go.GetComponent<MeleeAnimator>();        if (ma != null) ma.enabled = false;
            foreach (var a in go.GetComponentsInChildren<AudioSource>(true)) { a.mute = true; a.enabled = false; }
            var anim = go.GetComponent<Animator>();
            if (anim != null) anim.applyRootMotion = false;   // sitting down or lying down must not walk them off their spot
        }

        public void ShowSingle(FighterData d)
        {
            ClearPuppets();
            AddSlot(_slots, d, hubSlot != null ? hubSlot.localPosition : new Vector3(0f, PuppetY, -0.04f), SelectedScaleMul, false);
            _selected = -1;
        }

        void AddSlot(List<Slot> list, FighterData d, Vector3 pos, float scaleMul, bool atEase)
        {
            var go = SpawnPuppet(d, pos, atEase);
            if (go == null) return;
            var s = new Slot
            {
                data = d,
                puppet = go,
                homePos = pos,
                baseScale = go.transform.localScale.x,
                homeScaleMul = scaleMul
            };
            go.transform.localScale = Vector3.one * (s.baseScale * scaleMul);
            list.Add(s);
        }

        void ClearPuppets()
        {
            foreach (var s in _slots) if (s.puppet != null) Destroy(s.puppet);
            _slots.Clear();
            foreach (var s in _heroSlots) if (s.puppet != null) Destroy(s.puppet);
            _heroSlots.Clear();
            foreach (var go in _camp) if (go != null) Destroy(go);
            _camp.Clear();
            _rosterMode = false;
        }

        // atEase: a roster hero called into the circle (a relaxed pose, empty-handed unless rosterHoldWeapons).
        int _atEaseNext;

        GameObject SpawnPuppet(FighterData d, Vector3 localPos, bool atEase = false)
        {
            var model = _catalog != null ? _catalog.Find(d.modelId) : null;
            var prefab = model != null ? model.playerPrefab : null;
            if (prefab == null)
            {
                Debug.LogError("[Roster] No player prefab for model '" + d.modelId + "'.");
                return null;
            }

            var go = Instantiate(prefab, transform);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            var identity = go.GetComponent<FighterIdentity>();
            if (identity == null) identity = go.AddComponent<FighterIdentity>();
            identity.Apply(d);

            Puppetize(go);

            var holder = go.GetComponent<WeaponHolder>();
            if (!atEase)
            {
                var def = PickShowcaseWeapon(d);
                if (def != null && holder != null) { holder.Equip(def); ApplyStance(go, def); }
            }
            else
            {
                if (rosterHoldWeapons)
                {
                    var def = PickShowcaseWeapon(d);
                    if (def != null && holder != null) holder.Equip(def);
                }
                go.transform.localRotation = Quaternion.Euler(0f, 180f + (float)(_rng.NextDouble() * 24.0 - 12.0), 0f);   // not all square to you
                if (atEaseClips != null && atEaseClips.Count > 0)
                {
                    var ease = atEaseClips[_atEaseNext++ % atEaseClips.Count];
                    var anim = go.GetComponent<Animator>();
                    if (ease != null && anim != null) OverrideIdle(anim, ease);
                }
            }

            var plate = go.AddComponent<FighterNameplate>();
            plate.gapAboveHead = nameplateGap;
            plate.Build(d);
            return go;
        }

        // ------------------------------------------------------------------ standing pose
        // The arena swaps the idle clip by what the fighter holds (FighterAnimation); the table puppets have no such component, so they all stood in the
        // one-handed idle: a greatsword hung beside the body and a shield or second weapon crossed the first. The pose is chosen here instead.
        AnimationPack _pack;
        bool _packSearched;
        bool _warnedNoPack;

        AnimationPack Pack()
        {
            if (animationPack != null) return animationPack;
            if (!_packSearched)
            {
                _packSearched = true;
                var spawner = FindFirstObjectByType<ArenaFighterSpawner>(FindObjectsInactive.Include);
                if (spawner != null) _pack = spawner.animationPack;
            }
            return _pack;
        }

        void ApplyStance(GameObject go, WeaponDefinition def)
        {
            var pack = Pack();
            var anim = go.GetComponent<Animator>();
            if (pack == null || anim == null || pack.idleOriginal == null || def == null) return;

            AnimationClip clip = null;
            switch (def.weaponClass)
            {
                case WeaponClass.TwoHand:
                    if (twoHandStance) clip = pack.idleTwoHand;
                    break;
                case WeaponClass.OneHandAndShield:
                case WeaponClass.ShieldOnly:
                    clip = shieldIdle != null ? shieldIdle : (guardStance ? pack.idleUnarmed : null);
                    break;
                case WeaponClass.DualOneHand:
                    // a large fighter's two-handed weapon with a one-handed one in the other hand is a "dual" loadout that swings like a two-hander
                    if (def.largeOnly && twoHandStance && pack.idleTwoHand != null) clip = pack.idleTwoHand;
                    else clip = dualIdle != null ? dualIdle : (guardStance ? pack.idleUnarmed : null);
                    break;
            }
            if (clip == null) return;
            OverrideIdle(anim, clip);
        }

        // Puts this clip in place of the idle of this one puppet.
        void OverrideIdle(Animator anim, AnimationClip clip)
        {
            var pack = Pack();
            if (pack == null || pack.idleOriginal == null || anim == null || clip == null)
            {
                if (!_warnedNoPack && clip != null) { _warnedNoPack = true; Debug.LogWarning("[Roster] No Animation Pack found, so the table puppets keep their normal idle (no stances, camp activities or relaxed poses)."); }
                return;
            }

            var rac = anim.runtimeAnimatorController;
            if (rac == null) return;
            // each puppet gets its own override controller (the one on the prefab is shared by every fighter)
            AnimatorOverrideController aoc;
            var existing = rac as AnimatorOverrideController;
            if (existing != null)
            {
                aoc = new AnimatorOverrideController(existing.runtimeAnimatorController);
                var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
                existing.GetOverrides(pairs);
                aoc.ApplyOverrides(pairs);
            }
            else aoc = new AnimatorOverrideController(rac);
            aoc[pack.idleOriginal] = clip;
            anim.runtimeAnimatorController = aoc;
        }

        // Display only: no AI, no movement, no physics. (BattleManager ignores disabled units.)
        static void Puppetize(GameObject go, bool tappable = true)
        {
            foreach (var seeker in go.GetComponents<WeaponSeeker>()) seeker.enabled = false;

            var ai = go.GetComponent<MeleeAI>();         if (ai != null) ai.enabled = false;
            var combat = go.GetComponent<MeleeCombat>(); if (combat != null) combat.enabled = false;
            var motor = go.GetComponent<MeleeMotor>();   if (motor != null) motor.enabled = false;

            var rb = go.GetComponent<Rigidbody>();
            if (rb != null) rb.isKinematic = true;

            if (!tappable) return;
            // A generous tap target (the fighters are only ~9 cm tall).
            var cap = go.AddComponent<CapsuleCollider>();
            cap.direction = 1;
            cap.center = new Vector3(0f, 1f, 0f);
            cap.height = 2f;
            cap.radius = 0.6f;
        }

        // Every fighter stands there with a weapon of the style they prefer, whatever their model carries by itself.
        WeaponDefinition PickShowcaseWeapon(FighterData d)
        {
            // 1) a random loadout of the preferred style from the loadout pool (any weapon, any shield, fist pairs ...)
            if (_pool != null && _pool.HasAnything)
            {
                var rolled = d.hasPreferredClass ? _pool.RollFor(d.preferredClass, _rng) : _pool.Roll(_rng);
                if (rolled != null) return rolled;
            }

            // 2) the showcase list of the GameController (only definitions that exist and match)
            var matches = new List<WeaponDefinition>();
            var any = new List<WeaponDefinition>();
            if (_showcase != null)
                foreach (var w in _showcase)
                {
                    if (w == null) continue;
                    any.Add(w);
                    if (d.hasPreferredClass && w.weaponClass == d.preferredClass) matches.Add(w);
                }
            if (matches.Count > 0) return matches[Random.Range(0, matches.Count)];

            // 3) nothing of that style: still never empty-handed
            return any.Count > 0 ? any[Random.Range(0, any.Count)] : null;
        }

        // ------------------------------------------------------------------ selection
        public bool TryPick(Vector2 screenPos, Camera cam, out int index)
        {
            index = -1;
            if (cam == null) return false;

            var ray = cam.ScreenPointToRay(screenPos);
            float best = float.MaxValue;
            var slots = Active;
            foreach (var hit in Physics.RaycastAll(ray, 10f))
            {
                for (int i = 0; i < slots.Count; i++)
                {
                    var p = slots[i].puppet;
                    if (p == null) continue;
                    if (hit.collider.transform.IsChildOf(p.transform) && hit.distance < best)
                    {
                        best = hit.distance;
                        index = i;
                    }
                }
            }
            return index >= 0;
        }

        public void Select(int index) { _selected = index; }
        public void ClearSelection() { _selected = -1; }

        public FighterData DataAt(int index)
        {
            var slots = Active;
            return (index >= 0 && index < slots.Count) ? slots[index].data : null;
        }

        void Update()
        {
            float k = 1f - Mathf.Exp(-8f * Time.deltaTime);
            var slots = Active;
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                if (s.puppet == null) continue;

                bool sel = i == _selected;
                Vector3 targetPos = sel ? FrontPos : s.homePos;
                float targetMul = sel ? SelectedScaleMul : s.homeScaleMul;

                var t = s.puppet.transform;
                t.localPosition = Vector3.Lerp(t.localPosition, targetPos, k);
                float curMul = t.localScale.x / Mathf.Max(0.0001f, s.baseScale);
                t.localScale = Vector3.one * (s.baseScale * Mathf.Lerp(curMul, targetMul, k));
            }
        }
    }
}

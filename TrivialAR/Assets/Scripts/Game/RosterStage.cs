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

            [Header("Second prop (optional)")]
            [Tooltip("Another model: a log pile behind the woodcutter, a pumpkin on the carving table.")]
            public GameObject extraProp;
            [Tooltip("From the spot, in fighter units, turned with the hero like the prop. Ignored for Y when On Top Of Prop.")]
            public Vector3 extraPropOffset;
            public float extraPropYaw;
            [Tooltip("1 = at the fighter's scale.")]
            public float extraPropScale = 1f;
            [Tooltip("Stands on top of the first prop (centred on it; the offset still shifts it sideways).")]
            public bool extraOnTopOfProp;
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

        [Header("Ground. Filled by Tools > Kaiju > Game > Set Up Roster Camp")]
        [Tooltip("Stands in for the plain floor disc, scaled to cover the same area (KayKit building_dirt). Empty = the disc.")]
        public GameObject groundModel;
        [Tooltip("Lies under each waiting hero at the camp (KayKit carpet_round_large). Empty = none.")]
        public GameObject campRugModel;
        [Tooltip("How wide a camp rug is, in stage units (the floor disc is 0.9 across).")]
        public float campRugDiameter = 0.22f;
        [Tooltip("A camp prop called Campfire... gets flames and a warm light on it.")]
        public bool lightCampfires = true;
        [Tooltip("A hero with a lying clip (Lie_...) and a prop is laid on that prop: turned along it, head at the pillow, centred, on the mattress. " +
                 "KayKit bed_floor has its pillow at its -Z end; untick if your bed has it at the other end (the head then lands on the foot end).")]
        public bool bedPillowAtBack = true;
        [Tooltip("Fishing (a hand prop whose name contains 'fishing'): its line hangs straight down and a pond lies under the tip. While the activity's Hand Prop Euler " +
                 "is (0,0,0) the rod is also pointed forward, raised this many degrees above level; set Hand Prop Euler to place the rod by hand instead.")]
        public float fishingRodLift = 20f;
        [Tooltip("Fishing: a pond under the rod's tip, this wide in fighter units (a fighter is about 2 tall). 0 = no pond.")]
        public float fishingPondDiameter = 1.8f;

        public const int CampSpotCount = 3;            // the roster holds SaveData.RosterMax (4) heroes: one active, three waiting
        // left, behind the middle, right: well clear of the dirt patch, but still on screen behind the recruits
        public static readonly Vector3[] DefaultCampSpots =
        {
            new Vector3(-0.95f, PuppetY, 0.70f), new Vector3(0f, PuppetY, 0.90f), new Vector3(0.95f, PuppetY, 0.70f)
        };
        public static readonly float[] DefaultCampYaw = { -25f, 0f, 25f };   // turned a little towards the middle
        // where the camp spots were before (Set Up Roster Camp moves markers still standing there to the new spots)
        public static readonly Vector3[] OldCampSpots =
        {
            new Vector3(-0.32f, PuppetY, 0.26f), new Vector3(0.32f, PuppetY, 0.26f),
            new Vector3(-0.36f, PuppetY, -0.10f), new Vector3(0.36f, PuppetY, -0.10f)
        };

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
        GameObject _builtFloor;            // the disc made by BuildFloor (when the prefab has no floorObject)
        GameObject _ground;                // groundModel, in place of the disc
        float _floorDiameter = 0.9f;

        public int SelectedIndex { get { return _selected; } }
        /// <summary>True while the roster heroes stand in the circle (the recruits are hidden).</summary>
        public bool ShowingRoster { get { return _rosterMode; } }
        List<Slot> Active { get { return _rosterMode ? _heroSlots : _slots; } }

        /// <summary>The fighters' Animation Pack (the arena is not on the table yet, so the stage cannot find it by itself). Needed for the stances, camp activities and relaxed poses.</summary>
        [Header("Diagnostics")]
        [Tooltip("Logs once per screen, about 1.5 s after the fighters appear, whether each table fighter's Animator is really running (lines start with [RosterAnim]). Turn off when done.")]
        public bool logAnimators = true;

        // Two samples 0.5 s apart: if normalizedTime does not move, that Animator is frozen; the line says what it has.
        System.Collections.IEnumerator ProbeAnimators(string what)
        {
            yield return new WaitForSeconds(1f);
            var anims = GetComponentsInChildren<Animator>(false);
            var t0 = new float[anims.Length];
            for (int i = 0; i < anims.Length; i++)
                if (anims[i] != null && anims[i].isInitialized) t0[i] = anims[i].GetCurrentAnimatorStateInfo(0).normalizedTime;
            yield return new WaitForSeconds(0.5f);
            var sb = new System.Text.StringBuilder();
            sb.Append("[RosterAnim] ").Append(what).Append(": ").Append(anims.Length).Append(" animators, timeScale=").Append(Time.timeScale)
              .Append(", pack=").Append(Pack() != null ? Pack().name : "NONE").Append('\n');
            for (int i = 0; i < anims.Length; i++)
            {
                var a = anims[i];
                if (a == null) continue;
                var rac = a.runtimeAnimatorController;
                sb.Append("  ").Append(a.gameObject.name).Append(": enabled=").Append(a.enabled).Append(" active=").Append(a.isActiveAndEnabled)
                  .Append(" init=").Append(a.isInitialized).Append(" speed=").Append(a.speed).Append(" cull=").Append(a.cullingMode)
                  .Append(" update=").Append(a.updateMode).Append(" avatar=").Append(a.avatar != null ? a.avatar.name + (a.avatar.isValid ? "" : "(INVALID)") : "none")
                  .Append(" ctrl=").Append(rac != null ? rac.GetType().Name + " '" + rac.name + "'" : "none");
                if (a.isInitialized)
                {
                    var st = a.GetCurrentAnimatorStateInfo(0);
                    var clips = a.GetCurrentAnimatorClipInfo(0);
                    sb.Append(" state=").Append(st.fullPathHash).Append(" len=").Append(st.length.ToString("0.00"))
                      .Append(" t0=").Append(t0[i].ToString("0.000")).Append(" t1=").Append(st.normalizedTime.ToString("0.000"))
                      .Append(" clip=").Append(clips.Length > 0 && clips[0].clip != null ? clips[0].clip.name : "none");
                }
                var behaviours = a.GetComponents<MonoBehaviour>();
                sb.Append(" on:");
                foreach (var b in behaviours) if (b != null && b.enabled) sb.Append(' ').Append(b.GetType().Name);
                sb.Append('\n');
            }
            Debug.Log(sb.ToString(), this);
        }

        void Probe(string what)
        {
            if (logAnimators && isActiveAndEnabled) StartCoroutine(ProbeAnimators(what));
        }

        public void SetAnimationPack(AnimationPack pack)
        {
            if (pack == null || animationPack != null) return;
            _pack = pack;
            _packSearched = true;
        }

        public void Init(FighterCatalog catalog, List<WeaponDefinition> showcaseWeapons, LoadoutPool loadoutPool = null)
        {
            _catalog = catalog;
            _showcase = showcaseWeapons;
            _pool = loadoutPool;
            if (floorObject == null) BuildFloor();
            ApplyGround();
        }

        // ------------------------------------------------------------------ ground (dirt patch, camp rugs)
        // The ground model takes the place of the floor disc: as wide across as the disc, its top at the puppets' feet. The disc is only hidden.
        void ApplyGround()
        {
            var disc = floorObject != null ? floorObject : _builtFloor;
            Bounds db;
            if (disc != null && LocalBounds(disc, out db)) _floorDiameter = Mathf.Max(0.01f, Mathf.Max(db.size.x, db.size.z));
            if (groundModel == null || _ground != null) return;

            _ground = Instantiate(groundModel, transform);
            _ground.name = "Ground (" + groundModel.name + ")";
            Inert(_ground);
            if (!FitFlat(_ground, _floorDiameter, PuppetY, Vector3.zero)) { Destroy(_ground); _ground = null; return; }
            if (disc != null) foreach (var r in disc.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        }

        // Scales a flat model so its narrower side is `diameter` across (a hexagon: across the flats), centred on `centre`, its top at `topY`.
        bool FitFlat(GameObject go, float diameter, float topY, Vector3 centre)
        {
            var baseScale = go.transform.localScale;
            go.transform.localPosition = Vector3.zero;
            Bounds b;
            if (!LocalBounds(go, out b)) return false;
            float across = Mathf.Min(b.size.x, b.size.z);
            if (across < 1e-5f) return false;
            float k = diameter / across;
            go.transform.localScale = baseScale * k;
            go.transform.localPosition = new Vector3(centre.x - b.center.x * k, topY - b.max.y * k, centre.z - b.center.z * k);
            return true;
        }

        // The bounds of a model's meshes in this stage's own space (unaffected by how the stage is turned on the table).
        bool LocalBounds(GameObject go, out Bounds b)
        {
            b = default(Bounds);
            bool any = false;
            var toLocal = transform.worldToLocalMatrix;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = mf.sharedMesh;
                if (mesh == null) continue;
                var mb = mesh.bounds;
                var m = toLocal * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    var p = m.MultiplyPoint3x4(corner);
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                    else b.Encapsulate(p);
                }
            }
            return any;
        }

        // A prop that only sits there: nothing to bump into, no sounds.
        static void Inert(GameObject go)
        {
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var a in go.GetComponentsInChildren<AudioSource>(true)) { a.mute = true; a.enabled = false; }
        }

        void SpawnRug(Vector3 spot, float spotYaw)
        {
            if (campRugModel == null) return;
            var rug = Instantiate(campRugModel, transform);
            rug.name = campRugModel.name + " (camp)";
            rug.transform.localRotation = Quaternion.Euler(0f, spotYaw, 0f) * campRugModel.transform.localRotation;
            Inert(rug);
            if (!FitFlat(rug, campRugDiameter, PuppetY - 0.0005f, spot)) { Destroy(rug); return; }
            _camp.Add(rug);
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
            _builtFloor = floor;
        }

        // ------------------------------------------------------------------ content
        public void ShowCandidates(List<FighterData> list)
        {
            ClearPuppets();
            int n = list.Count;
            for (int i = 0; i < n; i++) AddSlot(_slots, list[i], CirclePos(i, n), 1f, false);
            _selected = -1;
            Probe("selection");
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

        /// <summary>
        /// Test scene (Tools > Kaiju > Game > Build Camp Activity Test Scene): this hero does every camp activity at once, side by side in a row
        /// along +X, `spacing` stage units apart, behind the floor. Returns each activity's label and spot, in order.
        /// </summary>
        public List<KeyValuePair<string, Vector3>> ShowActivityGallery(FighterData hero, float spacing)
        {
            ClearPuppets();
            var shown = new List<KeyValuePair<string, Vector3>>();
            if (hero == null || campActivities == null) return shown;
            foreach (var a in campActivities)
            {
                if (a == null || (a.clip == null && !a.ownWeapon)) continue;
                var spot = new Vector3(shown.Count * spacing, PuppetY, 1.5f);
                SpawnCampHero(hero, spot, 0f, a);
                shown.Add(new KeyValuePair<string, Vector3>(a.label + (a.clip != null ? "  (" + a.clip.name + ")" : "  (own weapon)"), spot));
            }
            return shown;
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
            // a marker still at the first version's place (Set Up Roster Camp not run again yet) counts as unmoved: the new spot is used
            bool stale = campSpots != null && i < campSpots.Length && campSpots[i] != null && i < OldCampSpots.Length &&
                         (campSpots[i].localPosition - OldCampSpots[i]).sqrMagnitude < 1e-4f;
            if (campSpots != null && i < campSpots.Length && campSpots[i] != null && !stale)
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
            SpawnRug(spot, spotYaw);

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
            List<AnimationClip> swings = null;   // own weapon: its attacks, a different one on every repeat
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
                            swings = new List<AnimationClip>();
                            foreach (var ac in def.attackClips) if (ac != null && !swings.Contains(ac)) swings.Add(ac);
                            if (swings.Count > 0) clip = swings[_rng.Next(swings.Count)];
                        }
                    }
                }
                else if (act.tool != null) holder.Equip(act.tool);
            }
            GameObject handProp = null;
            if (act != null && act.handProp != null) handProp = AttachHandProp(go, holder, act);
            if (anim != null && clip != null) OverrideIdle(anim, clip);

            var loop = go.AddComponent<RosterCampLoop>();
            loop.Init(act != null && act.holdLastFrame, act != null ? act.restSeconds : Vector2.zero);
            if (anim != null && swings != null && Pack() != null)
                loop.CycleClips(anim.runtimeAnimatorController as AnimatorOverrideController, Pack().idleOriginal, swings);
            _camp.Add(go);

            if (handProp != null && act.handProp.name.IndexOf("fishing", System.StringComparison.OrdinalIgnoreCase) >= 0 && isActiveAndEnabled)
                StartCoroutine(AimRod(go, handProp, act.handPropEuler == Vector3.zero));

            if (act != null && act.prop != null)
            {
                bool lying = clip != null && clip.name.StartsWith("Lie", System.StringComparison.OrdinalIgnoreCase);
                var p = Instantiate(act.prop, transform);
                p.name = act.prop.name + " (camp)";
                p.transform.localRotation = heroRot * Quaternion.Euler(0f, act.propYaw, 0f);
                // a bed stands in the middle of the rug (its pivot is its centre); the hero is laid on it once the pose shows (LieOnProp)
                p.transform.localPosition = lying ? spot : spot + heroRot * (act.propOffset * s);
                if (lying && anim != null && anim.isHuman && isActiveAndEnabled) StartCoroutine(LieOnProp(go, p));
                p.transform.localScale = act.prop.transform.localScale * (s * Mathf.Max(0.01f, act.propScale));
                if (!lying) SitOnGround(p);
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

                // the campfire is lit (flames and a warm light on the logs)
                Bounds pb;
                if (lightCampfires && act.prop.name.StartsWith("Campfire", System.StringComparison.OrdinalIgnoreCase) && LocalBounds(p, out pb))
                    _camp.Add(CampFire.Build(transform, pb).gameObject);

                if (act.extraProp != null) SpawnExtraProp(act, spot, heroRot, s, p);
            }
            else if (act != null && act.extraProp != null) SpawnExtraProp(act, spot, heroRot, s, null);
        }

        // The activity's second prop. On top of the first one: centred on its top (in the stage's own space), then shifted by the offset.
        void SpawnExtraProp(CampActivity act, Vector3 spot, Quaternion heroRot, float s, GameObject under)
        {
            var e = Instantiate(act.extraProp, transform);
            e.name = act.extraProp.name + " (camp)";
            e.transform.localRotation = heroRot * Quaternion.Euler(0f, act.extraPropYaw, 0f);
            e.transform.localScale = act.extraProp.transform.localScale * (s * Mathf.Max(0.01f, act.extraPropScale));
            Inert(e);
            Vector3 pos = spot + heroRot * (act.extraPropOffset * s);
            Bounds ub, eb;
            if (act.extraOnTopOfProp && under != null && LocalBounds(under, out ub))
            {
                Vector3 side = heroRot * new Vector3(act.extraPropOffset.x, 0f, act.extraPropOffset.z) * s;
                e.transform.localPosition = new Vector3(ub.center.x, 0f, ub.center.z) + side;
                pos = e.transform.localPosition;
                float bottom = LocalBounds(e, out eb) ? eb.min.y - e.transform.localPosition.y : 0f;   // its lowest point, below its pivot
                pos.y = ub.max.y - bottom;
            }
            else pos.y = spot.y;
            e.transform.localPosition = pos;
            if (!act.extraOnTopOfProp || under == null) SitOnGround(e);
            _camp.Add(e);
        }

        // A model whose pivot is in its middle (KayKit log_A) would stand half in the ground: lifted until its lowest point is on the ground.
        void SitOnGround(GameObject go)
        {
            Bounds b;
            if (LocalBounds(go, out b) && b.min.y < PuppetY - 1e-5f)
                go.transform.localPosition += new Vector3(0f, PuppetY - b.min.y, 0f);
        }

        // The lying clip lays the hero along their own body line, wherever that points, at floor height: on a bed they lay crooked, half off it
        // and sunk into the mattress. A few frames in (the lying pose is showing by then) the hero is turned so head-to-feet runs along the bed,
        // head at the pillow, moved so the head rests on the pillow, and lifted onto the mattress. Hidden until then.
        // where the head lies, from the middle of the bed towards the pillow end, as a part of half the bed's length (Carl's placement by hand: 0.2)
        const float HeadAlongBed = 0.2f;

        System.Collections.IEnumerator LieOnProp(GameObject hero, GameObject bed)
        {
            var rends = new List<Renderer>();
            foreach (var r in hero.GetComponentsInChildren<Renderer>(false))
                if (r.enabled) { r.enabled = false; rends.Add(r); }   // only the ones that were showing come back
            int shown = 0;
            while (shown < 3)
            {
                yield return null;
                if (hero == null) yield break;
                if (bed == null) break;
                if (hero.activeInHierarchy) shown++;
            }
            if (bed != null) FitOnBed(hero, bed);
            foreach (var r in rends) if (r != null) r.enabled = true;
        }

        void FitOnBed(GameObject hero, GameObject bed)
        {
            var anim = hero.GetComponent<Animator>();
            if (anim == null || !anim.isHuman) return;
            var headBone = anim.GetBoneTransform(HumanBodyBones.Head);
            var footL = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
            var footR = anim.GetBoneTransform(HumanBodyBones.RightFoot);
            Bounds bb;
            if (headBone == null || footL == null || footR == null || !LocalBounds(bed, out bb)) return;

            var ht = hero.transform;
            Vector3 root = ht.localPosition;
            Vector3 head = transform.InverseTransformPoint(headBone.position);
            Vector3 feet = (transform.InverseTransformPoint(footL.position) + transform.InverseTransformPoint(footR.position)) * 0.5f;
            Vector3 body = head - feet;
            body.y = 0f;
            Vector3 pillowDir = bed.transform.localRotation * (bedPillowAtBack ? Vector3.back : Vector3.forward);
            pillowDir.y = 0f;
            if (body.sqrMagnitude < 1e-10f || pillowDir.sqrMagnitude < 1e-10f) return;
            pillowDir.Normalize();

            // turn about the hero's own pivot so feet-to-head points at the pillow
            float turnDeg = Vector3.SignedAngle(body, pillowDir, Vector3.up);
            var turn = Quaternion.Euler(0f, turnDeg, 0f);
            ht.localRotation = turn * ht.localRotation;
            head = root + turn * (head - root);

            // half the bed's length, in stage units (the longer side of its meshes, along its own Z)
            float halfLen = 0f;
            foreach (var mf in bed.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null)
                    halfLen = Mathf.Max(halfLen, mf.sharedMesh.bounds.extents.z * Mathf.Abs(mf.transform.lossyScale.z) / Mathf.Max(1e-6f, transform.lossyScale.z));
            if (halfLen <= 0f) halfLen = Mathf.Max(bb.extents.x, bb.extents.z);

            // the head on the pillow (about two thirds of the way from the middle to the end), the back on the mattress (about 60% of the bed's height)
            Vector3 headAt = new Vector3(bb.center.x, 0f, bb.center.z) + pillowDir * (halfLen * HeadAlongBed);
            float mattressTop = bb.min.y + bb.size.y * 0.6f;
            ht.localPosition = new Vector3(root.x + headAt.x - head.x, mattressTop, root.z + headAt.z - head.z);
            if (logAnimators)
                Debug.Log("[RosterCamp] " + hero.name + " laid on " + bed.name + ": turned " + turnDeg.ToString("0") + " deg, moved " +
                          ((ht.localPosition - root) / Mathf.Max(1e-6f, ht.localScale.x)).ToString("0.00") + " fighter units, bed half-length " +
                          (halfLen / Mathf.Max(1e-6f, ht.localScale.x)).ToString("0.00") + ".", this);
        }

        // Fishing: once the pose shows, the rod points forward over the water (raised fishingRodLift degrees), its line hangs straight down,
        // and a pond lies under the tip. The rod follows the hand from then on.
        System.Collections.IEnumerator AimRod(GameObject hero, GameObject rod, bool aim)
        {
            var rends = new List<Renderer>();
            foreach (var r in rod.GetComponentsInChildren<Renderer>(false))
                if (r.enabled) { r.enabled = false; rends.Add(r); }
            int shown = 0;
            while (shown < 3)
            {
                yield return null;
                if (hero == null || rod == null) yield break;
                if (hero.activeInHierarchy) shown++;
            }

            Vector3 up = transform.up;
            Vector3 fwd = Vector3.ProjectOnPlane(hero.transform.forward, up).normalized;
            Vector3 right = Vector3.Cross(up, fwd);
            Vector3 dir = Quaternion.AngleAxis(-fishingRodLift, right) * fwd;   // forward, tipped up
            if (aim) rod.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(-up, dir), dir);   // the rod's length is its +Y; its bend goes down
            else dir = rod.transform.up;   // placed by hand (Hand Prop Euler): only the line and the pond

            Transform line = null;
            foreach (var t in rod.GetComponentsInChildren<Transform>(true))
                if (t != rod.transform && t.name.IndexOf("line", System.StringComparison.OrdinalIgnoreCase) >= 0) { line = t; break; }
            Vector3 tipWorld;
            if (line != null)
            {
                line.gameObject.AddComponent<CampHangDown>().Init(transform);
                tipWorld = line.position;
            }
            else
            {
                Bounds rb = new Bounds(rod.transform.position, Vector3.zero);
                foreach (var r in rends) if (r != null) rb.Encapsulate(r.bounds);
                tipWorld = rod.transform.position + dir * Vector3.Dot(rb.max - rod.transform.position, dir);
            }
            foreach (var r in rends) if (r != null) r.enabled = true;

            if (fishingPondDiameter > 0f)
            {
                Vector3 tip = transform.InverseTransformPoint(tipWorld);
                float s = hero.transform.localScale.x;
                _camp.Add(BuildPond(new Vector3(tip.x, PuppetY, tip.z), fishingPondDiameter * s, hero.activeSelf));
            }
        }

        // A puddle of water: a blue disc in a slightly wider muddy rim, just above the ground. Primitives with the stage material (shows in an Android build).
        GameObject BuildPond(Vector3 centre, float diameter, bool active)
        {
            var pond = new GameObject("Pond (camp)");
            pond.transform.SetParent(transform, false);
            pond.transform.localPosition = centre;
            AddDisc(pond.transform, "Rim", diameter * 1.12f, 0.0004f, new Color(0.36f, 0.26f, 0.16f), 0.1f);
            AddDisc(pond.transform, "Water", diameter, 0.0008f, new Color(0.20f, 0.46f, 0.72f), 0.85f);
            pond.SetActive(active);
            return pond;
        }

        static void AddDisc(Transform parent, string name, float diameter, float lift, Color colour, float smoothness)
        {
            var d = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            d.name = name;
            var col = d.GetComponent<Collider>();
            if (col != null) Destroy(col);
            d.transform.SetParent(parent, false);
            d.transform.localScale = new Vector3(diameter, 0.0002f, diameter);   // a cylinder is 2 tall: 0.0004 thick
            d.transform.localPosition = new Vector3(0f, lift - 0.0002f, 0f);
            var rend = d.GetComponent<Renderer>();
            if (rend == null) return;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var mat = StageMaterials.Make(colour);
            if (mat == null) return;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            rend.material = mat;
        }

        GameObject AttachHandProp(GameObject go, WeaponHolder holder, CampActivity act)
        {
            string socketName = holder != null ? holder.rightSocketName : "handslot.r";
            Transform socket = FindChild(go.transform, socketName);
            if (socket == null)
            {
                var anim = go.GetComponent<Animator>();
                if (anim != null && anim.isHuman) socket = anim.GetBoneTransform(HumanBodyBones.RightHand);
            }
            if (socket == null) return null;
            var p = Instantiate(act.handProp, socket);
            p.transform.localPosition = act.handPropOffset;
            p.transform.localRotation = Quaternion.Euler(act.handPropEuler);
            foreach (var c in p.GetComponentsInChildren<Collider>(true)) Destroy(c);
            return p;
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

        // ------------------------------------------------------------------ the Expansion camp (Camp1)
        public const int ExpansionCampSpotCount = 6;
        // round the edge of the floor, no one in the middle: the three roster-camp spots at the back, three more nearer the sides
        static readonly Vector3[] ExpansionCampSpots =
        {
            new Vector3(-0.95f, PuppetY, 0.70f), new Vector3(0f, PuppetY, 0.90f), new Vector3(0.95f, PuppetY, 0.70f),
            new Vector3(-0.62f, PuppetY, 0.22f), new Vector3(0.62f, PuppetY, 0.22f), new Vector3(0f, PuppetY, 0.48f)
        };
        static readonly float[] ExpansionCampYaw = { -25f, 0f, 25f, -45f, 45f, 0f };

        readonly List<KeyValuePair<FighterData, List<GameObject>>> _expCamp = new List<KeyValuePair<FighterData, List<GameObject>>>();

        /// <summary>
        /// Camp1: the Expansion company (at most six) idling at six spots round the edge, nobody front and centre. Activities that would put a
        /// showcase weapon in their hands are left out (what they hold in the Expansion is their Armoury gear, shown in the Armoury preview).
        /// </summary>
        public void ShowExpansionCamp(List<FighterData> heroes)
        {
            ClearPuppets();
            _expCamp.Clear();

            var acts = new List<CampActivity>();
            if (campActivities != null)
                foreach (var a in campActivities)
                    if (a != null && a.clip != null && !a.ownWeapon) acts.Add(a);
            for (int i = acts.Count - 1; i > 0; i--) { int j = _rng.Next(i + 1); var t = acts[i]; acts[i] = acts[j]; acts[j] = t; }

            int n = 0;
            if (heroes != null)
                foreach (var h in heroes)
                {
                    if (h == null || n >= ExpansionCampSpotCount) continue;
                    int before = _camp.Count;
                    SpawnCampHero(h, ExpansionCampSpots[n], ExpansionCampYaw[n], acts.Count > 0 ? acts[n % acts.Count] : null);
                    var group = new List<GameObject>();
                    for (int k = before; k < _camp.Count; k++) group.Add(_camp[k]);
                    _expCamp.Add(new KeyValuePair<FighterData, List<GameObject>>(h, group));
                    n++;
                }
            _selected = -1;
            Probe("expansion camp");
        }

        /// <summary>
        /// Camp1 Armoury preview: this hero leaves their camp spot and stands front and centre holding 'loadout' (null = bare hands), with the
        /// quality of each piece (its aura). Called again on every change: the puppet is made afresh, so the pose always fits the gear.
        /// </summary>
        public void ShowFrontHero(FighterData d, WeaponDefinition loadout, WeaponRoll mainRoll, WeaponRoll offRoll)
        {
            foreach (var s in _slots) if (s.puppet != null) Destroy(s.puppet);
            _slots.Clear();
            foreach (var kv in _expCamp)
                foreach (var go in kv.Value) if (go != null) go.SetActive(kv.Key != d);
            if (d == null) return;

            var pos = hubSlot != null ? hubSlot.localPosition : new Vector3(0f, PuppetY, -0.04f);
            var puppet = SpawnPuppet(d, pos, false, true);
            if (puppet == null) return;
            var holder = puppet.GetComponent<WeaponHolder>();
            if (loadout != null && holder != null) { holder.Equip(loadout, mainRoll, offRoll); ApplyStance(puppet, loadout); }
            var slot = new Slot { data = d, puppet = puppet, homePos = pos, baseScale = puppet.transform.localScale.x, homeScaleMul = SelectedScaleMul };
            puppet.transform.localScale = Vector3.one * (slot.baseScale * SelectedScaleMul);
            _slots.Add(slot);
        }

        /// <summary>Camp1: the Armoury closed: the front hero goes and the camp is whole again.</summary>
        public void ClearFrontHero()
        {
            foreach (var s in _slots) if (s.puppet != null) Destroy(s.puppet);
            _slots.Clear();
            foreach (var kv in _expCamp)
                foreach (var go in kv.Value) if (go != null) go.SetActive(true);
        }

        public void ShowSingle(FighterData d)
        {
            ClearPuppets();
            AddSlot(_slots, d, hubSlot != null ? hubSlot.localPosition : new Vector3(0f, PuppetY, -0.04f), SelectedScaleMul, false);
            _selected = -1;
            Probe("single");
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

        GameObject SpawnPuppet(FighterData d, Vector3 localPos, bool atEase = false, bool noShowcase = false)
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
            if (noShowcase) { }   // Camp1: the caller equips the hero's own gear (Armoury preview)
            else if (!atEase)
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

            // the idle clips are imported without Loop Time: left alone they play once and freeze
            go.AddComponent<RosterCampLoop>().Init(false, Vector2.zero);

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
            // WeaponAnimatorBinder has already given this puppet its own override controller (made in code, so it has no name):
            // change that one in place. Swapping the controller again resets the Animator, and the puppets then stood frozen.
            var existing = rac as AnimatorOverrideController;
            if (existing != null && string.IsNullOrEmpty(existing.name))
            {
                existing[pack.idleOriginal] = clip;
                return;
            }
            // a controller asset is shared by every fighter: this puppet gets its own copy
            AnimatorOverrideController aoc;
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
            anim.Rebind();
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

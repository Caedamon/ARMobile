// File: Assets/Scripts/Game/ArShop/ArShopKeeper.cs
using System;
using System.Collections.Generic;
using Combat;
using Economy;
using Fighters;
using UnityEngine;
using Weaponary;

namespace Game
{
    /// <summary>
    /// Murray, the skeleton behind the counter. He is one of your own fighter models (Skeleton_Minion by default), turned into a puppet: no AI, no weapon,
    /// he just idles. On top of the idle he can
    ///  - play the Cheer and Pickup clips your fighters already have (through FighterAnimation, when an Animation Pack is given),
    ///  - nod while he talks, shake his head for "no", and (optional) flap his jaw if the rig has a bone with "jaw" in its name,
    ///  - say things in a speech bubble over his head: a greeting, a comment on the scroll you tapped, a remark after a purchase, and now
    ///    and then a line of small talk. WHAT he says comes from MerchantTalk (the same one the 2D shop uses); this class only shows it.
    /// The model has no facial animation, so the bubble, the nod and the jaw are what carry the mood.
    /// </summary>
    public sealed class ArShopKeeper : MonoBehaviour
    {
        [Header("Small talk")]
        [Tooltip("Seconds between remarks while nothing else is happening (a random time between the two).")]
        public Vector2 idleSeconds = new Vector2(13f, 24f);
        [Tooltip("Off = he only speaks when told to (the Hall of Legends turns it off: he comments on what you do there, never at random).")]
        public bool smallTalk = true;

        [Header("Speech bubble")]
        [Tooltip("How far the tip of the speech bubble floats above the top of his head, as a share of his height. Raise it if the bubble covers his head.")]
        [Range(0f, 1f)] public float bubbleLift = 0.3f;

        [Header("Body language")]
        public bool nodWhileTalking = true;
        [Tooltip("Flap the jaw while talking, if the rig has a bone with 'jaw' in its name.")]
        public bool flapJaw = true;
        public Vector3 jawAxis = new Vector3(1f, 0f, 0f);
        [Range(0f, 40f)] public float jawDegrees = 14f;

        /// <summary>How long his goodbye stays up before the shop closes.</summary>
        public const float FarewellSeconds = 3.2f;

        public bool HasModel { get { return _model != null; } }
        /// <summary>Where the speech bubble should hover (world position above the head).</summary>
        public Vector3 HeadTop { get; private set; }

        GameObject _model;
        Animator _animator;
        FighterAnimation _anim;
        Transform _jaw, _head;
        Quaternion _jawRest;
        ShopBubble _bubble;
        MerchantTalk _talk;
        readonly System.Random _rng = new System.Random();

        float _nextIdle, _talkUntil, _shakeUntil, _busyUntil;
        float _bubbleScaleRefHeight = 0.1f;
        Vector3 _headTopLocal;          // the top of his head in the model's own space (so it follows the stall around)

        // ------------------------------------------------------------------ building
        /// <summary>
        /// Puts the shopkeeper into the slot: the model comes from the fighter catalog. Returns false when no model could be made
        /// (the stall then still works, the speech bubble just floats where his head would be).
        /// </summary>
        public bool Build(FighterCatalog catalog, string modelId, AnimationPack pack, Transform slot, float scaleMul, ShopBubble bubble, MerchantTalk talk)
        {
            _bubble = bubble;
            _talk = talk != null ? talk : new MerchantTalk();

            var prefab = FindPrefab(catalog, modelId);
            if (prefab == null)
            {
                Debug.LogWarning("[ArShop] No fighter model '" + modelId + "' (or any Skeleton) in the Fighter Catalog: the stall has no shopkeeper. " +
                                 "Set 'Keeper Model Id' on the AR shop prefab to one of the catalog's model ids.", this);
                HeadTop = slot != null ? slot.position + Vector3.up * 0.14f : transform.position + Vector3.up * 0.14f;
                ScheduleIdle(2f);
                return false;
            }

            _model = Instantiate(prefab, slot != null ? slot : transform);
            _model.name = _talk.MerchantName + " (" + prefab.name + ")";
            _model.transform.localPosition = Vector3.zero;
            _model.transform.localRotation = Quaternion.identity;
            _model.transform.localScale = _model.transform.localScale * Mathf.Max(0.01f, scaleMul);

            Puppetize(_model);

            _animator = _model.GetComponent<Animator>();
            if (_animator == null) _animator = _model.GetComponentInChildren<Animator>();
            if (pack != null && _animator != null)
            {
                _anim = _model.GetComponent<FighterAnimation>();
                if (_anim == null) _anim = _model.AddComponent<FighterAnimation>();
                _anim.pack = pack;
                _anim.skipSpawn = true;
            }

            FindBones();
            MeasureHead();
            ScheduleIdle(3f);
            return true;
        }

        /// <summary>The model he is made from: the catalog's model of that id, else any small Skeleton (null when there is none).</summary>
        internal static GameObject FindPrefab(FighterCatalog catalog, string modelId)
        {
            if (catalog == null) return null;
            var m = !string.IsNullOrEmpty(modelId) ? catalog.Find(modelId) : null;
            GameObject p = Pick(m);
            if (p != null) return p;
            if (catalog.models != null)
                foreach (var mm in catalog.models)
                    if (mm != null && !string.IsNullOrEmpty(mm.id) && mm.id.IndexOf("Skeleton", StringComparison.OrdinalIgnoreCase) >= 0 && !mm.large)
                    {
                        p = Pick(mm);
                        if (p != null) return p;
                    }
            return null;
        }

        // the enemy version first: skeleton models are enemy-only archetypes, so they may have no player prefab
        static GameObject Pick(FighterCatalog.Model m)
        {
            if (m == null) return null;
            return m.enemyPrefab != null ? m.enemyPrefab : m.playerPrefab;
        }

        // Display only (the same switches the hub puppets get): no AI, no movement, no physics, no weapon.
        static void Puppetize(GameObject go)
        {
            foreach (var seeker in go.GetComponents<WeaponSeeker>()) seeker.enabled = false;
            var ai = go.GetComponent<MeleeAI>();         if (ai != null) ai.enabled = false;
            var combat = go.GetComponent<MeleeCombat>(); if (combat != null) combat.enabled = false;
            var motor = go.GetComponent<MeleeMotor>();   if (motor != null) motor.enabled = false;
            var rb = go.GetComponent<Rigidbody>();       if (rb != null) rb.isKinematic = true;
            var holder = go.GetComponent<WeaponHolder>();
            if (holder != null) holder.Unequip();
            // nobody should be able to tap him as a fighter
            foreach (var c in go.GetComponentsInChildren<Collider>()) c.enabled = false;
        }

        void FindBones()
        {
            if (_model == null) return;
            foreach (var t in _model.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (_jaw == null && n.Contains("jaw")) _jaw = t;
                if (_head == null && (n == "head" || n.EndsWith(".head") || n.EndsWith("_head"))) _head = t;
            }
            if (_jaw != null) _jawRest = _jaw.localRotation;
        }

        // where the top of his head is, and how tall he is (the bubble is sized from it)
        void MeasureHead()
        {
            var rends = _model.GetComponentsInChildren<Renderer>(false);
            bool any = false;
            Bounds b = new Bounds(_model.transform.position, Vector3.zero);
            foreach (var r in rends)
            {
                if (r == null || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            if (!any) { HeadTop = _model.transform.position + Vector3.up * 0.12f; return; }
            _bubbleScaleRefHeight = Mathf.Max(0.02f, b.size.y);
            HeadTop = new Vector3(b.center.x, b.max.y, b.center.z);
            _headTopLocal = _model.transform.InverseTransformPoint(HeadTop);
        }

        // ------------------------------------------------------------------ per frame
        void Update()
        {
            if (_bubble != null && HasModel)
            {
                // follow his head (he sways a little while talking)
                Vector3 top = _model.transform.TransformPoint(_headTopLocal);
                if (_head != null)
                {
                    Vector3 fromBone = _head.position + Vector3.up * (_bubbleScaleRefHeight * 0.25f);
                    if (fromBone.y > top.y) top = fromBone;
                }
                _bubble.transform.position = top + Vector3.up * (_bubbleScaleRefHeight * bubbleLift);
            }
            else if (_bubble != null) _bubble.transform.position = HeadTop;

            float now = Time.unscaledTime;
            if (now >= _nextIdle)
            {
                if (smallTalk && _bubble != null && !_bubble.IsShowing && now >= _busyUntil) SmallTalk();
                ScheduleIdle(0f);
            }
        }

        void LateUpdate()
        {
            if (_model == null) return;
            float now = Time.unscaledTime;
            bool talking = now < _talkUntil;

            // nodding: the whole model tips a few degrees; head shake: it turns a few degrees
            float pitch = 0f, yaw = 0f;
            if (talking && nodWhileTalking) pitch = Mathf.Sin(now * 9f) * 2.2f;
            if (now < _shakeUntil) yaw = Mathf.Sin((now - (_shakeUntil - 0.7f)) * 22f) * 11f * Mathf.Clamp01((_shakeUntil - now) / 0.3f);
            _model.transform.localRotation = Quaternion.Euler(pitch, yaw, 0f);

            // the jaw (after the Animator has posed the bones)
            if (_jaw != null && flapJaw)
            {
                float open = talking ? Mathf.Abs(Mathf.Sin(now * 16f)) : 0f;
                _jaw.localRotation = _jawRest * Quaternion.AngleAxis(open * jawDegrees, jawAxis.sqrMagnitude > 0f ? jawAxis.normalized : Vector3.right);
            }
        }

        void ScheduleIdle(float extra)
        {
            float lo = Mathf.Max(3f, Mathf.Min(idleSeconds.x, idleSeconds.y));
            float hi = Mathf.Max(lo, Mathf.Max(idleSeconds.x, idleSeconds.y));
            _nextIdle = Time.unscaledTime + extra + lo + (float)_rng.NextDouble() * (hi - lo);
        }

        // ------------------------------------------------------------------ saying things
        /// <summary>Says a line in the bubble (and nods / flaps the jaw while it is up).</summary>
        public void Say(string text, float seconds = 0f)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (_bubble != null) _bubble.Show(text, seconds);
            float len = seconds > 0f ? seconds : Mathf.Clamp(1.8f + text.Length * 0.05f, 2.4f, 6f);
            _talkUntil = Time.unscaledTime + Mathf.Min(len, 1.2f + text.Length * 0.05f);
            _busyUntil = Time.unscaledTime + len + 1.5f;
            ScheduleIdle(len);
        }

        /// <summary>Stops talking at once: the bubble goes and the jaw and nod stop.</summary>
        public void Hush()
        {
            if (_bubble != null && _bubble.IsShowing) _bubble.Hide();
            _talkUntil = 0f;
            _busyUntil = 0f;
        }

        /// <summary>How tall he stands (world units), measured when he was built. Used to size a speech bubble to him.</summary>
        public float Height { get { return _bubbleScaleRefHeight; } }

        void SmallTalk()
        {
            Say(_talk.Idle());
        }

        /// <summary>Roughly the middle of his body (world space): the stall uses it to tell whether a tap was on him.</summary>
        public Vector3 BodyCentre { get { return HeadTop - Vector3.up * (_bubbleScaleRefHeight * 0.5f); } }

        // ------------------------------------------------------------------ events from the stall
        /// <summary>The player tapped the shopkeeper himself: he says something (and sometimes waves).</summary>
        public void Poke()
        {
            if (_rng.NextDouble() < 0.35) Gesture("Cheer");
            SmallTalk();
        }

        public void Greet()
        {
            Gesture("Cheer");
            Say(_talk.Open());
        }

        /// <summary>He says goodbye (one thing if you bought, another if you did not). Returns how long the line should stay on screen.</summary>
        public float Farewell()
        {
            Say(_talk.Close(), FarewellSeconds);
            return FarewellSeconds;
        }

        /// <summary>The player tapped a scroll.</summary>
        public void OnBrowse(ShopItemDefinition item, ItemQuality quality)
        {
            Say(_talk.Browse(item, quality));
        }

        /// <summary>A Buy was tapped (it worked or it did not).</summary>
        public void OnPurchase(PurchaseResult result, ShopItemDefinition item, ItemQuality quality)
        {
            string line = _talk.Purchase(result, item, quality);
            switch (result)
            {
                case PurchaseResult.Ok:
                    Gesture(quality == ItemQuality.Legendary ? "Cheer" : "Pickup");
                    break;
                case PurchaseResult.NotEnoughGold:
                case PurchaseResult.StackFull:
                    _shakeUntil = Time.unscaledTime + 0.7f;
                    break;
            }
            Say(line);
        }

        // plays one of the fighters' clips (Cheer, Pickup); quietly does nothing when the model has no such state
        void Gesture(string which)
        {
            if (_anim != null)
            {
                float len = which == "Pickup" ? _anim.PlayPickup() : _anim.PlayCheer();
                if (len > 0f) return;
            }
            if (_animator != null && _animator.runtimeAnimatorController != null)
            {
                foreach (var p in _animator.parameters)
                    if (p.name == which && p.type == AnimatorControllerParameterType.Trigger) { _animator.SetTrigger(which); return; }
            }
        }
    }
}

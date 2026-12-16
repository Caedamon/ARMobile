using System.Collections.Generic;
using Combat;
using UnityEngine;

namespace Weaponary
{
    /// <summary>
    /// Lives on a fighter. Holds the equipped weapon: attaches the model to the hand,
    /// swaps the attack animation per attack, sets reach, and exposes damage via WeaponDamage.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WeaponHolder : MonoBehaviour
    {
        [Header("Hand sockets (bone names)")]
        public string rightSocketName = "handslot.r";
        public string leftSocketName  = "handslot.l";

        [Header("Large fighters")]
        [Tooltip("Large characters (Black Knight, Golems...) have a skeleton 1.2x the size of the medium ones inside a rig that is already scaled 2x, " +
                 "so their hands are 2.4x. A medium shield only gets the 2x, so it sat too small and too close. ON = the shield (and its offset) is " +
                 "scaled up by how much bigger the hand socket is. Medium fighters are not touched.")]
        public bool fitShieldsToBigHands = true;
        [Tooltip("Distance of a medium fighter's hand socket from its hand bone (y 0.096, z -0.057). Do not change unless the medium rigs change.")]
        public float mediumSocketDistance = 0.1116f;
        [Tooltip("Extra size on top of the automatic fit, for fine tuning. 1 = none.")]
        public float largeShieldExtraScale = 1f;

        [Header("Animation override")]
        [Tooltip("Name of the controller's original Attack_Light clip. Filled in automatically by the setup tool.")]
        public string lightAttackOriginalClip = "Melee_Unarmed_Punch";

        public WeaponDefinition Current { get; private set; }
        public bool IsArmed => Current != null;
        public bool HasShield
        {
            get
            {
                return Current != null &&
                       (Current.weaponClass == WeaponClass.OneHandAndShield || Current.weaponClass == WeaponClass.ShieldOnly);
            }
        }
        public float LastAttackDuration { get; private set; }

        // ---- quality of the pieces held right now (belongs to these instances, never to the shared WeaponDefinition)
        public WeaponRoll MainRoll { get; private set; }
        public WeaponRoll OffhandRoll { get; private set; }
        public WeaponQuality MainQuality { get { return WeaponRoll.QualityOf(MainRoll); } }
        public WeaponQuality OffhandQuality { get { return WeaponRoll.QualityOf(OffhandRoll); } }

        /// <summary>How much more (or less) damage the shield held takes away than a Normal one. 1 without a shield.</summary>
        public float ShieldDefenceMul
        {
            get { return HasShield ? WeaponQualityConfig.Current.DefenceMul(OffhandQuality) : 1f; }
        }

        Animator _animator;
        MeleeMotor _motor;
        AnimatorOverrideController _aoc;
        AnimationClip _originalAttack;
        float _baseAttackRange;
        bool _rangeCaptured;
        GameObject _rightVisual, _leftVisual;
        Quaternion _rightGrip = Quaternion.identity;   // the main-hand model's normal rotation in the socket (set in Equip)
        bool _shootGrip;
        QualityAura _rightAura, _leftAura;
        int _lastClipIndex = -1;
        bool _warned;

        void OnDestroy()
        {
            if (!gameObject.scene.isLoaded) return;      // the whole scene is going away: everything in it goes with it
            QualityAura.Detach(_rightAura);
            QualityAura.Detach(_leftAura);
        }

        void Awake()
        {
            _animator = GetComponent<Animator>();
            _motor = GetComponent<MeleeMotor>();
            if (_motor != null) { _baseAttackRange = _motor.attackRange; _rangeCaptured = true; }
        }

        public void Equip(WeaponDefinition def) { Equip(def, null, null); }

        /// <summary>Equips a weapon with the quality of THIS piece (null = Normal). The definition itself is never changed.</summary>
        public void Equip(WeaponDefinition def, WeaponRoll mainRoll, WeaponRoll offhandRoll)
        {
            Unequip();
            if (def == null) return;
            Current = def;
            MainRoll = mainRoll != null ? mainRoll : new WeaponRoll(WeaponQuality.Normal);
            OffhandRoll = offhandRoll != null ? offhandRoll : new WeaponRoll(WeaponQuality.Normal);

            var right = FindSocket(HumanBodyBones.RightHand, rightSocketName);
            if (def.visualPrefab != null && right != null)
            {
                _rightVisual = Attach(def.visualPrefab, right);
                WeaponPlacements.Place place;
                if (WeaponPlacements.TryRight(def.visualPrefab.name, out place))
                {
                    _rightVisual.transform.localRotation = place.rot;      // placed by hand in the Barbarian prefab (see WeaponPlacements)
                    _rightVisual.transform.localPosition = place.pos;
                }
                else
                {
                    _rightVisual.transform.localRotation = Quaternion.Euler(def.mainEuler);
                    _rightVisual.transform.localPosition = CreatorOffset(def.visualPrefab) + def.mainOffset;
                }
                _rightGrip = _rightVisual.transform.localRotation;
                _shootGrip = false;

                var wd = _rightVisual.GetComponent<WeaponDamage>();
                if (wd == null) wd = _rightVisual.AddComponent<WeaponDamage>();
                wd.baseDamage = def.baseDamage;
                // quality changes damage only (never reach); this is the one place it is applied, for every fighter alike
                wd.weaponScalar = def.damageScalar * WeaponQualityConfig.Current.DamageMultiplier(def, MainRoll, OffhandRoll);
                _rightAura = QualityAura.Attach(_rightVisual.transform, MainQuality, false);
            }

            bool usesOffhand = def.weaponClass == WeaponClass.DualOneHand ||
                               def.weaponClass == WeaponClass.OneHandAndShield ||
                               def.weaponClass == WeaponClass.ShieldOnly;
            if (usesOffhand && def.offhandVisualPrefab != null)
            {
                var left = FindSocket(HumanBodyBones.LeftHand, leftSocketName);
                if (left != null)
                {
                    _leftVisual = Attach(def.offhandVisualPrefab, left);
                    float fit = IsShield(def.offhandVisualPrefab) ? HandFit(left, leftSocketName) : 1f;
                    if (Mathf.Abs(fit - 1f) > 0.001f) _leftVisual.transform.localScale *= fit;
                    WeaponPlacements.Place place;
                    if (WeaponPlacements.TryLeft(def.offhandVisualPrefab.name, out place))
                    {
                        _leftVisual.transform.localRotation = place.rot;   // placed by hand in the Barbarian prefab (see WeaponPlacements)
                        _leftVisual.transform.localPosition = place.pos * fit;
                    }
                    else
                    {
                        _leftVisual.transform.localRotation = Quaternion.Euler(def.offhandEuler);
                        _leftVisual.transform.localPosition = CreatorOffset(def.offhandVisualPrefab) * fit + def.offhandOffset;
                    }
                    _leftAura = QualityAura.Attach(_leftVisual.transform, OffhandQuality, false);
                }
            }

            if (_motor != null) _motor.attackRange = def.reach;
        }

        /// <summary>
        /// While a ranged shot plays the main-hand model takes the weapon's Shoot Grip Turn on top of its grip; back to the grip otherwise.
        /// Called by FighterBrain on every state change; does nothing for weapons without a turn.
        /// </summary>
        public void SetShootGrip(bool shooting)
        {
            if (_rightVisual == null || Current == null) return;
            if (!shooting && !_shootGrip) return;
            _shootGrip = shooting;
            var turn = Current.shootGripTurn;
            _rightVisual.transform.localRotation = shooting && turn != Vector3.zero ? _rightGrip * Quaternion.Euler(turn) : _rightGrip;
        }

        public void Unequip()
        {
            QualityAura.Detach(_rightAura);      // the effects go back to the pool, they are not destroyed with the model
            QualityAura.Detach(_leftAura);
            _rightAura = null;
            _leftAura = null;
            MainRoll = null;
            OffhandRoll = null;
            if (_rightVisual != null) Destroy(_rightVisual);
            if (_leftVisual != null) Destroy(_leftVisual);
            _rightVisual = null;
            _leftVisual = null;

            if (_aoc != null && _originalAttack != null) _aoc[_originalAttack] = null; // null = back to original clip
            if (_motor != null && _rangeCaptured) _motor.attackRange = _baseAttackRange;
            Current = null;
        }

        /// <summary>
        /// Called by MeleeAnimator right before it triggers an attack.
        /// Returns true if a weapon clip was prepared (LastAttackDuration is then valid).
        /// </summary>
        public bool PrepareAttack()
        {
            LastAttackDuration = 0f;
            if (Current == null || Current.attackClips == null || Current.attackClips.Count == 0) return false;
            if (!EnsureOverride()) return false;

            var clip = PickClip(Current.attackClips);
            if (clip == null) return false;

            _aoc[_originalAttack] = clip;
            LastAttackDuration = Mathf.Max(0.35f, clip.length);
            return true;
        }
        
        /// <summary>Real-time combat: force a specific clip for the next attack. True if it was applied.</summary>
        public bool PrepareAttackClip(AnimationClip clip)
        {
            if (clip == null || !EnsureOverride()) return false;
            _aoc[_originalAttack] = clip;
            LastAttackDuration = Mathf.Max(0.35f, clip.length);
            return true;
        }

        // ---------- internals ----------

        // Where the KayKit creator placed each item in the hand slot (read from the characters' own FBX files).
        // None of them are rotated; shields sit 0.156 "outwards" from the hand. Unknown items stay at the slot origin.
        // Your WeaponDefinition's offhandOffset is added on top for fine tuning.
        static readonly Dictionary<string, Vector3> CreatorOffsets = new Dictionary<string, Vector3>
        {
            { "1H_Sword",         new Vector3(0f, 0.033f, 0f) },
            { "1H_Axe",           new Vector3(0f, 0.033f, 0f) },
            { "2H_Sword",         new Vector3(0f, 0.033f, 0f) },
            { "2H_Axe",           new Vector3(0f, 0.033f, 0f) },
            { "Orc_Axe",          new Vector3(0f, 0.033f, 0f) },
            { "1H_Sword_Offhand", new Vector3(0f, 0.017f, 0f) },
            { "1H_Axe_Offhand",   new Vector3(0f, 0.033f, 0f) },
            { "Orc_Club",         new Vector3(0f, 0.017f, 0f) },
        };
        static readonly Vector3 ShieldOffset = new Vector3(0f, 0.017f, 0.156f);

        static bool IsShield(GameObject prefab)
        {
            return prefab != null && prefab.name.ToLowerInvariant().Contains("shield");
        }

        // How much bigger than a medium fighter's hand this fighter's hand is (1 for medium fighters, 1.2 for the Large ones).
        float HandFit(Transform socket, string expectedName)
        {
            if (!fitShieldsToBigHands || socket == null) return 1f;
            if (!string.Equals(socket.name, expectedName, System.StringComparison.OrdinalIgnoreCase)) return 1f;   // humanoid fallback bone: leave alone
            Vector3 p = socket.localPosition;
            float dist = Mathf.Sqrt(p.y * p.y + p.z * p.z);
            float k = dist / Mathf.Max(0.0001f, mediumSocketDistance);
            if (k < 1.1f || k > 3f) k = 1f;   // medium (or something odd): keep exactly as before
            else k *= Mathf.Max(0.1f, largeShieldExtraScale);
            if (k != 1f && Debug.isDebugBuild) Debug.Log("[WeaponHolder] " + name + ": big hand, shield scaled x" + k.ToString("0.00"), this);
            return k;
        }

        static Vector3 CreatorOffset(GameObject prefab)
        {
            if (prefab == null) return Vector3.zero;
            Vector3 v;
            if (CreatorOffsets.TryGetValue(prefab.name, out v)) return v;
            if (prefab.name.ToLowerInvariant().Contains("shield")) return ShieldOffset;   // all five KayKit shields share this
            return Vector3.zero;
        }

        GameObject Attach(GameObject prefab, Transform socket)
        {
            var go = Instantiate(prefab, socket);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            Fighters.FighterIdentity.SetLayerRecursive(go.transform, socket.gameObject.layer);   // visible to this team's portrait camera
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) rb.isKinematic = true;
            return go;
        }

        bool EnsureOverride()
        {
            if (_aoc != null && _originalAttack != null) return true;
            if (_animator == null) _animator = GetComponent<Animator>();
            if (_animator == null) return false;

            var rac = _animator.runtimeAnimatorController;
            if (rac == null) { WarnOnce("Animator has no controller."); return false; }

            _aoc = rac as AnimatorOverrideController;
            if (_aoc == null)
            {
                _aoc = new AnimatorOverrideController(rac);
                _animator.runtimeAnimatorController = _aoc;
            }

            var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            _aoc.GetOverrides(pairs);
            foreach (var kv in pairs)
            {
                if (kv.Key != null && kv.Key.name == lightAttackOriginalClip) { _originalAttack = kv.Key; break; }
            }

            if (_originalAttack == null)
            {
                var names = new System.Text.StringBuilder();
                foreach (var kv in pairs) if (kv.Key != null) names.Append(kv.Key.name).Append(", ");
                WarnOnce($"Could not find original attack clip '{lightAttackOriginalClip}' in the controller. Clips available: {names}");
                return false;
            }
            return true;
        }

        AnimationClip PickClip(List<AnimationClip> list)
        {
            int n = list.Count;
            if (n == 0) return null;
            int i = (n == 1 || _lastClipIndex < 0) ? Random.Range(0, n) : (_lastClipIndex + Random.Range(1, n)) % n;
            _lastClipIndex = i;
            if (list[i] != null) return list[i];
            foreach (var c in list) if (c != null) return c;
            return null;
        }

        Transform FindSocket(HumanBodyBones bone, string socketName)
        {
            var deep = FindDeep(transform, socketName);
            if (deep != null) return deep;
            if (_animator != null && _animator.isHuman)
            {
                WarnOnce($"Socket '{socketName}' not found; using the humanoid hand bone instead (weapon may sit slightly off).");
                return _animator.GetBoneTransform(bone);
            }
            return null;
        }

        static Transform FindDeep(Transform root, string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (string.Equals(t.name, name, System.StringComparison.OrdinalIgnoreCase)) return t;
            return null;
        }

        void WarnOnce(string msg)
        {
            if (_warned) return;
            _warned = true;
            Debug.LogWarning($"[WeaponHolder] {name}: {msg}", this);
        }
    }
}
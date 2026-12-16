// File: Assets/Scripts/Combat/Projectile.cs
using System.Collections.Generic;
using Core;
using Fighters;
using UnityEngine;
using Weaponary;

namespace Combat
{
    /// <summary>
    /// One arrow, bullet or bolt of magic (Expansion Arena, and Magical bolts in the Standard Arena with StatTuning > Magic In Standard Arena; AttackDelivery.Projectile). Made by FighterBrain.LaunchProjectile.
    ///
    /// The damage is worked out at LAUNCH (weapon, Might, proficiency, skills, crit: everything that belongs to the shooter), so the shot
    /// still counts if the shooter falls while it flies, and is credited to the shooter. At IMPACT only the victim's side is applied:
    /// block / shield (IncomingDamageFactor), crit resistance, then Health.TakeDamage and the same reactions as a melee hit (skills,
    /// reflection, flinch, knockback, hurt voice).
    ///
    /// Rules: it never hurts the shooter's allies (it passes through them); the first hostile it touches takes the hit, intended target
    /// or not; if its target dies first it flies on to the last point it was aiming at and vanishes without hurting anyone; a target that
    /// is dodging (invulnerable) takes nothing and the shot flies on harmlessly; it disappears after maxLifetime.
    ///
    /// It lives in the ARENA'S OWN (local) space, as a child of the arena, so it follows the AR placement and scale. Every live
    /// projectile is in a registry: ClearAll destroys them (ExpansionDirector.Stop, leaving the Expansion Arena).
    /// </summary>
    public sealed class Projectile : MonoBehaviour
    {
        /// <summary>Everything the shooter decided at launch.</summary>
        public struct Shot
        {
            public FighterBrain owner;
            public MeleeAI target;
            public float damage;
            public bool crit;
            public DamageKind kind;
            public string style;                 // the proficiency it trains (ProgressionRules.Ranged / Magic)
            public float knockbackModelMeters;
            public float stagger;
            // Magic1: the shooter's armour / resistance penetration at launch (SkillRunner.BeforeAttack), applied at impact
            public bool hasPenetration;
            public SkillRunner.PenetrationSnapshot penetration;
            // Magic1, Combat Laboratory telemetry only (read when CombatTelemetry.Enabled): the parts of 'damage'
            public float rawWeapon, offence, skillOffence, profOffence, critFactor;
            public CombatTelemetry.Weapon weaponTelemetry;
        }

        static readonly List<Projectile> Live = new List<Projectile>();
        static readonly List<MeleeAI> Units = new List<MeleeAI>();
        static int _unitsFrame = -1;
        static Material _physicalMat, _magicalMat, _physicalTrail, _magicalTrail;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Live.Clear();
            Units.Clear();
            _unitsFrame = -1;
            _physicalMat = _magicalMat = _physicalTrail = _magicalTrail = null;
        }

        /// <summary>Projectiles in flight right now.</summary>
        public static int LiveCount { get { return Live.Count; } }

        /// <summary>Destroys every projectile in flight (the battle is over, or the arena is going).</summary>
        public static void ClearAll()
        {
            for (int i = Live.Count - 1; i >= 0; i--)
                if (Live[i] != null) Destroy(Live[i].gameObject);
            Live.Clear();
        }

        Shot _shot;
        MeleeAI _ownerAi;
        Team _ownerTeam;
        bool _ownerFfa;
        string _ownerName, _targetName;
        Transform _arena;           // null = world space (no arena above the shooter)
        float _unit = 1f;           // one arena-local unit in world metres
        float _speed, _life, _age;
        Vector3 _aim;               // local: where it is heading (the target's chest, or its last known point)
        Vector3 _dir = Vector3.forward;
        bool _harmless, _dodged;

        /// <summary>Fires one projectile from a world point. arena = the arena root (the shooter's parent), or null for world space.</summary>
        public static Projectile Launch(Shot shot, Vector3 fromWorld, Transform arena, RangedProfile profile)
        {
            if (shot.target == null || profile == null) return null;
            var go = new GameObject(shot.kind == DamageKind.Magical ? "Projectile (Magical)" : "Projectile (Physical)");
            if (arena != null) go.transform.SetParent(arena, false);
            var p = go.AddComponent<Projectile>();
            p.Init(shot, fromWorld, arena, profile);
            return p;
        }

        void Init(Shot shot, Vector3 fromWorld, Transform arena, RangedProfile profile)
        {
            _shot = shot;
            _arena = arena;
            _unit = arena != null ? Mathf.Max(1e-5f, arena.lossyScale.x) : 1f;
            _speed = Mathf.Max(0.1f, profile.projectileSpeed);
            _life = Mathf.Max(0.1f, profile.maxLifetime);
            _ownerAi = shot.owner != null ? shot.owner.AI : null;
            _ownerTeam = _ownerAi != null ? _ownerAi.team : Team.Main;
            _ownerFfa = _ownerAi != null && _ownerAi.freeForAll;
            _ownerName = NameOf(shot.owner != null ? shot.owner.gameObject : null);
            _targetName = NameOf(shot.target != null ? shot.target.gameObject : null);

            transform.localPosition = ToLocal(fromWorld);
            _aim = AimPoint(shot.target);
            Vector3 to = _aim - transform.localPosition;
            if (to.sqrMagnitude > 1e-10f) _dir = to.normalized;
            transform.localRotation = Quaternion.LookRotation(_dir, Vector3.up);
            BuildVisual(profile);
            Live.Add(this);
        }

        void OnDestroy() { Live.Remove(this); }

        void Update()
        {
            float dt = Time.deltaTime;
            _age += dt;
            if (_age >= _life) { Expire(); return; }

            // still after a living target: follow it; otherwise head for the last point (or straight on, after a dodge)
            if (!_harmless)
            {
                var t = _shot.target;
                if (t == null || !t.isActiveAndEnabled || t.IsDead) _harmless = true;
                else _aim = AimPoint(t);
            }

            Vector3 pos = transform.localPosition;
            Vector3 to = _aim - pos;
            float dist = to.magnitude;
            float step = _speed * dt;
            if (!_dodged && dist > 1e-6f) _dir = to / dist;
            bool arrives = !_dodged && step >= dist;
            Vector3 next = arrives ? _aim : pos + _dir * step;

            if (!_harmless)
            {
                var first = FirstHostileAlong(pos, next);
                if (first == null && arrives) first = _shot.target;   // it has reached its target's chest
                if (first != null && Resolve(first)) return;
            }
            else if (arrives) { Expire(); return; }   // the target fell before it arrived: it fades at the last known point

            transform.localPosition = next;
            if (_dir.sqrMagnitude > 1e-8f) transform.localRotation = Quaternion.LookRotation(_dir, Vector3.up);
        }

        // ------------------------------------------------------------------ hitting
        // Returns true when the projectile is used up.
        bool Resolve(MeleeAI victim)
        {
            var hp = victim != null ? victim.GetComponent<Health>() : null;
            if (hp == null || hp.IsDead) { Expire(); return true; }
            var vb = victim.GetComponent<FighterBrain>();
            var owner = _shot.owner;   // may have fallen (still credited) or be gone (Unity null)

            if (vb != null && vb.IsInvulnerable)
            {
                // a dodge: nothing lands, the shot flies on harmlessly
                _harmless = true;
                _dodged = true;
                if (owner != null) owner.RangedMissed();
                return false;
            }

            float incoming = vb != null ? IncomingWithLaunchPenetration(vb, owner) : 1f;   // armour or resistance by the shot's kind
            float dmg = _shot.damage * incoming;
            float critTaken = _shot.crit && vb != null ? vb.SkillCritTakenFactor : 1f;
            dmg *= critTaken;
            bool blocked = vb != null && vb.IsBlocking;
            float hpBefore = hp.CurrentHP;
            hp.TakeDamage(dmg);
            bool killed = hp.IsDead;
            if (CombatTelemetry.Enabled)   // Magic1: ranged and magical hits in the lab reports; changes nothing
            {
                var parts = vb != null ? vb.LastIncomingParts : Vector3.one;
                CombatTelemetry.LastWeapon = _shot.weaponTelemetry;   // the launch's weapon parts (a later swing may have replaced them)
                CombatTelemetry.Hits(new CombatTelemetry.Hit
                {
                    attacker = owner != null ? owner.gameObject : null, target = hp.gameObject, kind = _shot.kind, ranged = true,
                    weapon = _shot.rawWeapon, offence = _shot.offence, skillOffence = _shot.skillOffence, profOffence = _shot.profOffence,
                    shieldFactor = parts.x, defenceFactor = parts.y, skillTaken = parts.z, critFactor = _shot.critFactor, critTaken = critTaken,
                    crit = _shot.crit, blocked = blocked, final = dmg, hpBefore = hpBefore, hpAfter = hp.CurrentHP,
                });
            }
            BattleEvents.AnnounceDamage(victim, dmg, _shot.kind);
            if (owner != null) owner.RangedHitLanded(vb, dmg, killed, _shot.style, blocked);
            if (vb != null)
            {
                vb.SkillDamaged(owner, dmg, _shot.crit);
                if (!blocked) vb.PlayHurtVoice();
                Vector3 from = transform.position - WorldDir() * Mathf.Max(0.01f, vb.BodyHeight);
                if (blocked) vb.ReceiveBlockedHit(from, _shot.knockbackModelMeters);
                else vb.ReceiveHit(from, _shot.knockbackModelMeters, _shot.stagger);
            }
            if (ExpansionSettings.Current.logRangedHits)
            {
                string victimName = victim == _shot.target ? _targetName : NameOf(victim.gameObject);
                Debug.Log("[Ranged] " + _ownerName + " shot " + victimName + " for " + Mathf.RoundToInt(dmg) + " (" + _shot.kind + ")"
                          + (_shot.crit ? ", critical" : "") + (blocked ? ", blocked" : "") + (killed ? ", fatal" : "")
                          + (victim != _shot.target ? " (in the way of " + _targetName + ")" : ""));
            }
            Expire();
            return true;
        }

        // Magic1: the victim's incoming factor with the penetration the shot was fired with. The owner's pending penetration is swapped in
        // for this one call and put back straight after, so the owner's own next hit is untouched. A shooter that is gone (Unity null)
        // has no SkillRunner to read, as before: then no penetration and the victim's level for K.
        float IncomingWithLaunchPenetration(FighterBrain vb, FighterBrain owner)
        {
            var sr = owner != null && _shot.hasPenetration ? owner.GetComponent<SkillRunner>() : null;
            if (sr == null) return vb.IncomingDamageFactor(owner, _shot.kind);
            var before = sr.SwapPenetration(_shot.penetration);
            try { return vb.IncomingDamageFactor(owner, _shot.kind); }
            finally { sr.SwapPenetration(before); }
        }

        // The first hostile body the segment a -> b (local) passes through, nearest to a first. Allies, the fallen and fighters still
        // dropping out of their portal are ignored.
        MeleeAI FirstHostileAlong(Vector3 a, Vector3 b)
        {
            RefreshUnits();
            Vector2 a2 = new Vector2(a.x, a.z), b2 = new Vector2(b.x, b.z);
            Vector2 seg = b2 - a2;
            float segSq = seg.sqrMagnitude;
            MeleeAI best = null;
            float bestT = float.MaxValue;
            foreach (var u in Units)
            {
                if (u == null || !u.isActiveAndEnabled || u.IsDead || !Hostile(u)) continue;
                var ub = u.GetComponent<FighterBrain>();
                if (ub != null && ub.IsArriving) continue;
                float radius = ub != null ? ub.bodyRadiusFactor * ub.BodyHeight / _unit : 0.04f;
                Vector3 l = ToLocal(u.transform.position);
                Vector2 p = new Vector2(l.x, l.z);
                float t = segSq > 1e-12f ? Mathf.Clamp01(Vector2.Dot(p - a2, seg) / segSq) : 0f;
                if ((a2 + seg * t - p).sqrMagnitude > radius * radius) continue;
                if (t < bestT) { bestT = t; best = u; }
            }
            return best;
        }

        bool Hostile(MeleeAI u)
        {
            if (u == _ownerAi) return false;
            if (_ownerAi != null) return MeleeAI.IsHostile(_ownerAi, u);
            return _ownerFfa || u.freeForAll || u.team != _ownerTeam;   // the shooter is gone: its team still decides
        }

        static void RefreshUnits()
        {
            if (_unitsFrame == Time.frameCount) return;
            _unitsFrame = Time.frameCount;
            Units.Clear();
            Units.AddRange(FindObjectsByType<MeleeAI>(FindObjectsSortMode.None));
        }

        void Expire() { Destroy(gameObject); }

        // ------------------------------------------------------------------ space
        Vector3 ToLocal(Vector3 world) { return _arena != null ? _arena.InverseTransformPoint(world) : world; }
        Vector3 WorldDir() { return _arena != null ? _arena.TransformDirection(_dir).normalized : _dir; }

        // The target's chest, in local space.
        Vector3 AimPoint(MeleeAI t)
        {
            var b = t.GetComponent<FighterBrain>();
            float h = b != null ? b.BodyHeight : 0.09f;
            return ToLocal(t.transform.position + t.transform.up * (0.55f * h));
        }

        static string NameOf(GameObject go)
        {
            if (go == null) return "someone";
            var id = go.GetComponent<FighterIdentity>();
            return id != null && id.Data != null ? id.Data.displayName : go.name;
        }

        // ------------------------------------------------------------------ looks
        void BuildVisual(RangedProfile profile)
        {
            if (profile.projectilePrefab != null)
            {
                var v = Instantiate(profile.projectilePrefab, transform, false);
                foreach (var c in v.GetComponentsInChildren<Collider>()) Destroy(c);
                return;
            }

            bool magic = _shot.kind == DamageKind.Magical;
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name = "Ball";
            var col = ball.GetComponent<Collider>();
            if (col != null) Destroy(col);
            ball.transform.SetParent(transform, false);
            ball.transform.localScale = Vector3.one * profile.fallbackSize;
            var rend = ball.GetComponent<Renderer>();
            if (rend != null)
            {
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var mat = BallMaterial(magic);
                if (mat != null) rend.sharedMaterial = mat;
            }

            var trailMat = TrailMaterial(magic);
            if (trailMat == null) return;
            var trail = gameObject.AddComponent<TrailRenderer>();
            trail.time = 0.12f;
            trail.startWidth = profile.fallbackSize * _unit * 0.8f;
            trail.endWidth = 0f;
            trail.minVertexDistance = profile.fallbackSize * _unit * 0.25f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.sharedMaterial = trailMat;
        }

        static Color KindColour(bool magic) { return magic ? new Color(0.70f, 0.35f, 1f, 1f) : new Color(1f, 0.82f, 0.35f, 1f); }

        static Material BallMaterial(bool magic)
        {
            if (magic) { if (_magicalMat == null) _magicalMat = Game.StageMaterials.Make(KindColour(true)); return _magicalMat; }
            if (_physicalMat == null) _physicalMat = Game.StageMaterials.Make(KindColour(false));
            return _physicalMat;
        }

        static Material TrailMaterial(bool magic)
        {
            var have = magic ? _magicalTrail : _physicalTrail;
            if (have != null) return have;
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) return null;
            var m = new Material(shader);
            Color c = KindColour(magic);
            c.a = 0.7f;
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (magic) _magicalTrail = m; else _physicalTrail = m;
            return m;
        }
    }
}

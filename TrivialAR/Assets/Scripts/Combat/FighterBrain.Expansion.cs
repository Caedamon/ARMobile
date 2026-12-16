using Fighters;
using UnityEngine;
using Weaponary;

namespace Combat
{
    /// <summary>
    /// What the Phase 0 skill effects need from the fighter: the weapon category in hand, size, melee range, skill stagger and the
    /// damage of an ordinary swing (for area damage, zones and summons). Nothing here changes how a fighter without such skills fights.
    /// </summary>
    public sealed partial class FighterBrain
    {
        /// <summary>Category of the weapon in the main hand (None when unarmed or for weapons that have no category yet).</summary>
        public WeaponCategory WeaponCategoryNow { get { var w = HeldWeapon; return w != null ? w.category : WeaponCategory.None; } }
        public bool HoldsRangedWeapon { get { return WeaponCategoryNow == WeaponCategory.Ranged; } }
        public bool HoldsShield { get { return _holder != null && _holder.HasShield; } }
        /// <summary>A model from the Large folder (set on the WeaponSeeker by the ArenaFighterSpawner).</summary>
        public bool IsLargeModel { get { return _seeker != null && _seeker.isLarge; } }
        public bool IsDeadNow { get { return _state == State.Dead || (_hp != null && _hp.IsDead); } }

        /// <summary>'other' stands within this fighter's melee reach (body gap between the two plus weapon reach, a little slack).</summary>
        public bool MeleeRangeTo(FighterBrain other)
        {
            if (other == null) return false;
            float gap = bodyRadiusFactor * (_height + other.BodyHeight);
            return FlatDist(other.transform.position) <= gap + WeaponReach() + 0.1f * _height;
        }

        /// <summary>A skill staggers this fighter (Crushing Charge, Brutal Smash ...). Roaring bosses and unflinching fighters shrug it off.</summary>
        public void ApplySkillStagger(float seconds)
        {
            if (seconds <= 0f || IsDeadNow || _state == State.Roar || SkillUnflinching) return;
            _stunSeconds = Mathf.Min(seconds, SkillRules.MaxSkillStagger) * SkillStaggerMul;
            if (_fa != null) _fa.PrepareHit();
            _ma.PlayHit(null);
            EnterState(State.Hit);
            Log("staggered by a skill for " + _stunSeconds.ToString("0.00") + "s");
        }

        /// <summary>The damage of an ordinary swing at 'target' (weapon, Might, fighting style, boss phase, archetype; no move or skill bonus).</summary>
        public float NormalAttackDamage(FighterBrain target)
        {
            float fallback = _meleeCombat != null ? _meleeCombat.damage : 25f;
            return DamageCalculator.ComputeMelee(gameObject, target != null ? target.gameObject : null, fallback) * StyleNow().damageMul * TierDamageMul * ArchDamageMul;
        }

        /// <summary>Free to be moved by a skill right now (approaching, circling or looking for a weapon; not mid-swing, staggered, dodging or blocking).</summary>
        public bool CanSkillReposition
        {
            get { return !IsDeadNow && (_state == State.Engage || _state == State.Approach || _state == State.SeekWeapon); }
        }

        /// <summary>
        /// Jetpack Evasion: a quick move straight away from 'from', 'heights' body heights long, using the dodge movement (a tactical step:
        /// no invulnerability and the real dodge stays ready). The end point is kept inside the arena (see ClampInsideArena).
        /// Returns false when the fighter cannot move now or there is no room.
        /// </summary>
        public bool SkillReposition(FighterBrain from, float heights)
        {
            if (heights <= 0f || !CanSkillReposition) return false;
            Vector3 fromPos = from != null ? from.transform.position : transform.position + transform.forward;
            Vector3 away = transform.position - fromPos; away.y = 0f;
            if (away.sqrMagnitude < 1e-8f) { away = -transform.forward; away.y = 0f; }
            if (away.sqrMagnitude < 1e-8f) return false;
            away.Normalize();

            Vector3 dest = ClampInsideArena(transform.position, transform.position + away * heights * _height);
            Vector3 move = dest - transform.position; move.y = 0f;
            if (move.magnitude < 0.1f * _height) { Log("no room for a skill move"); return false; }

            StartDodge(fromPos, true);
            _dodgeDir = move.normalized;        // straight to the clamped point (StartDodge picks a random side step)
            _dodgeDistance = move.magnitude;
            Log("skill move " + (move.magnitude / Mathf.Max(1e-5f, _height)).ToString("0.0") + " body heights");
            return true;
        }

        /// <summary>
        /// Keeps a skill move inside the arena, in the arena's own (local) space so it follows the AR surface wherever it is placed:
        /// the end point is never farther from the arena's middle than the spawn ring (ArenaFighterSpawner: half the Fighter Separation,
        /// times SkillRules.RepositionRingScale) or than the fighter already stands. Without a spawner above the fighter the move is
        /// cut to an ordinary dodge length instead.
        /// </summary>
        Vector3 ClampInsideArena(Vector3 from, Vector3 to)
        {
            var arena = transform.parent;
            var spawner = arena != null ? arena.GetComponent<ArenaFighterSpawner>() : null;
            if (spawner == null) return from + Vector3.ClampMagnitude(to - from, dodgeModelMeters * Scale());
            Vector3 lf = arena.InverseTransformPoint(from), lt = arena.InverseTransformPoint(to);
            float ring = Mathf.Max(0.3f, spawner.fighterSeparation * 0.5f) * Mathf.Max(0.1f, SkillRules.RepositionRingScale);
            float limit = Mathf.Max(ring, new Vector2(lf.x, lf.z).magnitude);
            var flat = new Vector2(lt.x, lt.z);
            if (flat.magnitude > limit) { flat = flat.normalized * limit; lt.x = flat.x; lt.z = flat.y; }
            lt.y = lf.y;
            return arena.TransformPoint(lt);
        }

        // One-off skill triggers. The runner itself makes sure each goes off once per encounter.
        void SkillArenaEntry() { var s = Skills; if (s != null) s.ArenaEntry(); }
        void SkillFirstEngagement() { var s = Skills; if (s != null) s.FirstEngagement(_targetBrain); }
        void SkillFirstAttack() { var s = Skills; if (s != null) s.FirstAttack(_targetBrain); }
        void SkillBlocked() { var s = Skills; if (s != null) s.Blocked(_targetBrain); }
    }
}

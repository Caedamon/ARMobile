// File: Assets/Scripts/Combat/FighterBrain.Ranged.cs
using Fighters;
using UnityEngine;
using Weaponary;

namespace Combat
{
    /// <summary>
    /// Ranged1: how an attack is delivered, and ranged fighting in the Expansion Arena.
    ///
    /// The brain asks AttackDeliveryRules how the weapon in hand delivers its attacks (StartAttack keeps the answer for that attack) and
    /// Strike() sends the strike frame down that path: Melee = the old ResolveHit, unchanged; Projectile = LaunchProjectile. A new kind
    /// (Hitscan, Area, Beam, Summon) gets its own case in Strike() and is switched on in AttackDeliveryRules.Implemented.
    ///
    /// A fighter with a ranged weapon in the Expansion Arena engages from the weapon's effective range instead of melee reach. A leashed
    /// hero (ExpansionLeash) stays inside its deployment zone: it moves within the zone to get the target in range, side-steps when an
    /// ally stands in the line of fire or right beside it, and steps back inside the zone when an enemy comes within the minimum range
    /// (at the zone's back edge it stands and shoots). Enemies with ranged weapons simply walk until in range and shoot.
    /// In the Standard Arena none of this runs unless StatTuning > Magic In Standard Arena is on (Magic1): then wands and staves cast there
    /// too (no leash there, so casters walk until in range and cast); every other weapon stays melee.
    /// </summary>
    public sealed partial class FighterBrain
    {
        RangedProfile _rangedProfile;
        WeaponDefinition _rangedWeapon;
        ArenaMode _rangedArena;
        bool _rangedStandardMagic;   // Magic1: StatTuning.StandardArenaMagic when the profile was looked up
        bool _rangedChecked;
        AttackMove _rangedMove;
        RangedProfile _rangedMoveProfile;
        WeaponDefinition _rangedMoveWeapon;
        AttackDelivery _attackDelivery = AttackDelivery.Melee;   // how the attack in progress lands (set in StartAttack)
        Transform _rangedArenaRoot;
        bool _rangedArenaLooked;

        // leashed heroes: side-stepping for a clear line or out of a crowd
        Vector3 _rangedSpot;
        bool _rangedRepositioning;
        float _rangedRepositionUntil, _rangedNextLineCheck;

        /// <summary>The ranged profile of the weapon in hand in this arena, or null (melee).</summary>
        RangedProfile RangedProfileNow
        {
            get
            {
                var w = HeldWeapon;
                bool stdMagic = StatTuning.StandardArenaMagic;
                if (!_rangedChecked || w != _rangedWeapon || ArenaRules.Current != _rangedArena || stdMagic != _rangedStandardMagic)
                {
                    _rangedChecked = true;
                    _rangedWeapon = w;
                    _rangedArena = ArenaRules.Current;
                    _rangedStandardMagic = stdMagic;
                    _rangedProfile = AttackDeliveryRules.ProfileFor(w);
                }
                return _rangedProfile;
            }
        }

        /// <summary>How this fighter's attacks reach their target right now.</summary>
        public AttackDelivery AttackDeliveryNow { get { var p = RangedProfileNow; return p != null ? p.delivery : AttackDelivery.Melee; } }

        /// <summary>The weapon in hand shoots (Expansion Arena, a category with a ranged profile).</summary>
        public bool UsesRangedDelivery { get { return RangedProfileNow != null; } }

        /// <summary>What kind of damage this fighter's attacks do now: Physical, or Magical for wands and staves at range.</summary>
        public DamageKind DamageKindNow { get { var p = RangedProfileNow; return p != null ? p.damageKind : DamageKind.Physical; } }

        // The arena root (the fighter's parent with the ArenaFighterSpawner), or null.
        Transform RangedArenaRoot()
        {
            if (!_rangedArenaLooked || _rangedArenaRoot == null)
            {
                _rangedArenaLooked = true;
                var p = transform.parent;
                _rangedArenaRoot = p != null && p.GetComponent<ArenaFighterSpawner>() != null ? p : null;
            }
            return _rangedArenaRoot;
        }

        // One arena-local unit in world metres.
        float RangedUnit() { var a = RangedArenaRoot(); return a != null ? Mathf.Max(1e-5f, a.lossyScale.x) : 1f; }

        // Shooting distance (a little inside the effective range, so a step back by the target does not break the engagement).
        float RangedStopDist() { var p = RangedProfileNow; return p != null ? p.effectiveRange * RangedUnit() * 0.92f : BodyGap() + WeaponReach(); }

        float RangedMinDist() { var p = RangedProfileNow; return p != null ? p.minimumRange * RangedUnit() : 0f; }

        // Seconds a projectile needs to reach 'target' (0 for melee), so the defender's dodge or block is timed to the impact.
        float RangedFlightSeconds()
        {
            var p = RangedProfileNow;
            if (_attackDelivery != AttackDelivery.Projectile || p == null || _target == null) return 0f;
            return FlatDist(_target.transform.position) / Mathf.Max(0.01f, p.projectileSpeed * RangedUnit());
        }

        // ------------------------------------------------------------------ the strike frame
        /// <summary>The attack's strike frame: the hit lands the way the attack is delivered.</summary>
        void Strike()
        {
            switch (_attackDelivery)
            {
                case AttackDelivery.Projectile: LaunchProjectile(); break;
                default: ResolveHit(); break;   // Melee (and any kind not written yet)
            }
        }

        /// <summary>The shoot / cast move of the ranged profile (no lunge; light knockback).</summary>
        AttackMove RangedMove()
        {
            var p = RangedProfileNow;
            var w = HeldWeapon;
            if (p == null) return null;
            if (_rangedMove != null && _rangedMoveProfile == p && _rangedMoveWeapon == w) return _rangedMove;

            AnimationClip clip = p.shootClip;
            if (clip == null)
            {
                var set = CurrentMoveset();
                if (set != null && set.attacks != null)
                    foreach (var a in set.attacks) if (a != null && a.clip != null) { clip = a.clip; break; }
            }
            _rangedMove = new AttackMove
            {
                label = p.damageKind == DamageKind.Magical ? "Cast!" : "Shoot!",
                clip = clip,
                speed = 1f,
                hitAt = Mathf.Clamp(p.releaseAt, 0.05f, 0.95f),
                endAt = Mathf.Clamp(Mathf.Max(p.endAt, p.releaseAt + 0.05f), 0.3f, 1f),
                damageMul = p.damageMul,
                reachMul = 1f,
                lungeModelMeters = 0f,
                knockbackModelMeters = p.knockbackModelMeters,
                stagger = p.stagger,
                weight = 1f,
            };
            _rangedMoveProfile = p;
            _rangedMoveWeapon = w;
            return _rangedMove;
        }

        // The projectile leaves. Damage is worked out now, the same way as a melee hit (weapon, Might, fighting style, boss phase,
        // archetype, skills, Ranged / Magic proficiency, skill crits); the victim's block and resistances are applied at impact.
        void LaunchProjectile()
        {
            var p = RangedProfileNow;
            if (p == null || _target == null || _target.IsDead) { SkillMiss(); return; }

            var data = Data();
            string style = ProgressionRules.RangedStyleKey(p.damageKind);
            float profLevel = data != null ? ProgressionRules.ProfLevel(data, style) : 0f;
            float profBonus = T.profDamagePerLevel * profLevel * SkillProfMul;
            float fallback = _meleeCombat != null ? _meleeCombat.damage : 25f;
            float skillMul = SkillBeforeHit();
            var skillsNow = Skills;
            var launchPen = skillsNow != null ? skillsNow.CapturePenetration() : default(SkillRunner.PenetrationSnapshot);   // Magic1: kept on the shot until impact
            // split only so the Laboratory can read the parts (same calls, same order, same result as before)
            float rawWeapon = DamageCalculator.Compute(gameObject, _target.gameObject, fallback, p.damageKind, !StatTuning.On);
            var weaponTelemetry = CombatTelemetry.LastWeapon;
            float offence = _move.damageMul * StyleNow().damageMul * TierDamageMul * ArchDamageMul * skillMul * (1f + profBonus);
            float dmg = rawWeapon * offence;
            float preCrit = dmg;

            bool crit = false;
            if (StatTuning.On)
            {
                float critMul;   // new stats: one roll for every crit source
                if (RollCrit(0f, out critMul)) { dmg *= critMul; crit = true; }
            }
            else
            {
                float skillCritChance, skillCritAdd;
                SkillCrit(out skillCritChance, out skillCritAdd);
                if (skillCritChance > 0f && Random.value < skillCritChance)
                {
                    dmg *= (Stats != null ? Stats.GetCritMultiplier() : 1.5f) + skillCritAdd;
                    crit = true;
                }
            }

            var shot = new Projectile.Shot
            {
                owner = this,
                target = _target,
                damage = dmg,
                crit = crit,
                kind = p.damageKind,
                style = style,
                knockbackModelMeters = _move.knockbackModelMeters,
                stagger = _move.stagger,
                hasPenetration = skillsNow != null,
                penetration = launchPen,
                rawWeapon = rawWeapon, offence = offence, skillOffence = skillMul, profOffence = 1f + profBonus,
                critFactor = preCrit > 0f ? dmg / preCrit : 1f,
                weaponTelemetry = weaponTelemetry,
            };
            Vector3 from = transform.position + transform.up * (0.6f * _height) + transform.forward * (0.25f * _height);
            Projectile.Launch(shot, from, RangedArenaRoot(), p);
            Log("released a " + p.damageKind + " projectile (" + dmg.ToString("0.0") + " before the target's defences)");
        }

        /// <summary>Called by this fighter's projectile when it lands (also after this fighter has fallen: the hit is still theirs).</summary>
        public void RangedHitLanded(FighterBrain victim, float damage, bool killed, string style, bool blocked)
        {
            _lastHitLanded = true;
            if (!IsDeadNow) { var s = Skills; if (s != null) s.AfterHit(victim, killed, damage); }
            var data = Data();
            if (data != null && !string.IsNullOrEmpty(style))
            {
                float profMul = _duel ? T.duelProfXpMultiplier : 1f;
                ProgressionRules.AddProfXp(data, style, Mathf.Max(1, Mathf.RoundToInt(ProgressionRules.ProfGain(data, killed) * profMul)));
            }
            if (sounds != null) sounds.PlayImpact(ProgressionRules.StyleKey(HeldWeapon), blocked, blocked && victim != null ? victim.HeldWeapon : null);
            Log("projectile hit for " + damage.ToString("0.0"));
        }

        /// <summary>Called by this fighter's projectile when the target dodged it.</summary>
        public void RangedMissed()
        {
            SkillMiss();
            Log("projectile dodged");
        }

        // ------------------------------------------------------------------ positioning
        // Approach with a ranged weapon. Returns false when the ordinary approach should run (unleashed fighters: walk in until the target
        // is within shooting distance).
        bool TickRangedApproach(float dt)
        {
            if (_target == null || !UsesRangedDelivery) return false;
            if (FlatDist(_target.transform.position) <= StopDist() + 0.003f) { EnterState(State.Engage); return true; }
            if (!Leashed) return false;

            // a leashed hero goes to the point of its zone nearest the target and waits there for it to come into range
            var arena = _leash.Arena;
            Vector3 me = arena.InverseTransformPoint(transform.position);
            Vector3 t = arena.InverseTransformPoint(_target.transform.position);
            Vector3 spot = ClampToZone(new Vector3(t.x, me.y, Mathf.Lerp(me.z, t.z, 0.5f)));
            Vector3 spotWorld = arena.TransformPoint(spot);
            float tol = Mathf.Max(0.001f, _leash.Settings.homeTolerance * _leash.UnitToWorld);
            if (FlatDist(spotWorld) > tol) MoveToward(spotWorld, tol * 0.5f, walkModelMps, dt);
            else FaceDirection(_target.transform.position - transform.position, dt);
            return true;
        }

        // Engage with a ranged weapon. Returns false for melee (the ordinary Engage runs).
        bool TickRangedEngage(float dt, Vector3 to)
        {
            if (!UsesRangedDelivery) return false;
            float dist = to.magnitude;
            if (dist > StopDist() + 0.1f * _height) { _rangedRepositioning = false; EnterState(State.Approach); return true; }

            _cooldown -= dt;
            if (Leashed)
            {
                if (dist < RangedMinDist() && TryRangedStepBack(dt, to)) return true;
                if (TickRangedReposition(dt)) return true;
            }
            FaceDirection(to, dt);
            if (_cooldown <= 0f) StartAttack();
            return true;
        }

        // Too close: one step further from the enemy, kept inside the zone. False at the zone's edge (stand and fight).
        bool TryRangedStepBack(float dt, Vector3 to)
        {
            if (to.sqrMagnitude < 1e-10f) return false;
            var arena = _leash.Arena;
            Vector3 away = -to.normalized;
            Vector3 me = arena.InverseTransformPoint(transform.position);
            Vector3 want = ClampToZone(arena.InverseTransformPoint(transform.position + away * (0.5f * _height)));
            want.y = me.y;
            Vector3 wantWorld = arena.TransformPoint(want);
            if (FlatDist(wantWorld) < 0.05f * _height) return false;
            _rangedRepositioning = false;
            MoveToward(wantWorld, 0f, walkModelMps, dt);
            return true;
        }

        // A short side-step inside the zone when an ally blocks the line of fire or stands right beside this hero.
        bool TickRangedReposition(float dt)
        {
            if (_rangedRepositioning)
            {
                if (Time.time > _rangedRepositionUntil || FlatDist(_rangedSpot) <= 0.05f * _height) _rangedRepositioning = false;
                else { MoveToward(_rangedSpot, 0f, walkModelMps, dt); return true; }
            }
            if (Time.time < _rangedNextLineCheck || _target == null) return false;
            _rangedNextLineCheck = Time.time + 0.4f;

            float side;
            if (!NeedsSideStep(out side)) return false;
            var arena = _leash.Arena;
            Vector3 me = arena.InverseTransformPoint(transform.position);
            float stepZ = Mathf.Max(0.02f, _leash.Settings.laneSpacing * 0.6f);
            Vector3 want = ClampToZone(me + new Vector3(0f, 0f, side * stepZ));
            if (Mathf.Abs(want.z - me.z) < stepZ * 0.3f) want = ClampToZone(me + new Vector3(0f, 0f, -side * stepZ));   // a wall that way: the other way
            if (Mathf.Abs(want.z - me.z) < stepZ * 0.3f) return false;
            want.y = me.y;
            _rangedSpot = arena.TransformPoint(want);
            _rangedRepositioning = true;
            _rangedRepositionUntil = Time.time + 1.2f;
            MoveToward(_rangedSpot, 0f, walkModelMps, dt);
            Log("side-step for a clear shot");
            return true;
        }

        // An ally in the line of fire to the target, or standing too close: which way (arena-local z, +1 or -1) to step.
        bool NeedsSideStep(out float side)
        {
            side = 1f;
            var arena = _leash.Arena;
            Vector3 me = arena.InverseTransformPoint(transform.position);
            Vector3 t = arena.InverseTransformPoint(_target.transform.position);
            Vector2 a = new Vector2(me.x, me.z), seg = new Vector2(t.x - me.x, t.z - me.z);
            float segSq = seg.sqrMagnitude;
            float unit = _leash.UnitToWorld;
            float crowd = _leash.Settings.laneSpacing * 0.5f;

            foreach (var u in FindObjectsByType<MeleeAI>(FindObjectsSortMode.None))
            {
                if (u == null || u == _ai || !u.isActiveAndEnabled || u.IsDead || MeleeAI.IsHostile(_ai, u)) continue;
                Vector3 l = arena.InverseTransformPoint(u.transform.position);
                Vector2 p = new Vector2(l.x, l.z);
                float awaySide = me.z >= l.z ? 1f : -1f;
                if ((p - a).magnitude < crowd) { side = awaySide; return true; }   // stacked on an ally

                if (segSq < 1e-10f) continue;
                float k = Vector2.Dot(p - a, seg) / segSq;
                if (k <= 0.05f || k >= 0.95f) continue;
                var ub = u.GetComponent<FighterBrain>();
                float radius = (ub != null ? bodyRadiusFactor * ub.BodyHeight : bodyRadiusFactor * _height) * 1.3f / unit;
                if ((a + seg * k - p).magnitude < radius) { side = awaySide; return true; }   // in the line of fire
            }
            return false;
        }

        // Keeps an arena-local point inside this hero's zone band and the battle lane.
        Vector3 ClampToZone(Vector3 local)
        {
            var s = _leash.Settings;
            float zx = s.ZoneX(_leash.zone);
            local.x = Mathf.Clamp(local.x, zx - s.zoneHalfDepth, zx + s.zoneHalfDepth);
            local.z = Mathf.Clamp(local.z, -s.laneHalfWidth, s.laneHalfWidth);
            return local;
        }
    }
}

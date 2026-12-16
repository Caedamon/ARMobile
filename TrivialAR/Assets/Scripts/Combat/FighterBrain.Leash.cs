// File: Assets/Scripts/Combat/FighterBrain.Leash.cs
using Fighters;
using UnityEngine;

namespace Combat
{
    /// <summary>
    /// Expansion Arena only: target choice and idle movement for a hero with an ExpansionLeash. Class-blind on purpose: it works the same
    /// whether or not the team has a Tank or a Healer. Without a leash none of this runs (Standard Arena, enemies).
    /// </summary>
    public sealed partial class FighterBrain
    {
        ExpansionLeash _leash;
        bool _leashLooked;

        /// <summary>This fighter is a leashed Expansion hero.</summary>
        bool Leashed
        {
            get
            {
                if (!_leashLooked) { _leashLooked = true; _leash = GetComponent<ExpansionLeash>(); }
                return _leash != null && _leash.Ready;
            }
        }

        /// <summary>Still dropping in from its portal (the Spawn state): not fighting yet, but it already exists.</summary>
        public bool IsArriving { get { return _state == State.Spawn && !IsDeadNow; } }

        /// <summary>
        /// The leashed hero's choice. Allowed: enemies up to the front line (plus the chase slack), enemies attacking one of our side,
        /// enemies that broke through past the Close line, and anything close enough to be self-defence. Preferred, in that order:
        /// breakthroughs, threats to allies, the nearest. Enemies still falling from their portal are ignored.
        /// </summary>
        MeleeAI FindLeashedTarget()
        {
            var l = _leash;
            var s = l.Settings;
            float unit = l.UnitToWorld;
            float limit = s.frontLineX + s.chaseSlack;
            if (l.holdZone) limit = s.ZoneX(l.zone) + s.zoneHalfDepth;   // Ranged1: holds its own zone
            var ranged = RangedProfileNow;
            if (ranged != null) limit = s.ZoneX(l.zone) + s.zoneHalfDepth + ranged.effectiveRange;   // a shooter takes anything it can hit from its zone
            float closeLine = s.closeX - s.breakthroughMargin;
            float selfDefence = Mathf.Max(0f, s.selfDefenceBodies) * _height;

            MeleeAI best = null;
            float bestScore = float.MaxValue;
            foreach (var u in FindObjectsByType<MeleeAI>(FindObjectsSortMode.None))
            {
                if (u == null || u == _ai || !u.isActiveAndEnabled || u.IsDead || !MeleeAI.IsHostile(_ai, u)) continue;
                var ub = u.GetComponent<FighterBrain>();
                if (ub != null && ub.IsArriving) continue;

                float d = FlatDist(u.transform.position);
                float x = l.LaneX(u.transform.position);
                bool through = x < closeLine;
                bool threat = ThreatensOurSide(ub, s.threatRadius * unit);
                bool near = d <= selfDefence;
                if (!through && !threat && !near && x > limit) continue;

                float score = d * SkillTargetScale(u);
                if (through) score *= 0.4f;
                else if (threat) score *= 0.6f;
                if (u == _target) score *= 0.85f;   // a little loyalty, so heroes do not flicker between two targets
                if (score < bestScore) { bestScore = score; best = u; }
            }
            return best;
        }

        // 'enemy' is attacking someone on our side (not us) and is right next to them.
        bool ThreatensOurSide(FighterBrain enemy, float radius)
        {
            if (enemy == null) return false;
            var victim = enemy.TargetBrain;
            if (victim == null || victim == this || victim.IsDeadNow) return false;
            var victimAi = victim.GetComponent<MeleeAI>();
            if (victimAi == null || MeleeAI.IsHostile(_ai, victimAi)) return false;
            return enemy.FlatDist(victim.transform.position) <= radius;
        }

        /// <summary>Nothing to fight: walk back to the zone anchor (gradually), then face the enemy side.</summary>
        void TickLeashIdle(float dt)
        {
            if (!Leashed) return;
            var l = _leash;
            Vector3 home = l.AnchorWorld;
            float tol = Mathf.Max(0.001f, l.Settings.homeTolerance * l.UnitToWorld);
            if (FlatDist(home) <= tol)
            {
                FaceDirection(l.Forward, dt);
                return;
            }
            MoveToward(home, tol * 0.5f, walkModelMps * l.Settings.returnSpeed, dt);
        }
    }
}

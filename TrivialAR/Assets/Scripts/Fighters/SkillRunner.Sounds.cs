// File: Assets/Scripts/Fighters/SkillRunner.Sounds.cs
using System.Collections.Generic;
using Combat;
using UnityEngine;

namespace Fighters
{
    /// <summary>
    /// The optional sounds of skills (SkillDefinition: Activation, Impact, Loop). Only skills that GO OFF make a sound: a Passive bonus being
    /// counted never does. Missing clips are simply silent. Everything stops when the fighter dies, the fight ends or the fighter is removed.
    /// </summary>
    public sealed partial class SkillRunner
    {
        sealed class SoundState
        {
            public float activeUntil;          // the effect counts as running (for 'When Newly Active') until this time
            public bool playedOnce;            // for 'First Activation Only'
            public float lastActivation = -999f, lastImpact = -999f;
        }

        readonly Dictionary<SkillDefinition, SoundState> _soundStates = new Dictionary<SkillDefinition, SoundState>();
        readonly Dictionary<SkillDefinition, AudioSource> _loops = new Dictionary<SkillDefinition, AudioSource>();
        readonly HashSet<SkillDefinition> _wantLoops = new HashSet<SkillDefinition>();
        readonly List<SkillDefinition> _loopScratch = new List<SkillDefinition>();
        SkillRunner _soundImpact;   // the first fighter hit by the area damage of the skill going off right now

        SoundState SoundOf(SkillDefinition d)
        {
            SoundState st;
            if (!_soundStates.TryGetValue(d, out st)) { st = new SoundState(); _soundStates[d] = st; }
            return st;
        }

        /// <summary>A skill went off (Activate, or an OnAttack bonus): its activation and impact sounds, by its repeat rule.</summary>
        void PlaySkillSounds(Slot s, FighterBrain target)
        {
            var d = s.def;
            var impactAt = _soundImpact;
            _soundImpact = null;
            if (_silent || d == null || !d.HasAnySound) return;

            float now = Time.time;
            var st = SoundOf(d);
            bool wasActive = st.activeUntil > now;
            // How long this activation keeps the effect 'running': its duration, or (Periodic) until shortly after the next go.
            float hold = d.duration;
            if (d.trigger == SkillTrigger.Periodic) hold = Mathf.Max(hold, Mathf.Max(0.5f, d.triggerValue) + 0.25f);
            st.activeUntil = Mathf.Max(st.activeUntil, now + Mathf.Max(0f, hold));

            var rule = d.soundRepeat;
            if (rule == SkillSoundRepeat.Automatic) rule = d.trigger == SkillTrigger.Periodic ? SkillSoundRepeat.WhenNewlyActive : SkillSoundRepeat.EveryActivation;
            bool play = rule == SkillSoundRepeat.EveryActivation
                        || (rule == SkillSoundRepeat.FirstActivationOnly && !st.playedOnce)
                        || (rule == SkillSoundRepeat.WhenNewlyActive && !wasActive);
            st.playedOnce = true;
            if (!play) return;

            var a = d.activationSound;
            if (a != null && a.HasClips && now - st.lastActivation >= a.minInterval && SkillAudio.Play(a, transform.position)) st.lastActivation = now;

            var i = d.impactSound;
            if (i == null || !i.HasClips || now - st.lastImpact < i.minInterval) return;
            Transform where = null;
            if (target != null && target.transform != transform)
            {
                var tr = target.GetComponent<SkillRunner>();
                if (tr != null && IsHostileTo(tr)) where = target.transform;
            }
            if (where == null && impactAt != null) where = impactAt.transform;
            if (where != null && SkillAudio.Play(i, where.position)) st.lastImpact = now;
        }

        /// <summary>Area damage of the skill going off reached this fighter (only the first one is remembered, for the impact sound).</summary>
        void NoteSoundImpact(SkillRunner hit)
        {
            if (_soundImpact == null) _soundImpact = hit;
        }

        /// <summary>Every frame while the fight runs: loops play while their effect lasts on this fighter.</summary>
        void TickSkillAudio()
        {
            _wantLoops.Clear();
            if (!_silent && _started && _hp != null && !_hp.IsDead)
            {
                float now = Time.time;
                foreach (var s in _slots)
                {
                    var d = s.def;
                    if (d == null || d.loopSound == null || !d.loopSound.HasClips) continue;
                    if (d.areaDamagePerSecond > 0f) continue;   // a zone skill: the zone plays its own loop where it is
                    if (d.appliesTo == SkillTarget.Self && s.activeUntil > now) _wantLoops.Add(d);
                }
                foreach (var e in _externals)
                    if (e.until > now && e.def != null && e.def.loopSound != null && e.def.loopSound.HasClips) _wantLoops.Add(e.def);
            }

            if (_loops.Count > 0)
            {
                _loopScratch.Clear();
                foreach (var kv in _loops) if (!_wantLoops.Contains(kv.Key) || kv.Value == null) _loopScratch.Add(kv.Key);
                foreach (var d in _loopScratch) { SkillAudio.StopLoop(_loops[d]); _loops.Remove(d); }
            }
            foreach (var d in _wantLoops)
            {
                if (_loops.ContainsKey(d)) continue;
                var src = SkillAudio.StartLoop(d.loopSound, transform);
                if (src != null) _loops[d] = src;
            }
        }

        /// <summary>Stops this fighter's looping skill sounds (death, end of the fight, removal).</summary>
        void StopSkillLoops()
        {
            foreach (var kv in _loops) SkillAudio.StopLoop(kv.Value);
            _loops.Clear();
        }

        void ResetSkillSounds()
        {
            StopSkillLoops();
            _soundStates.Clear();
            _soundImpact = null;
        }
    }
}

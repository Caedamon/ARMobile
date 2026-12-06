using UnityEngine;

namespace Game
{
    /// <summary>
    /// Keeps a table puppet moving: repeats the clip of its first state (with a short rest between repeats if asked), or plays it once and
    /// holds the last pose. Starts at a random point so two puppets never move in step. Added by RosterStage; it plays no sounds.
    /// The KayKit clips are imported with Loop Time off, so a state left to itself plays once and then freezes on its last frame.
    /// This drives the state's time itself (Animator speed 0, the time set every frame), so it repeats whatever the import settings say.
    /// </summary>
    public sealed class RosterCampLoop : MonoBehaviour
    {
        Animator _anim;
        bool _hold;
        Vector2 _rest;
        bool _started;
        int _state;          // the state it keeps playing (the idle state, with the activity clip in it)
        float _len = -1f;    // that clip's length in seconds, read while the Animator still ran at speed 1
        float _t;            // seconds into the clip
        float _restLeft;     // seconds of rest left before the next repeat
        AnimatorOverrideController _aoc;                        // set by CycleClips: a different clip on every repeat
        AnimationClip _slot;                                    // the controller's own clip that the activity clip stands in for
        System.Collections.Generic.List<AnimationClip> _cycle;
        int _cycleAt = -1;

        public void Init(bool holdLastFrame, Vector2 restSeconds)
        {
            _anim = GetComponent<Animator>();
            _hold = holdLastFrame;
            _rest = restSeconds;
        }

        /// <summary>Every repeat plays one of these clips (picked at random, never the same twice in a row) in place of `slot`. The training dummy: the attacks of the weapon in hand.</summary>
        public void CycleClips(AnimatorOverrideController aoc, AnimationClip slot, System.Collections.Generic.List<AnimationClip> clips)
        {
            if (aoc == null || slot == null || clips == null || clips.Count < 2) return;
            _aoc = aoc;
            _slot = slot;
            _cycle = clips;
            _cycleAt = clips.IndexOf(aoc[slot]);
        }

        void NextClip()
        {
            if (_cycle == null) return;
            int next;
            if (_cycleAt < 0) next = Random.Range(0, _cycle.Count);
            else
            {
                next = Random.Range(0, _cycle.Count - 1);
                if (next >= _cycleAt) next++;   // skips the one just played
            }
            _cycleAt = next;
            var clip = _cycle[next];
            if (clip == null) return;
            _aoc[_slot] = clip;
            _len = Mathf.Max(0.05f, clip.length);
        }

        // the Animator starts over from its first state when the puppet is shown again (after the Roster button)
        void OnEnable()
        {
            _started = false;
            _restLeft = 0f;
        }

        void Update()
        {
            if (_anim == null || !_anim.isActiveAndEnabled || !_anim.isInitialized) return;

            if (!_started)
            {
                var st = _anim.GetCurrentAnimatorStateInfo(0);
                if (st.fullPathHash == 0) return;   // the Animator has not entered its first state yet
                if (_len <= 0f)
                {
                    if (_anim.speed <= 0f || st.length <= 0f || float.IsInfinity(st.length)) return;
                    _len = st.length * _anim.speed;
                }
                _started = true;
                _state = st.fullPathHash;
                _t = _hold ? _len : Random.value * _len;   // already lying down / somewhere in the middle of the work
                _anim.speed = 0f;
                Show();
                return;
            }

            if (_anim.GetCurrentAnimatorStateInfo(0).fullPathHash != _state) return;   // something else has taken over: leave it alone

            if (_restLeft > 0f)
            {
                _restLeft -= Time.deltaTime;
                if (_restLeft <= 0f) { _t = 0f; NextClip(); }
            }
            else if (!_hold)
            {
                _t += Time.deltaTime;
                if (_t >= _len)
                {
                    float rest = Random.Range(_rest.x, Mathf.Max(_rest.x, _rest.y));
                    if (rest > 0f) { _t = _len; _restLeft = rest; }   // a breather on the last frame
                    else if (_cycle != null) { _t = 0f; NextClip(); }
                    else _t = Mathf.Repeat(_t, _len);
                }
            }
            Show();
        }

        void Show()
        {
            _anim.Play(_state, 0, Mathf.Clamp(_t / _len, 0f, 0.999f));
        }

        void OnDestroy()
        {
            if (_anim != null) _anim.speed = 1f;
        }
    }
}

using UnityEngine;

namespace Game
{
    /// <summary>
    /// Keeps a roster hero at the camp busy: repeats their activity clip (with a short rest between repeats if the clip does not loop
    /// by itself), or plays it once and holds the last pose (lying down). Starts at a random point so two heroes never move in step.
    /// Added by RosterStage; it plays no sounds.
    /// </summary>
    public sealed class RosterCampLoop : MonoBehaviour
    {
        Animator _anim;
        bool _hold;
        Vector2 _rest;
        bool _started;
        float _restUntil = -1f;

        public void Init(bool holdLastFrame, Vector2 restSeconds)
        {
            _anim = GetComponent<Animator>();
            _hold = holdLastFrame;
            _rest = restSeconds;
        }

        // the Animator starts over from its first state when the hero is shown again (after the Roster button)
        void OnEnable()
        {
            _started = false;
            _restUntil = -1f;
        }

        void Update()
        {
            if (_anim == null || !_anim.isActiveAndEnabled) return;
            var st = _anim.GetCurrentAnimatorStateInfo(0);

            if (!_started)
            {
                _started = true;
                _anim.Play(st.fullPathHash, 0, _hold ? 0.999f : Random.value);   // already lying down / somewhere in the middle of the work
                return;
            }
            if (_hold || st.loop || st.normalizedTime < 1f) return;

            if (_restUntil < 0f)
            {
                _restUntil = Time.time + Random.Range(_rest.x, Mathf.Max(_rest.x, _rest.y));
                return;
            }
            if (Time.time < _restUntil) return;
            _restUntil = -1f;
            _anim.Play(st.fullPathHash, 0, 0f);
        }
    }
}

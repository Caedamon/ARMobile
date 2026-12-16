// File: Assets/Scripts/Fighters/EffectPropMotion.cs
using UnityEngine;

namespace Fighters
{
    /// <summary>
    /// Makes a skill's effect prop (the Farmer's carrot, a banner ...) noticeable: it pops in, turns slowly and bobs.
    /// Purely visual; the SkillRunner removes the prop when the skill ends or the encounter is over.
    /// </summary>
    public class EffectPropMotion : MonoBehaviour
    {
        [Tooltip("Degrees per second around the vertical axis (0 = no turning).")]
        public float spinDegrees = 120f;
        [Tooltip("How far it bobs up and down, in the prop's local units.")]
        public float bobHeight = 0.06f;
        [Tooltip("Bobs per second.")]
        public float bobSpeed = 2f;
        [Tooltip("Seconds to grow from nothing to full size.")]
        public float popInSeconds = 0.15f;

        Vector3 _basePos, _baseScale;
        float _t;

        void OnEnable()
        {
            _basePos = transform.localPosition;
            _baseScale = transform.localScale;
            _t = 0f;
            if (popInSeconds > 0f) transform.localScale = Vector3.zero;
        }

        void Update()
        {
            _t += Time.deltaTime;
            if (spinDegrees != 0f) transform.Rotate(0f, spinDegrees * Time.deltaTime, 0f, Space.Self);
            transform.localPosition = _basePos + Vector3.up * (Mathf.Sin(_t * bobSpeed * Mathf.PI * 2f) * bobHeight);
            float k = popInSeconds > 0f ? Mathf.Clamp01(_t / popInSeconds) : 1f;
            transform.localScale = _baseScale * k;
        }
    }
}

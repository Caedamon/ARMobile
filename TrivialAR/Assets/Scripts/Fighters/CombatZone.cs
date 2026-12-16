using System.Collections.Generic;
using UnityEngine;

namespace Fighters
{
    /// <summary>
    /// A damaging area made by a skill (Consecration): follows its owner, hurts hostile fighters only (the mode's hostility rules),
    /// and is removed when it runs out, when the owner dies and when the encounter ends. It is not a fighter and cannot be hit.
    /// Made at runtime by SkillRunner; it sits under the arena next to the fighters, so it also goes when the arena is removed.
    /// </summary>
    public sealed class CombatZone : MonoBehaviour
    {
        const float TickSeconds = 0.25f;
        static readonly List<CombatZone> Live = new List<CombatZone>();

        SkillRunner _owner;
        SkillDefinition _def;
        float _radius, _perSecond, _until, _nextTick;

        internal static CombatZone Create(SkillRunner owner, SkillDefinition def, float radius, float perSecond, float seconds)
        {
            if (owner == null) return null;
            // The same skill renews its zone instead of stacking a second one.
            foreach (var z in Live)
                if (z != null && z._owner == owner && z._def == def) { z._until = Time.time + seconds; return z; }

            var go = new GameObject("Zone_" + def.displayName);
            go.transform.SetParent(owner.transform.parent, false);
            go.transform.position = owner.transform.position;
            var zone = go.AddComponent<CombatZone>();
            zone._owner = owner; zone._def = def;
            zone._radius = radius; zone._perSecond = perSecond;
            zone._until = Time.time + seconds;
            zone._nextTick = Time.time + TickSeconds;
            if (def.effectProp != null)
            {
                var prop = Instantiate(def.effectProp, go.transform);
                prop.transform.localPosition = Vector3.zero;
                prop.transform.localScale = def.effectProp.transform.localScale * owner.transform.localScale.x;
                foreach (var c in prop.GetComponentsInChildren<Collider>()) c.enabled = false;
            }
            if (def.loopSound != null && def.loopSound.HasClips) SkillAudio.StartLoop(def.loopSound, go.transform);   // goes with the zone
            Live.Add(zone);
            return zone;
        }

        void OnDestroy() { Live.Remove(this); }

        void Update()
        {
            float now = Time.time;
            if (_owner == null || _owner.IsDeadNow || now >= _until) { Destroy(gameObject); return; }
            transform.position = _owner.transform.position;   // follows the owner
            if (now < _nextTick) return;
            _nextTick = now + TickSeconds;
            foreach (var r in new List<SkillRunner>(SkillRunner.All))
            {
                if (!_owner.AliveRunner(r) || !_owner.HostileTo(r)) continue;
                Vector3 v = r.transform.position - transform.position; v.y = 0f;
                if (v.magnitude > _radius) continue;
                _owner.DealSkillDamage(r, _owner.NormalAttackDamage(r.Brain) * _perSecond * TickSeconds);
            }
        }

        internal static void ClearAll()
        {
            foreach (var z in new List<CombatZone>(Live)) if (z != null) Destroy(z.gameObject);
            Live.Clear();
        }

        internal static void ClearOwnedBy(SkillRunner owner)
        {
            foreach (var z in new List<CombatZone>(Live)) if (z != null && z._owner == owner) Destroy(z.gameObject);
        }
    }
}

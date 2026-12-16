using System.Collections.Generic;
using UnityEngine;

namespace Fighters
{
    /// <summary>
    /// A temporary summon made by a skill (the Engineer's turret now, undead minions later). It is NOT a fighter: no MeleeAI, so it
    /// takes no roster slot, earns no XP or rewards, leaves no grave and never keeps a fight going. It attacks the nearest fighter its
    /// owner is hostile to (the mode's rules), stays where it was put (next to the owner, so inside the arena), and goes when it runs
    /// out, when the owner dies (unless the skill says otherwise) and when the encounter ends. It cannot be targeted yet; to allow
    /// that later, give it a Health and make target selection look at CombatSummon.Live as well.
    /// </summary>
    public sealed class CombatSummon : MonoBehaviour
    {
        public static readonly List<CombatSummon> Live = new List<CombatSummon>();

        public SkillRunner Owner { get; private set; }
        SkillDefinition _def;
        float _until, _nextAttack;

        internal static CombatSummon Create(SkillRunner owner, SkillDefinition def)
        {
            if (owner == null || def.summonPrefab == null) return null;
            var ot = owner.transform;
            Vector3 side = ot.right; side.y = 0f;
            Vector3 pos = ot.position + side.normalized * owner.BodyHeightNow * 0.6f;
            var go = Instantiate(def.summonPrefab, pos, ot.rotation, ot.parent);
            go.transform.localScale = Vector3.Scale(def.summonPrefab.transform.localScale, ot.localScale);   // same size as the fighters in the arena
            foreach (var c in go.GetComponentsInChildren<Collider>()) c.enabled = false;   // not targetable and never in the way (for now)
            var s = go.AddComponent<CombatSummon>();
            s.Owner = owner; s._def = def;
            s._until = def.summonDuration > 0f ? Time.time + def.summonDuration : float.MaxValue;
            s._nextAttack = Time.time + Mathf.Max(0.1f, def.summonInterval);
            Live.Add(s);
            return s;
        }

        void OnDestroy() { Live.Remove(this); }

        void Update()
        {
            float now = Time.time;
            if (Owner == null || now >= _until || (Owner.IsDeadNow && !_def.summonOutlivesOwner)) { Destroy(gameObject); return; }
            if (now < _nextAttack) return;

            float range = Mathf.Max(0.1f, _def.summonRangeHeights) * Owner.BodyHeightNow;
            SkillRunner best = null; float bestSq = range * range;
            foreach (var r in SkillRunner.All)
            {
                if (!Owner.AliveRunner(r) || !Owner.HostileTo(r)) continue;
                float sq = (r.transform.position - transform.position).sqrMagnitude;
                if (sq <= bestSq) { bestSq = sq; best = r; }
            }
            if (best == null) { _nextAttack = now + 0.2f; return; }

            Vector3 to = best.transform.position - transform.position; to.y = 0f;
            if (to.sqrMagnitude > 1e-8f) transform.rotation = Quaternion.LookRotation(to.normalized, Vector3.up);
            Owner.DealSkillDamage(best, Owner.NormalAttackDamage(best.Brain) * _def.summonDamageShare * Owner.SummonDamageFactor());
            _nextAttack = now + Mathf.Max(0.1f, _def.summonInterval) / Owner.SummonAttackSpeedFactor();
        }

        internal static void ClearAll()
        {
            foreach (var s in new List<CombatSummon>(Live)) if (s != null) Destroy(s.gameObject);
            Live.Clear();
        }

        internal static void ClearOwnedBy(SkillRunner owner)
        {
            foreach (var s in new List<CombatSummon>(Live)) if (s != null && s.Owner == owner && !s._def.summonOutlivesOwner) Destroy(s.gameObject);
        }
    }
}

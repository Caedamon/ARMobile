using System.Collections.Generic;
using UnityEngine;

namespace Fighters
{
    /// <summary>
    /// Put on a fighter by FighterIdentity when its archetype has modifiers. The combat code reads these numbers
    /// (FighterBrain.Archetype.cs). A fighter without this component fights exactly as it always did.
    /// The same code path runs for the hero, allies and generated opponents, because they all come through FighterIdentity.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ArchetypeEffects : MonoBehaviour
    {
        public ArchetypeDefinition Archetype { get; private set; }

        public float HealthMul = 1f;
        public float DamageMul = 1f;
        public float DodgeAdd = 0f;
        public float MoveMul = 1f;
        public float AttackSpeedMul = 1f;
        public float PoiseAdd = 0f;

        /// <summary>Unique abilities, for later. Nothing reads these yet.</summary>
        public readonly List<ArchetypeAbility> Abilities = new List<ArchetypeAbility>();

        /// <summary>The numbers an archetype gives a fighter of a level (all 1 / 0 for no archetype). The Hero pages of the Book use this too, so the preview matches the fight.</summary>
        public struct Numbers
        {
            public float HealthMul, DamageMul, DodgeAdd, MoveMul, AttackSpeedMul, PoiseAdd;
        }

        public static Numbers Compute(ArchetypeDefinition archetype, int level)
        {
            var n = new Numbers { HealthMul = 1f, DamageMul = 1f, DodgeAdd = 0f, MoveMul = 1f, AttackSpeedMul = 1f, PoiseAdd = 0f };
            if (archetype == null || archetype.modifiers == null) return n;
            // Stats overhaul (archetypes with base stats, new stats on): base HP and power replace the Health and Damage modifiers, and the
            // rest (dodge, movement, attack speed, poise) stay at their level 1 value instead of growing 10% per level.
            bool overhaul = archetype.HasBaseStats && StatTuning.On;
            float grow = overhaul ? 1f : ArchetypeRules.LevelFactor(level);
            foreach (var m in archetype.modifiers)
            {
                if (overhaul && (m.kind == ArchetypeModifierKind.Health || m.kind == ArchetypeModifierKind.Damage)) continue;
                float p = m.points * grow;
                switch (m.kind)
                {
                    case ArchetypeModifierKind.Health: n.HealthMul += p * ArchetypeRules.HealthPerPoint; break;
                    case ArchetypeModifierKind.Damage: n.DamageMul += p * ArchetypeRules.DamagePerPoint; break;
                    case ArchetypeModifierKind.Dodge: n.DodgeAdd += p * ArchetypeRules.DodgePerPoint; break;
                    case ArchetypeModifierKind.Movement: n.MoveMul += p * ArchetypeRules.MovementPerPoint; break;
                    case ArchetypeModifierKind.AttackSpeed: n.AttackSpeedMul += p * ArchetypeRules.AttackSpeedPerPoint; break;
                    case ArchetypeModifierKind.Poise: n.PoiseAdd += p * ArchetypeRules.PoisePerPoint; break;
                }
            }
            // never below a sensible floor, so a stack of penalties cannot freeze or one-shot a fighter
            n.HealthMul = Mathf.Max(0.3f, n.HealthMul);
            n.DamageMul = Mathf.Max(0.3f, n.DamageMul);
            n.MoveMul = Mathf.Max(0.4f, n.MoveMul);
            n.AttackSpeedMul = Mathf.Max(0.4f, n.AttackSpeedMul);
            return n;
        }

        /// <summary>Returns the component, or null (and removes any old one) when the archetype changes nothing.</summary>
        public static ArchetypeEffects Attach(GameObject fighter, ArchetypeDefinition archetype, int level = 1)
        {
            var fx = fighter.GetComponent<ArchetypeEffects>();
            bool hasAbilities = archetype != null && archetype.abilities != null && archetype.abilities.Count > 0;
            if (archetype == null || (!archetype.HasModifiers && !hasAbilities))
            {
                if (fx != null) Destroy(fx);
                return null;
            }

            if (fx == null) fx = fighter.AddComponent<ArchetypeEffects>();
            fx.Archetype = archetype;
            var n = Compute(archetype, level);
            fx.HealthMul = n.HealthMul;
            fx.DamageMul = n.DamageMul;
            fx.DodgeAdd = n.DodgeAdd;
            fx.MoveMul = n.MoveMul;
            fx.AttackSpeedMul = n.AttackSpeedMul;
            fx.PoiseAdd = n.PoiseAdd;
            fx.Abilities.Clear();
            if (hasAbilities) fx.Abilities.AddRange(archetype.abilities);
            return fx;
        }
    }
}

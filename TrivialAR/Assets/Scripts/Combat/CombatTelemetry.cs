using System;
using UnityEngine;
using Weaponary;

namespace Combat
{
    /// <summary>
    /// Read-only combat telemetry for the Combat Laboratory (Mode B). The combat code reports what it already did; nothing here changes a
    /// number, a roll or a decision. Everything is skipped unless Enabled is true, and only CombatLabRuntime switches it on (for one run, never
    /// saved). In the game it stays off, so the hooks cost one bool check.
    /// </summary>
    public static class CombatTelemetry
    {
        public static bool Enabled;

        /// <summary>One hit (melee, or since Magic1 a projectile: ranged = true) as FighterBrain.ResolveHit / Projectile.Resolve applied it, in the code's order: weapon (DamageCalculator) x attacker modifiers x
        /// the target's incoming factor (shield or block, then armour or resistance, then skills) x crit x crit taken. Then Health.TakeDamage
        /// (skill shield soak, survival skills) removes hpRemoved.</summary>
        public struct Hit
        {
            public GameObject attacker, target;
            public DamageKind kind;
            public float weapon;          // DamageCalculator's result for this hit (variance and owner-weapon bonus included)
            public float offence;         // move x style x tier x archetype x skills x proficiency multipliers, together
            public float skillOffence;    // the skills' part of offence
            public float profOffence;     // the proficiency part of offence (1 + bonus)
            public float shieldFactor;    // carrying or raising a shield (1 = no change)
            public float defenceFactor;   // armour or magical resistance (new stats; 1 when off)
            public float skillTaken;      // the target's damage-taken skills
            public float critFactor;      // 1 when no crit
            public float critTaken;       // the target's crit-taken skills (1 when no crit)
            public bool crit, blocked;
            public bool ranged;           // Magic1: a projectile (Projectile.Resolve); false = a melee swing (FighterBrain.ResolveHit)
            public float final;           // the damage passed to Health.TakeDamage
            public float hpBefore, hpAfter;
        }

        /// <summary>DamageCalculator's inputs for the last hit it computed (the weapon part of Hit.weapon).</summary>
        public struct Weapon
        {
            public GameObject attacker;
            public bool newStats;
            public float baseDamage;      // the weapon's base damage, quality included as the weapon reports it
            public float weaponPart;      // new stats: base x HitMath.WeaponScale; old rules: base x MIGHT scale
            public float quality;         // new stats: the quality multiplier on its own
            public float power;           // new stats: Physical or Magical power
            public float coefficient;     // new stats: the power coefficient
            public float proficiency;     // proficiency level with this weapon style
            public float attackBase;      // new stats: HitMath.AttackBase (old rules: weaponPart)
            public float ownerMul;        // owner-weapon bonus (Expansion Arena)
            public float variance;        // the +-10% roll
            public float oldRulesCrit;    // old rules only: the crit DamageCalculator rolled (1 = none). New stats roll their crit in FighterBrain.
        }

        public static event Action<GameObject, string> OnState;          // a fighter entered a FighterBrain state (Spawn, Approach, Engage, Attack, Hit, Dodge, Block, Dead ...)
        public static event Action<GameObject, string, float> OnEvent;   // AttackEnd, Miss, DodgedByTarget, PoiseResist, Skill:<name>, ShieldAbsorb, Regen, Heal
        public static event Action<Hit> OnHit;
        public static Weapon LastWeapon;

        public static void State(GameObject who, string state) { var h = OnState; if (h != null) h(who, state); }
        public static void Event(GameObject who, string name, float value = 0f) { var h = OnEvent; if (h != null) h(who, name, value); }
        public static void Hits(Hit hit) { var h = OnHit; if (h != null) h(hit); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Enabled = false; OnState = null; OnEvent = null; OnHit = null; LastWeapon = default(Weapon); }
    }
}

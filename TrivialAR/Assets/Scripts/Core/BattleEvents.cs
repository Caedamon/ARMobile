using System;
using Combat;
using UnityEngine;

namespace Core
{
    // Lightweight event bus for HUD messages (decouples AI from UI).
    public static class BattleEvents
    {
        // Fired for short action strings (e.g., "Dodge!", "Punch!", "Kick!")
        public static event Action<MeleeAI, string> OnActionText;

        // Broadcast a freeform action message for 'who'.
        public static void AnnounceAction(MeleeAI who, string text)
        {
            // Keep UI optional; no hard dependency from combat to UI.
            OnActionText?.Invoke(who, text);
        }

        // Convenience for damage notifications shown on the victim's side.
        public static void AnnounceDamage(MeleeAI target, float amount)
        {
            OnActionText?.Invoke(target, $"Got hit for {Mathf.RoundToInt(amount)}");
        }

        /// <summary>Every hit with its damage kind (Ranged1: projectiles say whether they were Physical or Magical). Melee hits are Physical.</summary>
        public static event Action<MeleeAI, float, Weaponary.DamageKind> OnDamageDealt;

        /// <summary>The same 'Got hit' text as AnnounceDamage, and the hit with its damage kind for anyone listening.</summary>
        public static void AnnounceDamage(MeleeAI target, float amount, Weaponary.DamageKind kind)
        {
            AnnounceDamage(target, amount);
            OnDamageDealt?.Invoke(target, amount, kind);
        }
    }
}
// File: Assets/Scripts/Economy/ScrollEffects.cs
using System;
using System.Collections.Generic;
using Fighters;
using UnityEngine;

namespace Economy
{
    /// <summary>
    /// The scrolls that work in a fight (Shielding, Empowerment, Regeneration).
    ///  1. BEFORE the fight the player picks scrolls (Arm). Only one scroll of each effect can be picked.
    ///  2. When the fight begins BeginEncounter uses them up and puts each one on the hero as a timed effect of the hero's SkillRunner. That is
    ///     the same modifier system the talents and archetype abilities use (damage taken, damage dealt, health per second), so a scroll stacks
    ///     with them the way two skills do, and shows up with its icon in the buff row next to the portrait.
    ///  3. When the fight is over EndEncounter takes the effects off again.
    /// </summary>
    public static class ScrollEffects
    {
        public struct Armed
        {
            public ShopItemDefinition item;
            public ItemQuality quality;
        }

        sealed class ActiveEffect
        {
            public SkillRunner runner;
            public SkillDefinition def;
            public ItemEffectKind kind;
        }

        static readonly List<Armed> _armed = new List<Armed>();
        static readonly List<ActiveEffect> _active = new List<ActiveEffect>();

        /// <summary>The picked scrolls changed.</summary>
        public static event Action ArmedChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _armed.Clear(); _active.Clear(); ArmedChanged = null; }

        // ------------------------------------------------------------------ picking before the fight
        public static IList<Armed> ArmedList { get { return _armed; } }

        public static bool IsArmed(ShopItemDefinition item, ItemQuality q)
        {
            foreach (var a in _armed) if (a.item == item && a.quality == q) return true;
            return false;
        }

        /// <summary>Is a scroll of this effect picked (any quality)?</summary>
        public static bool IsEffectArmed(ItemEffectKind kind)
        {
            foreach (var a in _armed) if (a.item != null && a.item.effect == kind) return true;
            return false;
        }

        /// <summary>Picks a scroll for the next fight, replacing a picked one with the same effect. False if it is not owned or not a fight scroll.</summary>
        public static bool Arm(ShopItemDefinition item, ItemQuality q)
        {
            if (item == null || item.use != ItemUse.BeforeEncounter) return false;
            if (Inventory.Count(item, q) <= 0) return false;
            _armed.RemoveAll(a => a.item == null || a.item.effect == item.effect);   // one of each effect
            _armed.Add(new Armed { item = item, quality = q });
            Raise();
            return true;
        }

        public static void Disarm(ShopItemDefinition item, ItemQuality q)
        {
            if (_armed.RemoveAll(a => a.item == item && a.quality == q) > 0) Raise();
        }

        /// <summary>Picked -> not picked, not picked -> picked.</summary>
        public static void Toggle(ShopItemDefinition item, ItemQuality q)
        {
            if (IsArmed(item, q)) Disarm(item, q); else Arm(item, q);
        }

        public static void ClearArmed()
        {
            if (_armed.Count == 0) return;
            _armed.Clear();
            Raise();
        }

        /// <summary>Drops picks the player no longer owns (everything is checked again when the fight begins).</summary>
        public static void Validate()
        {
            if (_armed.RemoveAll(a => a.item == null || Inventory.Count(a.item, a.quality) <= 0) > 0) Raise();
        }

        static void Raise() { if (ArmedChanged != null) ArmedChanged(); }

        // ------------------------------------------------------------------ the fight
        public static bool EncounterRunning { get { return _active.Count > 0; } }

        /// <summary>
        /// The fight has begun: uses up the picked scrolls and puts their effects on the hero. Returns a line for each one that took effect.
        /// A scroll that cannot be put on (no runner on the hero) is NOT used up.
        /// </summary>
        public static List<string> BeginEncounter(GameObject hero)
        {
            var lines = new List<string>();
            EndEncounter();                                   // never carry anything over from an earlier fight
            if (_armed.Count == 0) return lines;

            var runner = hero != null ? hero.GetComponent<SkillRunner>() : null;
            if (runner == null)
            {
                Debug.LogWarning("[Shop] The hero has no SkillRunner, so the scrolls were not used.");
                return lines;
            }

            var picked = new List<Armed>(_armed);
            _armed.Clear();
            var used = new HashSet<ItemEffectKind>();
            foreach (var a in picked)
            {
                if (a.item == null || used.Contains(a.item.effect)) continue;     // no duplicate effect of one type
                if (!Inventory.TryRemove(a.item, a.quality)) continue;           // sold out meanwhile

                var def = MakeEffect(a.item, a.quality);
                if (def == null)
                {
                    Inventory.AddNoCommit(a.item, a.quality);                    // not a fight effect: give it back
                    ShopState.Commit();
                    continue;
                }
                var v = a.item.Variant(a.quality);
                runner.ApplyTimedEffect(def, v.durationSeconds > 0.01f ? v.durationSeconds : WholeFight);
                used.Add(a.item.effect);
                _active.Add(new ActiveEffect { runner = runner, def = def, kind = a.item.effect });
                lines.Add(a.item.FullName(a.quality));
                Debug.Log("[Shop] Used " + a.item.FullName(a.quality) + " (" + a.item.effect + " " + Mathf.RoundToInt(v.strength * 100f) + "%).");
            }
            Raise();
            return lines;
        }

        /// <summary>The fight is over (or never started): takes every scroll effect off the hero.</summary>
        public static void EndEncounter()
        {
            foreach (var e in _active)
            {
                if (e.runner != null) e.runner.RemoveTimedEffect(e.def);
                if (e.def != null) UnityEngine.Object.Destroy(e.def);
            }
            _active.Clear();
        }

        const float WholeFight = 86400f;     // "until the fight is over": EndEncounter removes it long before this runs out

        /// <summary>
        /// A scroll's effect as a SkillDefinition, filled in at runtime so the numbers come from the item asset. The runner reads only the
        /// modifier fields of it (damage dealt / taken, health per second ...), exactly as for a talent.
        /// </summary>
        static SkillDefinition MakeEffect(ShopItemDefinition item, ItemQuality q)
        {
            var v = item.Variant(q);
            var d = ScriptableObject.CreateInstance<SkillDefinition>();
            d.hideFlags = HideFlags.HideAndDontSave;
            d.skillId = "scroll:" + item.Id;
            d.name = d.skillId;
            d.displayName = item.displayName;
            d.description = item.Describe(q);
            d.icon = item.icon;
            d.trigger = SkillTrigger.Passive;
            d.appliesTo = SkillTarget.Self;
            d.showPopup = false;

            switch (item.effect)
            {
                case ItemEffectKind.DamageReduction: d.damageTaken = -Mathf.Abs(v.strength); break;
                case ItemEffectKind.DamageBoost:     d.damageDealt = Mathf.Abs(v.strength); break;
                case ItemEffectKind.HealthRegen:     d.regenPerSecond = Mathf.Abs(v.strength); break;
                default:
                    UnityEngine.Object.Destroy(d);
                    return null;
            }
            return d;
        }
    }
}

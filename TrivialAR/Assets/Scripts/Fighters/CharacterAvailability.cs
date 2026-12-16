// File: Assets/Scripts/Fighters/CharacterAvailability.cs
using System.Collections.Generic;
using UnityEngine;

namespace Fighters
{
    /// <summary>Which random roll a fighter is picked for. Each pool has its own rules (see CharacterAvailability).</summary>
    public enum FighterPool
    {
        Recruit,   // a hero the player can recruit (the roster candidates)
        Ally,      // a random teammate in a group fight
        Enemy,     // a random opponent (one-on-one, group, last hero standing)
        Boss       // the finale boss
    }

    /// <summary>The two arenas.</summary>
    public enum ArenaKind { Standard, Expansion }

    /// <summary>
    /// The one place that answers "may this character be used here?". Three kinds of characters:
    ///   standard player characters and standard enemy characters: every rule is exactly as before (a model is used on a side when it has
    ///     that side's prefab in the FighterCatalog);
    ///   purchasable characters: every model listed in the ExpansionCharacters asset, and every model whose archetype has an entry or an
    ///     offer there. A future purchasable character is covered as soon as it is registered there (Tools > Kaiju > Expansion).
    /// Purchasable characters never depend on having a Player or Enemy prefab; these are separate questions:
    ///   IsPurchasable    - sold in the shop (configuration: the ExpansionCharacters asset)
    ///   IsUnlocked       - this account bought it (ArchetypeUnlocks, shop.json)
    ///   CanRecruit       - may be offered as a recruit: released ('available'), not a variant form, and unlocked
    ///   InPool(Ally / Enemy / Boss) - never for a purchasable character, bought or not (special Expansion Arena encounters are a later decision)
    ///   AvailableInArena - an owned purchasable hero may fight in both arenas; standard characters as before
    ///   ShowInCodex      - purchasable archetypes are left out of the Codex (and of discovery) until unlocked
    /// </summary>
    public static class CharacterAvailability
    {
        /// <summary>Editor checks only (Tools > Kaiju > Expansion > Check Character Availability): pretend these unlocks / releases. Null in the game.</summary>
        public static System.Func<string, bool> UnlockOverride;
        public static System.Func<ExpansionCharacters.Entry, bool> ReleasedOverride;

        static bool Unlocked(string archetypeId)
        {
            if (UnlockOverride != null) return !string.IsNullOrEmpty(archetypeId) && UnlockOverride(archetypeId);
            return Economy.ArchetypeUnlocks.IsUnlocked(archetypeId);
        }
        static ExpansionCharacters Registry(FighterCatalog catalog)
        {
            if (catalog != null && catalog.expansion != null) return catalog.expansion;
            return ExpansionCharacters.Active;
        }

        // ------------------------------------------------------------------ what a character is
        /// <summary>True for every purchasable model (bought or not, released or not, variant forms included).</summary>
        public static bool IsPurchasable(FighterCatalog catalog, string modelId)
        {
            if (string.IsNullOrEmpty(modelId)) return false;
            var reg = Registry(catalog);
            if (reg == null) return false;
            if (reg.Find(modelId) != null) return true;
            var a = catalog != null ? catalog.ArchetypeOf(modelId) : null;
            return a != null && IsPurchasableArchetype(reg, a);
        }

        /// <summary>True when the archetype is sold: it has an offer, one of the registered models belongs to it, or one of its models is registered.</summary>
        public static bool IsPurchasableArchetype(ExpansionCharacters reg, ArchetypeDefinition a)
        {
            if (a == null) return false;
            if (reg == null) reg = ExpansionCharacters.Active;
            if (reg == null) return false;
            if (reg.FindOffer(a.Id) != null) return true;
            foreach (var e in reg.characters) if (e != null && e.archetypeId == a.Id) return true;
            if (a.modelIds != null) foreach (var id in a.modelIds) if (reg.Find(id) != null) return true;
            if (a.variantModelIds != null) foreach (var id in a.variantModelIds) if (reg.Find(id) != null) return true;
            return false;
        }

        /// <summary>The archetype id a purchase of this model is stored under (both Farmers: "Farmer"). Empty when unknown.</summary>
        public static string ArchetypeIdOf(FighterCatalog catalog, string modelId)
        {
            var reg = Registry(catalog);
            var e = reg != null ? reg.Find(modelId) : null;
            if (e != null && !string.IsNullOrEmpty(e.archetypeId)) return e.archetypeId;
            var a = catalog != null ? catalog.ArchetypeOf(modelId) : null;
            return a != null ? a.Id : "";
        }

        /// <summary>A form of another model (4GTN Forgotten, Space Ranger in flight): never a character of its own.</summary>
        public static bool IsVariant(FighterCatalog catalog, string modelId)
        {
            var reg = Registry(catalog);
            var e = reg != null ? reg.Find(modelId) : null;
            if (e != null && e.variantOnly) return true;
            if (catalog != null && catalog.archetypes != null)
                foreach (var a in catalog.archetypes.entries)
                    if (a != null && a.variantModelIds != null && a.variantModelIds.Contains(modelId)) return true;
            return false;
        }

        /// <summary>The account owns this purchasable character. Always true for a standard character.</summary>
        public static bool IsUnlocked(FighterCatalog catalog, string modelId)
        {
            if (!IsPurchasable(catalog, modelId)) return true;
            return Unlocked(ArchetypeIdOf(catalog, modelId));
        }

        /// <summary>The purchasable model is finished and may be sold ('available' in ExpansionCharacters). Standard characters: always.</summary>
        public static bool IsReleased(FighterCatalog catalog, string modelId)
        {
            var reg = Registry(catalog);
            var e = reg != null ? reg.Find(modelId) : null;
            if (e == null) return true;
            return ReleasedOverride != null ? ReleasedOverride(e) : e.available;
        }

        // ------------------------------------------------------------------ the pools
        /// <summary>May this catalog model be rolled for this pool? The model also needs the prefab of the side it fights on.</summary>
        public static bool InPool(FighterCatalog catalog, FighterCatalog.Model m, FighterPool pool)
        {
            if (m == null || string.IsNullOrEmpty(m.id)) return false;
            bool playerSide = pool == FighterPool.Recruit || pool == FighterPool.Ally;
            var prefab = playerSide ? m.playerPrefab : m.enemyPrefab;
            if (prefab == null) return false;                             // it cannot fight on that side at all
            if (!IsPurchasable(catalog, m.id)) return true;               // standard characters: unchanged
            return pool == FighterPool.Recruit && CanRecruitPurchasable(catalog, m.id);
        }

        /// <summary>May this model be offered as a recruit?</summary>
        public static bool CanRecruit(FighterCatalog catalog, string modelId)
        {
            return catalog != null && InPool(catalog, catalog.Find(modelId), FighterPool.Recruit);
        }

        static bool CanRecruitPurchasable(FighterCatalog catalog, string modelId)
        {
            return IsReleased(catalog, modelId) && !IsVariant(catalog, modelId) && IsUnlocked(catalog, modelId);
        }

        /// <summary>
        /// May a hero of this model fight in this arena? Standard characters: yes. Purchasable ones: once unlocked, in both arenas
        /// (the Standard Arena with the usual floor pickups; the signature loadout only in the Expansion Arena, see ArenaFighterSpawner).
        /// </summary>
        public static bool AvailableInArena(FighterCatalog catalog, string modelId, ArenaKind arena)
        {
            if (!IsPurchasable(catalog, modelId)) return true;
            return (!IsVariant(catalog, modelId) || FighterSkins.IsSkin(modelId)) && IsUnlocked(catalog, modelId);   // a look the hero switched to (4GTN Forgotten) may fight
        }

        // ------------------------------------------------------------------ the Codex
        /// <summary>Is this archetype part of the Codex for this account? Standard archetypes: always. Purchasable ones: only once unlocked.</summary>
        public static bool ShowInCodex(ExpansionCharacters reg, ArchetypeDefinition a)
        {
            if (a == null) return false;
            if (!IsPurchasableArchetype(reg, a)) return true;
            return Unlocked(a.Id);
        }

        public static bool ShowInCodex(ArchetypeDefinition a) { return ShowInCodex(null, a); }
    }
}

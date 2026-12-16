using System;
using Combat;

namespace Fighters
{
    /// <summary>
    /// What kind of creature an archetype is. An archetype can have several (Skeleton Golem: Undead and Construct). Set on the
    /// ArchetypeDefinition; skill conditions read it. Saved as a bit mask, so only ever ADD new values with the next free bit.
    /// </summary>
    [Flags]
    public enum CreatureTag
    {
        None = 0,
        Living = 1 << 0,
        Undead = 1 << 1,
        Demonic = 1 << 2,
        Construct = 1 << 3,
        Beast = 1 << 4,
        Elemental = 1 << 5,
        Aberration = 1 << 6
    }

    /// <summary>Reads a fighter's creature tags: from its archetype when the archetype has any, otherwise from the old model-name rules.</summary>
    public static class CreatureTags
    {
        /// <summary>The tags of the fighter's archetype, or the old name rules when it has none ticked.</summary>
        public static CreatureTag Of(FighterBrain b)
        {
            if (b == null) return CreatureTag.None;
            var r = b.GetComponent<SkillRunner>();
            var a = r != null ? r.Archetype : null;
            if (a != null && a.creatureTags != CreatureTag.None) return a.creatureTags;
            return FromModelName(b.ModelId);
        }

        /// <summary>The rules that were used before creature tags existed (kept as the fallback, so untagged archetypes behave as before).</summary>
        public static CreatureTag FromModelName(string modelId)
        {
            if (string.IsNullOrEmpty(modelId)) return CreatureTag.None;
            CreatureTag t = CreatureTag.None;
            if (SkillTags.IsUndeadByName(modelId)) t |= CreatureTag.Undead;
            if (SkillTags.IsConstructByName(modelId)) t |= CreatureTag.Construct;
            if (t == CreatureTag.None) t = CreatureTag.Living;
            return t;
        }

        public static bool Has(FighterBrain b, CreatureTag any)
        {
            return any != CreatureTag.None && (Of(b) & any) != 0;
        }

        public static bool IsUndead(FighterBrain b) { return Has(b, CreatureTag.Undead); }

        /// <summary>Living = a living creature that is not undead and not a construct (what life steal and 'living' skills look for).</summary>
        public static bool IsLiving(FighterBrain b)
        {
            var t = Of(b);
            return (t & (CreatureTag.Undead | CreatureTag.Construct)) == 0;
        }
    }
}

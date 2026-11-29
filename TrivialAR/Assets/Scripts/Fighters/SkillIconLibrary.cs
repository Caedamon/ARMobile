using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fighters
{
    /// <summary>
    /// The icon of every skill, by skill name (e.g. "Fleshless"). One asset for the whole game; skills that are the same on several
    /// archetypes share one entry, so they share one icon. Every icon is a Sprite field: change any of them in the Inspector, no code.
    /// Nothing reads this yet - the talent pages will (SkillIconLibrary.Find(skillId)).
    /// Built by Tools > Kaiju > Skills > Fill Skill Icon Library (SkillIconLibraryBuilder).
    /// </summary>
    [CreateAssetMenu(fileName = "SkillIcons", menuName = "Kaiju/Skill Icon Library")]
    public sealed class SkillIconLibrary : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            [Tooltip("The skill's name, exactly as it appears in the talent data. Skills that are the same on several archetypes use one entry.")]
            public string skillId;
            public Sprite icon;
            [Tooltip("Where the first pick came from (pack and number). Information only.")]
            public string source;
        }

        public List<Entry> entries = new List<Entry>();

        Dictionary<string, Sprite> _lookup;

        /// <summary>The icon of a skill, or null if there is none (the talent page then shows its own placeholder).</summary>
        public Sprite Find(string skillId)
        {
            if (string.IsNullOrEmpty(skillId)) return null;
            if (_lookup == null) Rebuild();
            Sprite s;
            return _lookup.TryGetValue(skillId.Trim().ToLowerInvariant(), out s) ? s : null;
        }

        void Rebuild()
        {
            _lookup = new Dictionary<string, Sprite>();
            foreach (var e in entries)
            {
                if (e == null || string.IsNullOrEmpty(e.skillId) || e.icon == null) continue;
                _lookup[e.skillId.Trim().ToLowerInvariant()] = e.icon;
            }
        }

        void OnValidate() { _lookup = null; }   // an Inspector change shows up immediately
    }
}

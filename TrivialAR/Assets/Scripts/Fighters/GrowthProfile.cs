using UnityEngine;

namespace Fighters
{
    /// <summary>
    /// The growth tuning sheet (stats overhaul): what a hero gains per level, from which attribute. Lives at
    /// Resources/GrowthProfile.asset (Tools > Kaiju > Stats > Set Up Growth Profile); without the asset the defaults below are used.
    /// Changing numbers here affects FUTURE level-ups only. Growth already saved on a hero is never rewritten.
    /// Raise Version when you change the numbers, so a hero's record shows which rules its latest levels used.
    /// </summary>
    [CreateAssetMenu(fileName = "GrowthProfile", menuName = "Kaiju/Growth Profile")]
    public sealed class GrowthProfile : ScriptableObject
    {
        [Tooltip("Raise this whenever you change the numbers below. Saved on each hero next to the growth it earned.")]
        public int version = 1;

        [Header("Per level: base + attribute x per point")]
        [Tooltip("Max HP per level: 20 + 2 per MIGHT.")]
        public float hpBase = 20f;
        public float hpPerMight = 2f;
        [Tooltip("Physical power per level: 2 + 0.4 per MIGHT.")]
        public float physicalBase = 2f;
        public float physicalPerMight = 0.4f;
        [Tooltip("Magical power per level: 2 + 0.4 per EDUCATION.")]
        public float magicalBase = 2f;
        public float magicalPerEducation = 0.4f;
        [Tooltip("Healing power per level: 2 + 0.4 per EDUCATION.")]
        public float healingBase = 2f;
        public float healingPerEducation = 0.4f;
        [Tooltip("Armour per level: 1 + 0.3 per EGO.")]
        public float armourBase = 1f;
        public float armourPerEgo = 0.3f;
        [Tooltip("Magical resistance per level: 1 + 0.3 per INSIGHT.")]
        public float resistanceBase = 1f;
        public float resistancePerInsight = 0.3f;

        [Header("Max HP right now (not historical)")]
        [Tooltip("HP per point of MIGHT the hero has now. Kept from the old rules (16).")]
        public float immediateHpPerMight = 16f;
        [Tooltip("Base HP for an archetype whose base stats are not set yet (the old universal 120).")]
        public float legacyBaseHp = 120f;

        [Header("Migration of heroes from before the overhaul")]
        [Tooltip("Every existing hero is treated as if each attribute started here at level 1 and rose evenly to today's value (approved: 7).")]
        public float migrationStartAttribute = 7f;

        static GrowthProfile _current;

        /// <summary>The asset in Resources, or a default copy when there is none.</summary>
        public static GrowthProfile Current
        {
            get
            {
                if (_current == null) _current = Resources.Load<GrowthProfile>("GrowthProfile");
                if (_current == null)
                {
                    _current = CreateInstance<GrowthProfile>();
                    _current.hideFlags = HideFlags.DontSave;
                }
                return _current;
            }
        }
    }
}

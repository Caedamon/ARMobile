// File: Assets/Scripts/Fighters/FighterSkins.cs
namespace Fighters
{
    /// <summary>
    /// Looks a hero can switch between on the Hero page of the Book ("Look" button). The models of one group are the same fighter in
    /// everything but the model (same archetype, skills, stats and level), so switching only changes the model and gives a fitting new name.
    /// Add a group here to give another archetype a choice of looks. Every model in a group needs a player prefab in the FighterCatalog.
    /// </summary>
    public static class FighterSkins
    {
        struct Skin { public string modelId, label; public Skin(string m, string l) { modelId = m; label = l; } }

        static readonly Skin[][] Groups =
        {
            new[] { new Skin("4GTN", "Pristine"), new Skin("4GTN_Forgotten", "Forgotten") },
            new[] { new Skin("Male_Farmer", "Male"), new Skin("Female_Farmer", "Female") },
        };

        /// <summary>True if this model is one of the looks of a group.</summary>
        public static bool IsSkin(string modelId)
        {
            int g, i;
            return Locate(modelId, out g, out i);
        }

        /// <summary>The look that comes after this model in its group (wraps round). False when the model has no other look.</summary>
        public static bool TryNext(string modelId, out string nextModelId, out string nextLabel)
        {
            nextModelId = null; nextLabel = null;
            int g, i;
            if (!Locate(modelId, out g, out i) || Groups[g].Length < 2) return false;
            var n = Groups[g][(i + 1) % Groups[g].Length];
            nextModelId = n.modelId; nextLabel = n.label;
            return true;
        }

        /// <summary>The name of a model's look ("Forgotten"), or null.</summary>
        public static string LabelOf(string modelId)
        {
            int g, i;
            return Locate(modelId, out g, out i) ? Groups[g][i].label : null;
        }

        static bool Locate(string modelId, out int group, out int index)
        {
            group = index = -1;
            if (string.IsNullOrEmpty(modelId)) return false;
            for (int g = 0; g < Groups.Length; g++)
                for (int i = 0; i < Groups[g].Length; i++)
                    if (Groups[g][i].modelId == modelId) { group = g; index = i; return true; }
            return false;
        }
    }
}

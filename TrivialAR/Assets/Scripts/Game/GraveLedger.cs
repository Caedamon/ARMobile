// File: Assets/Scripts/Game/GraveLedger.cs
using System.Collections.Generic;

namespace Game
{
    /// <summary>
    /// Keeps the graveyard of the save file in order: ONE memorial per hero.
    /// It runs on every load and every save (SaveSystem), so nothing else has to remember it:
    ///  - an old grave (made before the death history existed) gets its history record, with the epitaph, legend and epithet frozen as the pages used to show them,
    ///  - when a resurrected hero dies again, the game adds a new memorial that carries all his earlier deaths; this folds the older memorial of the same hero
    ///    into it, so the hero has a single memorial that lists every death (the earlier one is marked resurrected, nothing is deleted from the history).
    /// Safe to run again and again: a text that is already frozen is never changed.
    /// </summary>
    public static class GraveLedger
    {
        public static void Normalize(SaveData save)
        {
            if (save == null || save.fallen == null) return;

            // drop empty entries and give every grave its history
            for (int i = save.fallen.Count - 1; i >= 0; i--)
            {
                var g = save.fallen[i];
                if (g == null) { save.fallen.RemoveAt(i); continue; }
                g.EnsureHistory();
            }

            // one memorial per hero: oldest first, so when the same hero shows up again the new memorial takes over the old one and goes to the end
            var result = new List<FallenFighter>();
            var byHero = new Dictionary<string, FallenFighter>();
            bool merged = false;
            foreach (var g in save.fallen)
            {
                if (string.IsNullOrEmpty(g.heroId)) { result.Add(g); continue; }
                FallenFighter earlier;
                if (byHero.TryGetValue(g.heroId, out earlier))
                {
                    g.AbsorbEarlier(earlier);
                    result.Remove(earlier);
                    merged = true;
                }
                byHero[g.heroId] = g;
                result.Add(g);
            }
            if (!merged) return;

            save.fallen.Clear();                 // the same list object: whoever holds it (the Book) sees the result
            save.fallen.AddRange(result);
        }
    }
}

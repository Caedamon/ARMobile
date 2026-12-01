using System;
using System.Collections.Generic;
using Fighters;
using UnityEngine;

namespace Game
{
    public enum Pronoun { He, She, It }
    public enum FallenKind { Human, Undead, Robot }

    /// <summary>
    /// The memorial of ONE hero (all his deaths). Stored in the save file and shown on the graveyard pages of the Book (two pages, plus two more
    /// for the chronicle of a hero who fell more than once). The top-level fields (level, killer, mode ...) describe the LATEST death; every death,
    /// with its frozen texts, is in `deaths`. A hero who is resurrected keeps his memorial (marked Resurrected); when he dies again the new death is
    /// appended to the same memorial (GraveLedger).
    /// </summary>
    [Serializable]
    public sealed class FallenFighter
    {
        public string displayName = "Unnamed";
        public string modelId;
        public FighterTier tier = FighterTier.Normal;
        public int level = 1;
        public int wins;
        public int fights;            // total fights, the last one being the one that killed them
        public string killerName = "";
        public int killerLevel;

        // Added with the two-page graves. Heroes who died before this have detailed = false and get a shorter text.
        public bool detailed;
        public FightMode mode = FightMode.DeathMatch;   // the kind of fight they died in
        public Pronoun pronoun = Pronoun.He;
        public FallenKind heroKind = FallenKind.Human;
        public FallenKind killerKind = FallenKind.Human;
        public bool killerIsBoss;
        public int bossesDefeated;
        public int bestStreak;
        public string bestStyle = "";    // e.g. "One-handed"
        public int bestStyleLevel;

        // Added with the Scroll of Resurrection. A copy of the whole fighter as he died, so he can come back exactly as he was.
        // Graves from before this have hasSnapshot = false (they are rebuilt from the numbers above).
        public bool hasSnapshot;
        public FighterData snapshot;
        public bool resurrected;         // a Scroll of Resurrection has been used on this grave (it stays in the Book as history; the hero lives again)

        // Added with the death history. Old graves get these filled in when the save is loaded (GraveLedger.Normalize).
        public string heroId = "";                                      // FighterData.id: the same hero's graves are one memorial
        public List<DeathRecord> deaths = new List<DeathRecord>();      // every death, oldest first, with its epitaph frozen at the time

        /// <summary>The latest death (null only for a grave that has not been normalised yet).</summary>
        public DeathRecord Latest { get { return deaths != null && deaths.Count > 0 ? deaths[deaths.Count - 1] : null; } }
        /// <summary>Times fallen.</summary>
        public int TimesFallen { get { return deaths != null && deaths.Count > 0 ? deaths.Count : 1; } }
        /// <summary>Times resurrected.</summary>
        public int TimesResurrected
        {
            get
            {
                if (deaths == null || deaths.Count == 0) return resurrected ? 1 : 0;
                int n = 0;
                foreach (var d in deaths) if (d != null && d.resurrected) n++;
                return n;
            }
        }

        public FallenFighter() { }

        public FallenFighter(FighterData d, FighterData killer)
        {
            displayName = d.displayName;
            modelId = d.modelId;
            tier = d.tier;
            level = d.level;
            wins = d.wins;
            fights = d.fights;
            killerName = killer != null ? killer.displayName : "";
            killerLevel = killer != null ? killer.level : 0;
        }

        /// <summary>The full record made when a hero dies: how, against whom, and what they achieved.</summary>
        public static FallenFighter Record(FighterCatalog catalog, FighterData hero, FighterData killer, FightMode mode)
        {
            var f = new FallenFighter(hero, killer);
            f.detailed = true;
            f.mode = mode;

            var hg = catalog != null ? catalog.GenderOf(hero.modelId, FighterSide.Player) : FighterGender.NotSet;
            f.pronoun = PronounFor(hg, hero.displayName);
            f.heroKind = KindOf(hg);
            if (killer != null)
            {
                var kg = catalog != null ? catalog.GenderOf(killer.modelId, FighterSide.Enemy) : FighterGender.NotSet;
                f.killerKind = KindOf(kg);
            }
            f.killerIsBoss = mode == FightMode.Boss && killer != null;

            f.bossesDefeated = hero.bossesDefeated;
            f.bestStreak = hero.bestStreak;

            int best = 0;
            foreach (var key in ProgressionRules.ProfKeys)
            {
                int lv = ProgressionRules.ProfLevel(hero, key);
                if (lv > best) { best = lv; f.bestStyle = ProgressionRules.StyleLabel(key); }
            }
            f.bestStyleLevel = best;

            f.heroId = hero.id;

            // the history: the hero's earlier deaths (they travel with him) plus this one. Earlier records are copied as they are, never rewritten.
            var history = CopyRecords(hero.deathHistory);
            var previous = history.Count > 0 ? history[history.Count - 1] : null;
            var rec = new DeathRecord
            {
                number = history.Count + 1,
                heroLevel = hero.level,
                fights = hero.fights,
                winsAtDeath = hero.wins,
                battlesSurvived = previous != null ? Math.Max(0, hero.fights - previous.fights) : hero.fights,
                killerName = killer != null ? killer.displayName : "",
                killerLevel = killer != null ? killer.level : 0,
                killerIsBoss = f.killerIsBoss,
                killerKind = (int)f.killerKind,
                mode = mode,
                dateUtc = DateTime.UtcNow.ToString("o"),
            };
            if (killer != null && catalog != null)
            {
                var arch = catalog.ArchetypeOf(killer.modelId);
                if (arch != null) rec.killerArchetype = arch.displayName;
            }
            history.Add(rec);
            f.deaths = history;
            GraveText.Freeze(f);                                    // epitaph, legend and epithet: written now, kept for ever

            // the whole fighter, for the Scroll of Resurrection (with his history and titles)
            try
            {
                var snap = JsonUtility.FromJson<FighterData>(JsonUtility.ToJson(hero));
                DeathLegacy.Award(snap, f, LegacyTrigger.OnDeath);   // titles earned by dying like this (kept when he comes back)
                snap.deathHistory = CopyRecords(f.deaths);
                f.snapshot = snap;
                f.hasSnapshot = true;
            }
            catch (Exception) { f.hasSnapshot = false; }
            return f;
        }

        /// <summary>A deep copy of a list of death records (the records of a hero and of his memorial are separate copies).</summary>
        public static List<DeathRecord> CopyRecords(List<DeathRecord> source)
        {
            var list = new List<DeathRecord>();
            if (source == null) return list;
            foreach (var r in source)
                if (r != null) list.Add(JsonUtility.FromJson<DeathRecord>(JsonUtility.ToJson(r)));
            return list;
        }

        /// <summary>
        /// Makes sure the memorial has its death history: an old grave (made before the history existed) gets ONE record built from what it says now,
        /// with the epitaph, legend and epithet written out the way the pages showed them, so they are frozen from now on.
        /// </summary>
        public void EnsureHistory()
        {
            if (deaths == null) deaths = new List<DeathRecord>();
            if (string.IsNullOrEmpty(heroId) && snapshot != null && !string.IsNullOrEmpty(snapshot.id)) heroId = snapshot.id;
            if (deaths.Count == 0)
            {
                deaths.Add(new DeathRecord
                {
                    number = 1, heroLevel = level, fights = fights, winsAtDeath = wins, battlesSurvived = fights,
                    killerName = killerName ?? "", killerLevel = killerLevel, killerIsBoss = killerIsBoss, killerKind = (int)killerKind,
                    mode = mode, resurrected = resurrected,
                });
            }
            GraveText.Freeze(this);
        }

        /// <summary>
        /// This memorial is the LATER one of the same hero: it takes over the deaths of the earlier memorial (nothing is lost; a record the later one already
        /// has is kept as it is). All deaths but the latest are marked as undone by a resurrection.
        /// </summary>
        public void AbsorbEarlier(FallenFighter earlier)
        {
            if (earlier == null || earlier == this) return;
            earlier.EnsureHistory();
            EnsureHistory();
            var all = new List<DeathRecord>(deaths);
            foreach (var e in earlier.deaths)
            {
                bool have = false;
                foreach (var d in all) if (d.fights == e.fights && d.killerName == e.killerName && d.heroLevel == e.heroLevel) { have = true; break; }
                if (!have) all.Add(e);
            }
            all.Sort((x, y) => x.fights != y.fights ? x.fights.CompareTo(y.fights) : x.number.CompareTo(y.number));
            for (int i = 0; i < all.Count; i++)
            {
                all[i].number = i + 1;
                if (i < all.Count - 1) all[i].resurrected = true;
                else all[i].resurrected = resurrected;
            }
            deaths = all;
            if (string.IsNullOrEmpty(heroId)) heroId = earlier.heroId;
            for (int i = 0; i < deaths.Count; i++) GraveText.FreezeAt(this, i);     // records taken over from an old memorial get their words too
        }

        /// <summary>The memorial as it was at the death with this index: its top-level fields are those of that death (the records are shared, not copied).</summary>
        public FallenFighter ViewAt(int index)
        {
            var r = deaths[index];
            var v = new FallenFighter
            {
                displayName = displayName, modelId = modelId, tier = tier, heroId = heroId,
                level = r.heroLevel > 0 ? r.heroLevel : level,
                wins = r.winsAtDeath >= 0 ? r.winsAtDeath : wins,
                fights = r.fights,
                killerName = r.killerName, killerLevel = r.killerLevel,
                detailed = detailed || deaths.Count > 1, mode = r.mode, pronoun = pronoun, heroKind = heroKind,
                killerKind = (FallenKind)r.killerKind, killerIsBoss = r.killerIsBoss,
                bossesDefeated = bossesDefeated, bestStreak = bestStreak, bestStyle = bestStyle, bestStyleLevel = bestStyleLevel,
                resurrected = r.resurrected,
            };
            v.deaths = deaths.GetRange(0, index + 1);
            return v;
        }

        /// <summary>The pronoun to use. Old graves (no record) guess from the first name.</summary>
        public Pronoun Pron()
        {
            if (detailed) return pronoun;
            return FighterGenerator.IsFemaleName(displayName) ? Pronoun.She : Pronoun.He;
        }

        static Pronoun PronounFor(FighterGender g, string name)
        {
            switch (g)
            {
                case FighterGender.Male: return Pronoun.He;
                case FighterGender.Female: return Pronoun.She;
                case FighterGender.Robot: return Pronoun.It;
                default: return FighterGenerator.IsFemaleName(name) ? Pronoun.She : Pronoun.He;   // Either / Undead / Not Set: go by the first name
            }
        }

        static FallenKind KindOf(FighterGender g)
        {
            if (g == FighterGender.Undead) return FallenKind.Undead;
            if (g == FighterGender.Robot) return FallenKind.Robot;
            return FallenKind.Human;
        }
    }
}

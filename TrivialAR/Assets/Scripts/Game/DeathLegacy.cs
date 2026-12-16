// File: Assets/Scripts/Game/DeathLegacy.cs
using System;
using System.Collections.Generic;
using Fighters;

namespace Game
{
    public enum LegacyKind
    {
        Epithet,     // the name under the hero's name on the memorial ("The Twice-Fallen")
        Epitaph,     // the sentence on the left page
        Legend,      // the closing line of the right page
        Title        // a title the hero EARNS and keeps (stored on the hero: FighterData.titles); also the hook for future achievements
    }

    /// <summary>When a Title rule is looked at. OnAscension rules see only the hero (LegacyContext.hero; there is no grave).</summary>
    public enum LegacyTrigger { OnDeath, OnResurrection, OnAscension }

    /// <summary>What a rule can look at: one death of one hero, in the context of all the others.</summary>
    public sealed class LegacyContext
    {
        public FallenFighter grave;       // the memorial (its top-level fields describe the latest death)
        public DeathRecord record;        // the death in question (the latest one)
        public DeathRecord previous;      // the death before it (null for the first)
        public int number;                // which death this is (1 = first)
        public int timesFallen;           // deaths so far, this one included
        public int timesResurrected;      // resurrections so far (before this death: number - 1 when every death was undone)
        public int battlesSurvived;       // fights since the last resurrection
        public bool sameKiller;           // somebody who killed him before killed him again
        public bool sameEncounter;        // the same kind of encounter as the death before
        public bool killerIsBoss;
        public string killer;             // "the boss Cryptkeeper" ... (as in the epitaph)
        public int seed;
        public FighterData hero;          // the hero the titles are for (set by Award; the only thing OnAscension rules can look at)
    }

    /// <summary>
    /// One rule of the legacy: "when this is true, these lines (or this title) apply". Rules are plain data in a list (DeathLegacy.Rules).
    /// A new resurrection-related epithet, epitaph, title or achievement is one more rule: DeathLegacy.Register(new LegacyRule { ... }) from anywhere
    /// (a static constructor, a [RuntimeInitializeOnLoadMethod]), without touching the memorial pages or the death code.
    /// </summary>
    public sealed class LegacyRule
    {
        public string id;                          // stable; for a Title this is what is saved on the hero
        public LegacyKind kind;
        public LegacyTrigger trigger = LegacyTrigger.OnDeath;   // Title rules only
        public int priority;                       // the highest matching rule wins (epithets, epitaphs, legends)
        public Func<LegacyContext, bool> when;
        public string[] lines;                     // for Epithet/Epitaph/Legend: one is picked by the context's seed. {killer} {n} {ordinal} are filled in
        public string title;                       // for Title: the words shown
    }

    /// <summary>
    /// The rules for what repeated deaths and resurrections mean: special epitaphs, epithets and earned titles.
    /// Texts are generated ONCE, when the death happens, and stored in the DeathRecord (see GraveText.Freeze), so editing or adding lines here never
    /// changes an old memorial.
    /// </summary>
    public static class DeathLegacy
    {
        public static readonly List<LegacyRule> Rules = new List<LegacyRule>();

        /// <summary>A hero earned a title (fired once per title and hero). A future achievement system can listen here.</summary>
        public static event Action<FighterData, string> TitleEarned;

        /// <summary>The words an earned title is shown with.</summary>
        public static string TitleText(string id)
        {
            foreach (var r in Rules) if (r.kind == LegacyKind.Title && r.id == id) return r.title;
            return id;
        }

        public static void Register(LegacyRule rule)
        {
            if (rule == null || string.IsNullOrEmpty(rule.id)) return;
            for (int i = 0; i < Rules.Count; i++)
                if (Rules[i].id == rule.id && Rules[i].kind == rule.kind) { Rules[i] = rule; return; }     // same id: replaced (so a rule can be overridden)
            Rules.Add(rule);
        }

        // ------------------------------------------------------------------ context
        public static LegacyContext Context(FallenFighter f)
        {
            var c = new LegacyContext { grave = f };
            var list = f != null ? f.deaths : null;
            if (list == null || list.Count == 0) { c.number = 1; c.timesFallen = 1; return c; }

            c.record = list[list.Count - 1];
            c.previous = list.Count > 1 ? list[list.Count - 2] : null;
            c.number = list.Count;
            c.timesFallen = list.Count;
            for (int i = 0; i < list.Count - 1; i++) if (list[i].resurrected) c.timesResurrected++;
            c.battlesSurvived = c.record.battlesSurvived;
            c.killerIsBoss = c.record.killerIsBoss;
            c.killer = GraveText.WhoPublic(f);
            c.seed = GraveText.SeedPublic(f);

            string k = Clean(c.record.killerName);
            if (k.Length > 0)
                for (int i = 0; i < list.Count - 1; i++) if (string.Equals(Clean(list[i].killerName), k, StringComparison.OrdinalIgnoreCase)) { c.sameKiller = true; break; }
            c.sameEncounter = c.previous != null && c.previous.mode == c.record.mode;
            return c;
        }

        static string Clean(string n)
        {
            n = n ?? "";
            if (n.StartsWith("Boss ")) n = n.Substring(5);
            return n.Trim();
        }

        // ------------------------------------------------------------------ texts
        /// <summary>The line of the highest rule of this kind that applies, or null when none does (the normal text is used then).</summary>
        public static string PickText(LegacyKind kind, LegacyContext ctx)
        {
            if (ctx == null) return null;
            LegacyRule best = null;
            foreach (var r in Rules)
            {
                if (r.kind != kind || r.when == null || r.lines == null || r.lines.Length == 0) continue;
                bool ok;
                try { ok = r.when(ctx); } catch (Exception) { ok = false; }
                if (ok && (best == null || r.priority > best.priority)) best = r;
            }
            if (best == null) return null;

            int pick = (ctx.seed >> 3) % best.lines.Length;
            if (pick < 0) pick = -pick;
            return best.lines[pick]
                .Replace("{killer}", string.IsNullOrEmpty(ctx.killer) ? "an unknown foe" : ctx.killer)
                .Replace("{ordinal}", Ordinal(ctx.number))
                .Replace("{n}", ctx.number.ToString());
        }

        /// <summary>For a hero who is alive again after his first death: the epithet his memorial shows. Null = show the epithet of the death.</summary>
        public static string LivingEpithet(FallenFighter f)
        {
            if (f == null || !f.resurrected || f.deaths == null || f.deaths.Count != 1) return null;
            return TitleText("returned");
        }

        static string Ordinal(int n)
        {
            int m100 = n % 100;
            if (m100 >= 11 && m100 <= 13) return n + "th";
            switch (n % 10) { case 1: return n + "st"; case 2: return n + "nd"; case 3: return n + "rd"; default: return n + "th"; }
        }

        // ------------------------------------------------------------------ titles (kept on the hero)
        /// <summary>Looks at every Title rule of this trigger and gives the hero the ones that apply (once each). Returns the ids that are new.</summary>
        public static List<string> Award(FighterData hero, FallenFighter grave, LegacyTrigger trigger)
        {
            var earned = new List<string>();
            if (hero == null) return earned;
            if (hero.titles == null) hero.titles = new List<string>();
            var ctx = trigger == LegacyTrigger.OnAscension && grave == null ? new LegacyContext() : Context(grave);
            ctx.hero = hero;
            foreach (var r in Rules)
            {
                if (r.kind != LegacyKind.Title || r.trigger != trigger || r.when == null || hero.titles.Contains(r.id)) continue;
                bool ok;
                try { ok = r.when(ctx); } catch (Exception) { ok = false; }
                if (!ok) continue;
                hero.titles.Add(r.id);
                earned.Add(r.id);
                if (TitleEarned != null) TitleEarned(hero, r.id);
            }
            return earned;
        }

        // ------------------------------------------------------------------ the rules that exist now
        static DeathLegacy()
        {
            // ---- epithets: repeated deaths (the highest applies)
            Epithet("revenant5", 50, c => c.timesFallen >= 5, "The Unquiet", "The Grave's Regular");
            Epithet("revenant4", 40, c => c.timesFallen == 4, "The Revenant");
            Epithet("slowlearner", 35, c => c.number >= 2 && c.sameKiller, "The Slow Learner");
            Epithet("thrice", 30, c => c.timesFallen == 3, "The Thrice-Fallen");
            Epithet("twice", 20, c => c.timesFallen == 2, "The Twice-Fallen");

            // ---- epitaphs: special lines for a hero who came back (the highest applies)
            Epitaph("again_killer", 40, c => c.number >= 2 && c.sameKiller,
                "Fell to {killer} once more. Some lessons do not survive resurrection.",
                "{killer} again. The grave was not even surprised.",
                "Raised from the dead, only to be put straight back by {killer}.");
            Epitaph("again_quick", 30, c => c.number >= 2 && c.battlesSurvived <= 1,
                "Returned from the grave for a single battle. {killer} saw to the rest.",
                "Resurrected at great expense. Lasted one fight.",
                "Back from the dead for exactly one battle. {killer} was not impressed.");
            Epitaph("again_boss", 20, c => c.number >= 2 && c.sameEncounter && c.killerIsBoss,
                "The boss ruled the arena twice over: {killer} has now claimed this life again.",
                "Boss Fight, second helping: {killer} won both.");
            Epitaph("again_2", 10, c => c.number == 2,
                "Death met this one twice, and recognised the face.",
                "A second grave for the same occupant, courtesy of {killer}.",
                "Once fallen, once returned, twice fallen. {killer} did the rest.");
            Epitaph("again_3", 10, c => c.number == 3,
                "Third time unlucky. {killer} sends regards.",
                "The gravedigger has stopped charging for the plot.");
            Epitaph("again_4", 10, c => c.number >= 4,
                "At this point the grave keeps a reserved seat.",
                "The {ordinal} death. Death has stopped taking notes.");

            // ---- legends (closing line of the right page)
            Legend("legend_2", 10, c => c.number == 2,
                "Death, having met this hero once before, kept the appointment.",
                "Some warriors refuse to stay down. The arena obliged them twice.");
            Legend("legend_3", 10, c => c.number >= 3,
                "A life measured in scrolls.",
                "Death keeps a spare chair at this one's table.",
                "The Hall of the Fallen has this name on file. Several times.");

            // ---- titles earned (stored on the hero; the first one is shown on the memorial while the hero lives again)
            Title("returned", LegacyTrigger.OnResurrection, "The Returned", c => c.timesFallen >= 1);
            Title("twice_fallen", LegacyTrigger.OnDeath, "The Twice-Fallen", c => c.timesFallen >= 2);
            Title("thrice_fallen", LegacyTrigger.OnDeath, "The Thrice-Fallen", c => c.timesFallen >= 3);
            Title("revenant", LegacyTrigger.OnDeath, "The Revenant", c => c.timesFallen >= 4);
            Title("unquiet", LegacyTrigger.OnDeath, "The Unquiet", c => c.timesFallen >= 5);
            Title("slow_learner", LegacyTrigger.OnDeath, "The Slow Learner", c => c.number >= 2 && c.sameKiller);

            // ---- titles earned by ascension (quality bought with Gems; Economy.Ascension). The Legendary ones come with the expansion.
            Title("awakened", LegacyTrigger.OnAscension, "The Awakened",
                  c => c.hero != null && c.hero.ascensions != null && c.hero.ascensions.Exists(a => a.from == (int)FighterTier.Pathetic));
            Title("self_made", LegacyTrigger.OnAscension, "Self-Made",
                  c => c.hero != null && c.hero.OriginalTier == FighterTier.Pathetic && c.hero.HighestTier >= FighterTier.HighQuality);
            Title("against_all_odds", LegacyTrigger.OnAscension, "Against All Odds",
                  c => c.hero != null && c.hero.OriginalTier == FighterTier.Pathetic && c.hero.HighestTier >= FighterTier.Elite);
        }

        static void Epithet(string id, int priority, Func<LegacyContext, bool> when, params string[] lines)
        { Register(new LegacyRule { id = id, kind = LegacyKind.Epithet, priority = priority, when = when, lines = lines }); }
        static void Epitaph(string id, int priority, Func<LegacyContext, bool> when, params string[] lines)
        { Register(new LegacyRule { id = id, kind = LegacyKind.Epitaph, priority = priority, when = when, lines = lines }); }
        static void Legend(string id, int priority, Func<LegacyContext, bool> when, params string[] lines)
        { Register(new LegacyRule { id = id, kind = LegacyKind.Legend, priority = priority, when = when, lines = lines }); }
        static void Title(string id, LegacyTrigger trigger, string text, Func<LegacyContext, bool> when)
        { Register(new LegacyRule { id = id, kind = LegacyKind.Title, trigger = trigger, title = text, when = when }); }
    }
}

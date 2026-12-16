using System;
using System.Collections.Generic;

namespace Fighters
{
    public enum CodexGainKind
    {
        None,        // nothing new (the archetype is fully researched)
        Discovered,  // the name and portrait were unlocked
        Lore,        // some words of the lore text were revealed
        Modifier     // one bonus or penalty was revealed
    }

    /// <summary>What one reward gave. The game turns it into a line on the result screen.</summary>
    public sealed class CodexGain
    {
        public ArchetypeDefinition archetype;
        public CodexGainKind kind;
        public int words;                       // Lore: how many words were revealed
        public ArchetypeModifier modifier;      // Modifier: which one
        public bool fullyResearched;            // this gain finished the archetype

        public string Describe()
        {
            string n = archetype != null ? archetype.displayName : "?";
            string s;
            switch (kind)
            {
                case CodexGainKind.Discovered: return "New in the Codex: " + n;
                case CodexGainKind.Lore: s = "Codex: new lore about the " + n; break;
                case CodexGainKind.Modifier:
                    s = "Codex: " + n + " - " + ArchetypeRules.Label(modifier.kind) + " " + (modifier.points > 0 ? "+" : "") + modifier.points + " revealed";
                    break;
                default: return null;
            }
            return fullyResearched ? s + "  (fully researched!)" : s;
        }
    }

    /// <summary>
    /// The rules of discovery, and nothing else (the data is CodexProgress, the look is CodexPresenter):
    ///   met in the arena or recruited -> the name and portrait are known
    ///   a fragment while the lore is incomplete -> reveals about 1/N of the words still hidden (never one twice)
    ///   a fragment once the lore is complete -> reveals one modifier (bonus or penalty) not known yet
    ///   everything known -> fully researched, and further fragments give nothing
    /// Anything that wants to give knowledge (a victory today; items, a shop or manuscripts later) calls AwardFragment.
    /// </summary>
    public static class CodexRewards
    {
        // ------------------------------------------------------------------ unlocking
        /// <summary>The player has this archetype (as their hero). Returns true if it was new.</summary>
        public static bool Recruit(CodexProgress p, ArchetypeLibrary lib, string modelId)
        {
            var a = lib != null ? lib.Find(modelId) : null;
            if (p == null || a == null || !CharacterAvailability.ShowInCodex(a)) return false;   // a purchasable archetype joins the Codex once bought
            var k = p.GetOrCreate(a.Id);
            bool isNew = !k.discovered;
            k.discovered = true;
            return isNew;
        }

        /// <summary>A fighter of this archetype stood in the arena (opponent or teammate). Returns true if it was new.</summary>
        public static bool RecordEncounter(CodexProgress p, ArchetypeLibrary lib, string modelId)
        {
            var a = lib != null ? lib.Find(modelId) : null;
            if (p == null || a == null || !CharacterAvailability.ShowInCodex(a)) return false;
            var k = p.GetOrCreate(a.Id);
            k.encounters++;
            bool isNew = !k.discovered;
            k.discovered = true;
            return isNew;
        }

        // ------------------------------------------------------------------ rewards
        /// <summary>
        /// A battle was won. Every defeated opponent counts as a victory over its archetype and rolls for a fragment about it;
        /// winning as the hero's archetype rolls once for practical experience. Returns what was gained (possibly nothing).
        /// </summary>
        /// <param name="extraChance">Added to both fragment chances, at most 100% (Scholar of the Arena; see SkillFragmentBonus).</param>
        public static List<CodexGain> OnVictory(CodexProgress p, ArchetypeLibrary lib, string heroModelId,
                                                IList<string> defeatedModelIds, Random rng, float extraChance = 0f)
        {
            var gains = new List<CodexGain>();
            if (p == null || lib == null) return gains;
            var s = lib.codex ?? new CodexSettings();
            double chanceOnVictory = Math.Min(1.0, s.fragmentChanceOnVictory + Math.Max(0f, extraChance));
            double chanceAsHero = Math.Min(1.0, s.fragmentChanceAsHero + Math.Max(0f, extraChance));

            if (defeatedModelIds != null)
                foreach (var id in defeatedModelIds)
                {
                    var a = lib.Find(id);
                    if (a == null || !CharacterAvailability.ShowInCodex(a)) continue;
                    var k = p.GetOrCreate(a.Id);
                    k.discovered = true;
                    k.victories++;
                    if (rng.NextDouble() < chanceOnVictory) Add(gains, AwardFragment(p, a, s, rng));
                }

            var hero = lib.Find(heroModelId);
            if (hero != null && CharacterAvailability.ShowInCodex(hero))
            {
                var k = p.GetOrCreate(hero.Id);
                k.discovered = true;
                k.winsAs++;
                if (rng.NextDouble() < chanceAsHero) Add(gains, AwardFragment(p, hero, s, rng));
            }
            return gains;
        }

        /// <summary>
        /// Extra fragment chance the hero's own skills give (Scholar of the Arena: Codex Fragment Chance on a Passive skill the hero has),
        /// bigger at higher talent ranks like every other skill number. 0 when the hero has none.
        /// </summary>
        public static float SkillFragmentBonus(ArchetypeLibrary lib, FighterData hero)
        {
            var a = lib != null && hero != null ? lib.FindForFighter(hero.modelId) : null;
            if (a == null || a.skills == null) return 0f;
            float bonus = 0f;
            foreach (var entry in a.skills)
            {
                var d = entry.skill;
                if (d == null || d.codexFragmentChance <= 0f || d.trigger != SkillTrigger.Passive) continue;
                int rank = TalentRules.RankOf(hero, entry);
                if (rank <= 0 && !SkillRules.GiveEverySkillForTesting) continue;
                bonus += d.codexFragmentChance * TalentRules.RankMultiplier(Math.Max(1, rank));
            }
            return bonus;
        }

        static void Add(List<CodexGain> list, CodexGain g)
        {
            if (g != null && g.kind != CodexGainKind.None) list.Add(g);
        }

        /// <summary>Gives one knowledge fragment about an archetype. The single entry point for every source of knowledge.</summary>
        public static CodexGain AwardFragment(CodexProgress p, ArchetypeDefinition a, CodexSettings s, Random rng)
        {
            var gain = new CodexGain { archetype = a, kind = CodexGainKind.None };
            if (p == null || a == null || !CharacterAvailability.ShowInCodex(a)) return gain;   // nothing about a purchasable archetype before it is bought
            if (s == null) s = new CodexSettings();

            var k = p.GetOrCreate(a.Id);
            if (!k.discovered) { k.discovered = true; gain.kind = CodexGainKind.Discovered; }   // cannot know about what is unknown

            SyncLore(k, a);
            string[] words = CodexLore.Tokenize(a.description);

            if (!LoreComplete(k, a))
            {
                // about 1/N of what is still hidden: the last of N fragments reveals whatever is left
                int hidden = words.Length - k.words.Count;
                int fragmentsLeft = Math.Max(1, s.fragmentsForLore - k.loreFragments);
                int take = Math.Min(hidden, (hidden + fragmentsLeft - 1) / fragmentsLeft);
                var pool = new List<int>();
                for (int i = 0; i < words.Length; i++) if (!k.words.Contains(i)) pool.Add(i);
                for (int n = 0; n < take && pool.Count > 0; n++)
                {
                    int pick = rng.Next(pool.Count);
                    k.words.Add(pool[pick]);
                    pool.RemoveAt(pick);
                }
                k.loreFragments++;
                k.fragments++;
                gain.kind = CodexGainKind.Lore;
                gain.words = take;
            }
            else
            {
                var unknown = new List<ArchetypeModifier>();
                if (a.modifiers != null)
                    foreach (var m in a.modifiers)
                        if (m.points != 0 && !k.modifierKinds.Contains((int)m.kind)) unknown.Add(m);

                if (unknown.Count == 0)
                {
                    if (gain.kind != CodexGainKind.Discovered) gain.kind = CodexGainKind.None;   // fully researched already
                    return gain;
                }
                var chosen = unknown[rng.Next(unknown.Count)];
                k.modifierKinds.Add((int)chosen.kind);
                k.fragments++;
                gain.kind = CodexGainKind.Modifier;
                gain.modifier = chosen;
            }

            gain.fullyResearched = FullyResearched(k, a);
            return gain;
        }

        // ------------------------------------------------------------------ state (also used by the Book)
        public static bool LoreComplete(ArchetypeKnowledge k, ArchetypeDefinition a)
        {
            int n = CodexLore.WordCount(a.description);
            return n == 0 || (k != null && k.words.Count >= n);
        }

        public static int ModifiersTotal(ArchetypeDefinition a)
        {
            int n = 0;
            if (a.modifiers != null) foreach (var m in a.modifiers) if (m.points != 0) n++;
            return n;
        }

        public static bool ModifierKnown(ArchetypeKnowledge k, ArchetypeModifierKind kind)
        {
            return k != null && k.modifierKinds.Contains((int)kind);
        }

        public static bool FullyResearched(ArchetypeKnowledge k, ArchetypeDefinition a)
        {
            if (k == null || !k.discovered || !LoreComplete(k, a)) return false;
            if (a.modifiers != null)
                foreach (var m in a.modifiers)
                    if (m.points != 0 && !k.modifierKinds.Contains((int)m.kind)) return false;
            return true;
        }

        /// <summary>
        /// If the lore text was edited after words were revealed, the saved word numbers point at other words. Keep the amount
        /// the player has earned but pick the words again (the same ones every time, from the archetype and the text).
        /// </summary>
        public static void SyncLore(ArchetypeKnowledge k, ArchetypeDefinition a)
        {
            int hash = CodexLore.Hash(a.description);
            int count = CodexLore.WordCount(a.description);
            if (k.loreHash == hash && k.words.Count <= count) return;

            int keep = Math.Min(k.words.Count, count);
            k.words.Clear();
            if (keep > 0)
            {
                var rng = new Random(Seed(a.Id, hash));
                var pool = new List<int>();
                for (int i = 0; i < count; i++) pool.Add(i);
                for (int n = 0; n < keep; n++) { int pick = rng.Next(pool.Count); k.words.Add(pool[pick]); pool.RemoveAt(pick); }
            }
            k.loreHash = hash;
        }

        static int Seed(string id, int hash)
        {
            unchecked
            {
                uint h = 2166136261;
                foreach (char c in id ?? "") { h ^= c; h *= 16777619; }
                h ^= (uint)hash; h *= 16777619;
                return (int)(h & 0x7fffffff);
            }
        }
    }
}

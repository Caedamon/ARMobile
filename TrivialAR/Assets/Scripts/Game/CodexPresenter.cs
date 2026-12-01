using System.Collections.Generic;
using System.Text;
using Fighters;
using UnityEngine;

namespace Game
{
    public enum CodexRowState { Hidden, Good, Bad }

    public struct CodexRow
    {
        public string label;
        public string value;
        public CodexRowState state;
        public ProfileTone tone;            // only for character profiles
    }

    /// <summary>Everything a Codex spread shows, already decided. CodexSpreadView only draws this; it knows no rules.</summary>
    public sealed class CodexPageModel
    {
        public bool discovered;
        public string title;
        public string classLabel;
        public string lore;                 // rich text: unrevealed words are hidden behind bars
        public string loreProgress;         // "Lore fragments 2 / 4" or "Lore complete"
        public bool modifiersLocked;        // the lore is not complete yet
        public List<CodexRow> rows = new List<CodexRow>();
        public bool fullyResearched;
        public int encounters;
        public int victories;

        // character entries (Murray)
        public bool isCharacter;
        public string hint;                 // the line on the undiscovered left page (null = the usual one)
        public string footerLeft, footerRight;
        public string weaknessLabel, weakness;
    }

    /// <summary>Turns an archetype (the data) plus what the player knows (the progress) into a CodexPageModel (what the Book shows).</summary>
    public static class CodexPresenter
    {
        const string Bar = "3B2A1A";   // the colour of the bars over hidden words: the same as the ink of the page, so the text under them cannot be read

        public static CodexPageModel Build(ArchetypeDefinition a, ArchetypeKnowledge k, CodexSettings settings)
        {
            var m = new CodexPageModel();
            if (settings == null) settings = new CodexSettings();
            if (a != null && a.isCharacter) return BuildCharacter(a);
            m.discovered = k != null && k.discovered;

            if (!m.discovered)
            {
                m.title = "???";
                m.classLabel = "Undiscovered";
                m.lore = "Nothing is known about this fighter yet.\n\nMeet one in the arena, or recruit one, to learn its name.";
                m.loreProgress = "";
                return m;
            }

            CodexRewards.SyncLore(k, a);
            m.title = a.displayName;
            m.classLabel = ArchetypeRules.ClassLabel(a.classification);
            m.encounters = k.encounters;
            m.victories = k.victories;

            bool loreDone = CodexRewards.LoreComplete(k, a);
            m.lore = LoreMarkup(a.description, k);
            m.fullyResearched = CodexRewards.FullyResearched(k, a);
            m.loreProgress = loreDone ? "Lore complete" : "Lore fragments  " + k.loreFragments + " / " + Mathf.Max(1, settings.fragmentsForLore);
            m.modifiersLocked = !loreDone;

            if (loreDone && a.modifiers != null)
            {
                foreach (var mod in a.modifiers)
                {
                    if (mod.points == 0) continue;
                    var row = new CodexRow();
                    if (CodexRewards.ModifierKnown(k, mod.kind))
                    {
                        row.label = ArchetypeRules.Label(mod.kind);
                        row.value = mod.points > 0 ? "+" + mod.points : mod.points.ToString();
                        row.state = mod.points > 0 ? CodexRowState.Good : CodexRowState.Bad;
                    }
                    else
                    {
                        row.label = "???";
                        row.value = "?";
                        row.state = CodexRowState.Hidden;
                    }
                    m.rows.Add(row);
                }
            }
            return m;
        }

        // A story character: known from a counter (or from the start), the whole lore shown, a profile table, a weakness.
        static CodexPageModel BuildCharacter(ArchetypeDefinition a)
        {
            var m = new CodexPageModel { isCharacter = true };
            int count = !string.IsNullOrEmpty(a.unlockCounterKey) ? PlayerPrefs.GetInt(a.unlockCounterKey, 0) : 1;
            m.discovered = count > 0;
            m.hint = string.IsNullOrEmpty(a.undiscoveredHint) ? null : a.undiscoveredHint;

            if (!m.discovered)
            {
                m.title = "???";
                m.classLabel = "Undiscovered";
                m.lore = "Nothing is known about this person yet.";
                m.loreProgress = "";
                return m;
            }

            m.title = a.displayName;
            m.classLabel = !string.IsNullOrEmpty(a.classLabel) ? a.classLabel : ArchetypeRules.ClassLabel(a.classification);
            m.lore = Escape(a.description ?? "");
            m.loreProgress = "";
            m.fullyResearched = false;
            m.modifiersLocked = false;
            if (a.profile != null)
                foreach (var p in a.profile)
                {
                    if (string.IsNullOrEmpty(p.label)) continue;
                    m.rows.Add(new CodexRow
                    {
                        label = p.label,
                        value = p.value,
                        state = p.tone == ProfileTone.Good ? CodexRowState.Good : (p.tone == ProfileTone.Bad ? CodexRowState.Bad : CodexRowState.Hidden),
                        tone = p.tone
                    });
                }
            m.weaknessLabel = a.weaknessLabel;
            m.weakness = a.weakness;
            m.footerLeft = string.IsNullOrEmpty(a.footerLeft) ? null : a.footerLeft.Replace("{count}", count.ToString());
            m.footerRight = string.IsNullOrEmpty(a.footerRight) ? null : a.footerRight;
            return m;
        }

        /// <summary>The lore with every word that is not revealed hidden behind a bar of the same length (letters only: the punctuation stays).</summary>
        public static string LoreMarkup(string description, ArchetypeKnowledge k)
        {
            var words = CodexLore.Tokenize(description);
            var shown = new HashSet<int>();
            if (k != null && k.words != null) foreach (int i in k.words) shown.Add(i);

            var sb = new StringBuilder();
            for (int i = 0; i < words.Length; i++)
            {
                if (i > 0) sb.Append(' ');
                string w = words[i];
                int start, length;
                if (shown.Contains(i) || !CodexLore.Core(w, out start, out length))
                {
                    sb.Append(Escape(w));
                    continue;
                }
                // the hidden letters are replaced by a filler, so the real word is not in the picture at all
                int fill = Mathf.Clamp(length, 2, 14);
                sb.Append(Escape(w.Substring(0, start)));
                sb.Append("<mark=#").Append(Bar).Append("FF><color=#").Append(Bar).Append(">").Append(new string('x', fill)).Append("</color></mark>");
                sb.Append(Escape(w.Substring(start + length)));
            }
            return sb.ToString();
        }

        static string Escape(string s)
        {
            return s.Replace("<", "‹").Replace(">", "›");   // a stray < in the lore must not be read as a tag
        }
    }
}

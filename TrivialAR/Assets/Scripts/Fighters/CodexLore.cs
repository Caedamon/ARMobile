using System.Collections.Generic;

namespace Fighters
{
    /// <summary>The lore text as numbered words. Shared by the rewards (which words to reveal) and the Book (how to show them).</summary>
    public static class CodexLore
    {
        /// <summary>Splits the text into words (anything between spaces and line breaks). Punctuation stays with its word.</summary>
        public static string[] Tokenize(string text)
        {
            if (string.IsNullOrEmpty(text)) return new string[0];
            return text.Split(new[] { ' ', '\n', '\r', '\t' }, System.StringSplitOptions.RemoveEmptyEntries);
        }

        /// <summary>A fingerprint of the words, to notice when the lore text was edited after the player revealed some of it.</summary>
        public static int Hash(string text)
        {
            unchecked
            {
                uint h = 2166136261;
                foreach (var w in Tokenize(text))
                {
                    for (int i = 0; i < w.Length; i++) { h ^= w[i]; h *= 16777619; }
                    h ^= 32; h *= 16777619;
                }
                return (int)(h & 0x7fffffff);
            }
        }

        public static int WordCount(string text) { return Tokenize(text).Length; }

        /// <summary>The part of a word that can be hidden: from its first letter or digit to its last. Returns false for a word with none.</summary>
        public static bool Core(string word, out int start, out int length)
        {
            start = 0; length = 0;
            int first = -1, last = -1;
            for (int i = 0; i < word.Length; i++)
                if (char.IsLetterOrDigit(word[i])) { if (first < 0) first = i; last = i; }
            if (first < 0) return false;
            start = first; length = last - first + 1;
            return true;
        }
    }
}

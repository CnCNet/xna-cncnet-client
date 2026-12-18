#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace ClientCore
{
    /// <summary>
    /// Completes nicknames in a chat input line, mIRC-style: the first completion
    /// replaces the word before the cursor with the first matching nickname, and
    /// each following completion on the unchanged text cycles to the next match.
    /// </summary>
    public class NicknameCompleter
    {
        private List<string> matches = new List<string>();
        private int matchIndex;
        private int wordStart;
        private bool atLineStart;
        private string lastText = string.Empty;
        private int lastCursor = -1;

        /// <summary>
        /// Forgets the current completion cycle, so the next completion starts a new one.
        /// </summary>
        public void Reset() => lastCursor = -1;

        /// <summary>
        /// Completes the nickname before the cursor.
        /// </summary>
        /// <param name="text">The input text.</param>
        /// <param name="cursor">The cursor position in the text.</param>
        /// <param name="nicknames">The nicknames that can be completed.</param>
        /// <param name="newText">The text with the nickname completed.</param>
        /// <param name="newCursor">The cursor position after the completed nickname.</param>
        /// <returns>True if a nickname was completed, otherwise false.</returns>
        public bool TryComplete(string text, int cursor, IEnumerable<string> nicknames, out string newText, out int newCursor)
        {
            newText = text;
            newCursor = cursor;

            bool continuesCycle = matches.Count > 0 && cursor == lastCursor && text == lastText;

            if (continuesCycle)
            {
                matchIndex = (matchIndex + 1) % matches.Count;
            }
            else if (!StartCycle(text, cursor, nicknames))
            {
                Reset();
                return false;
            }

            string suffix = atLineStart ? ": " : " ";
            newText = text.Substring(0, wordStart) + matches[matchIndex] + suffix + text.Substring(cursor);
            newCursor = wordStart + matches[matchIndex].Length + suffix.Length;

            lastText = newText;
            lastCursor = newCursor;

            return true;
        }

        private bool StartCycle(string text, int cursor, IEnumerable<string> nicknames)
        {
            if (cursor < 0 || cursor > text.Length)
                return false;

            int start = cursor;
            while (start > 0 && !char.IsWhiteSpace(text[start - 1]))
                start--;

            bool hasAtSign = start < cursor && text[start] == '@';
            if (hasAtSign)
                start++;

            string prefix = text.Substring(start, cursor - start);

            // Without an @, require at least one character so Tab on an empty word does nothing
            if (prefix.Length == 0 && !hasAtSign)
                return false;

            matches = nicknames
                .Where(n => !string.IsNullOrEmpty(n) && n.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (matches.Count == 0)
                return false;

            matchIndex = 0;
            wordStart = start;
            atLineStart = !hasAtSign && string.IsNullOrWhiteSpace(text.Substring(0, start));

            return true;
        }
    }
}

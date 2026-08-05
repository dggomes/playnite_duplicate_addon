using System;
using System.Collections.Generic;
using System.Linq;
using LibraryEntryDuplicator.Models;

namespace LibraryEntryDuplicator.Services
{
    /// <summary>
    /// Turns a pasted block of text into the list of names to create.
    /// </summary>
    /// <remarks>
    /// Pure logic, deliberately free of any Playnite dependency so it stays unit-testable
    /// off-Windows.
    /// </remarks>
    public static class BulkNameParser
    {
        /// <summary>
        /// Splits pasted text into candidate names.
        /// </summary>
        /// <remarks>
        /// Lines win when there are any, and commas inside a line are left alone — plenty of
        /// real titles contain one ("Papers, Please"), so splitting a multi-line paste on
        /// commas would quietly mangle them. Only a single-line paste, where lines can't be the
        /// intended separator, falls back to commas.
        /// </remarks>
        public static string[] SplitEntries(string input)
        {
            if (string.IsNullOrEmpty(input))
            {
                return new string[0];
            }

            var lines = input.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);

            var hasMultipleLines = lines.Count(l => !string.IsNullOrWhiteSpace(l)) > 1;
            if (hasMultipleLines)
            {
                return lines;
            }

            return lines.Length == 1 && lines[0].Contains(",")
                ? lines[0].Split(',')
                : lines;
        }

        /// <summary>
        /// Parses one name per line, or one per comma for a single-line paste.
        /// </summary>
        /// <param name="input">Raw text from the bulk dialog.</param>
        /// <param name="existingNames">
        /// Names already in the library, used to flag rows. Matching is case-insensitive.
        /// May be null.
        /// </param>
        /// <remarks>
        /// Blank lines and <c>#</c> comments are skipped. Whitespace is trimmed, but
        /// punctuation is preserved untouched — metadata providers match official titles far
        /// better with it ("Halo 3: ODST" beats "Halo 3 ODST").
        /// </remarks>
        public static ParseResult Parse(string input, IEnumerable<string> existingNames)
        {
            var result = new ParseResult();
            if (string.IsNullOrEmpty(input))
            {
                return result;
            }

            var existing = new HashSet<string>(
                existingNames ?? Enumerable.Empty<string>(),
                StringComparer.OrdinalIgnoreCase);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var lines = SplitEntries(input);
            for (var i = 0; i < lines.Length; i++)
            {
                var trimmed = lines[i].Trim();
                if (trimmed.Length == 0 || trimmed.StartsWith("#", StringComparison.Ordinal))
                {
                    result.SkippedLines++;
                    continue;
                }

                var parsed = new ParsedName
                {
                    Name = trimmed,
                    LineNumber = i + 1,
                    IsDuplicateInInput = !seen.Add(trimmed),
                    ExistsInLibrary = existing.Contains(trimmed)
                };

                if (parsed.IsDuplicateInInput)
                {
                    result.DuplicateInInputCount++;
                }

                if (parsed.ExistsInLibrary)
                {
                    result.ExistingInLibraryCount++;
                }

                result.Names.Add(parsed);
            }

            return result;
        }
    }
}

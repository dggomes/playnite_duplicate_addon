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
        /// Parses one name per line.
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

            var lines = input.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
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

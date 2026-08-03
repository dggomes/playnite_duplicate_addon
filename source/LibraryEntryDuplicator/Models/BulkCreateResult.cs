using System;
using System.Collections.Generic;

namespace LibraryEntryDuplicator.Models
{
    /// <summary>
    /// One entry to create: a name, and optionally the Remote Play badge it should carry.
    /// </summary>
    /// <remarks>
    /// Platform is per entry rather than per run because a single batch legitimately mixes
    /// them — an Xbox Cloud Gaming set and a PS Remote Play set are often built in the same
    /// sitting. Recording it here means it's known before any cover exists, so badging can
    /// pick it up later without asking again.
    /// </remarks>
    public class DuplicateEntry
    {
        public string Name { get; set; }

        public RemotePlayPlatform Platform { get; set; }

        public DuplicateEntry()
        {
        }

        public DuplicateEntry(string name, RemotePlayPlatform platform = RemotePlayPlatform.None)
        {
            Name = name;
            Platform = platform;
        }
    }

    /// <summary>
    /// One row of parsed bulk input.
    /// </summary>
    public class ParsedName
    {
        /// <summary>The name as it will be given to the created game.</summary>
        public string Name { get; set; }

        /// <summary>1-based line number in the user's input, for error reporting.</summary>
        public int LineNumber { get; set; }

        /// <summary>True when an earlier row in the same input already used this name.</summary>
        public bool IsDuplicateInInput { get; set; }

        /// <summary>True when a game with this name already exists in the library.</summary>
        public bool ExistsInLibrary { get; set; }
    }

    /// <summary>
    /// Outcome of parsing a block of bulk input.
    /// </summary>
    public class ParseResult
    {
        public List<ParsedName> Names { get; set; } = new List<ParsedName>();

        /// <summary>Lines that were blank or comment-only.</summary>
        public int SkippedLines { get; set; }

        public int DuplicateInInputCount { get; set; }

        public int ExistingInLibraryCount { get; set; }
    }

    /// <summary>
    /// A row that failed during creation. One failure does not abort the run.
    /// </summary>
    public class CreateFailure
    {
        public string Name { get; set; }
        public string Reason { get; set; }
    }

    /// <summary>
    /// Outcome of a create run, single or bulk.
    /// </summary>
    public class BulkCreateResult
    {
        /// <summary>Ids of the games actually added to the database. Drives Undo.</summary>
        public List<Guid> CreatedIds { get; set; } = new List<Guid>();

        public List<string> CreatedNames { get; set; } = new List<string>();

        public List<CreateFailure> Failures { get; set; } = new List<CreateFailure>();

        public int SkippedLines { get; set; }

        public int ExistingInLibraryCount { get; set; }

        public bool Canceled { get; set; }

        public int CreatedCount
        {
            get { return CreatedIds.Count; }
        }
    }
}

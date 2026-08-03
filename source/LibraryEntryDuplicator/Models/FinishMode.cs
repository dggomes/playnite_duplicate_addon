namespace LibraryEntryDuplicator.Models
{
    /// <summary>
    /// How metadata should be matched when finishing entries.
    /// </summary>
    /// <remarks>
    /// Shared by the create dialog, the duplicate loop and the standalone finish command, so
    /// the same choices are available wherever entries get made — picking matches by hand
    /// shouldn't require creating first and running a second command afterwards.
    /// </remarks>
    public enum FinishMode
    {
        /// <summary>
        /// Open Playnite's game editor per entry, where Download Metadata offers a real search
        /// with a list of results. The most accurate, and the default for that reason.
        /// </summary>
        PickMatches = 0,

        /// <summary>Match on the entry's own name, filling only what's empty.</summary>
        Automatic = 1,

        /// <summary>
        /// Match on the entry's own name and replace what's already there, so a stale cover or
        /// description can be refreshed.
        /// </summary>
        Refresh = 2,

        /// <summary>Don't download metadata at all.</summary>
        Skip = 3
    }
}

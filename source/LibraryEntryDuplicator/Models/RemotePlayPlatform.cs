namespace LibraryEntryDuplicator.Models
{
    /// <summary>
    /// Which Remote Play badge a created entry should carry.
    /// </summary>
    public enum RemotePlayPlatform
    {
        /// <summary>No badge. Cover post-processing skips the entry.</summary>
        None = 0,
        Xbox = 1,
        PlayStation = 2
    }

    /// <summary>
    /// What to do when a cover isn't the reference 810x1080 canvas.
    /// </summary>
    public enum BadgeFitPolicy
    {
        /// <summary>
        /// Only process the exact reference canvas; report anything else as skipped.
        /// The default — it never guesses at an unfamiliar image.
        /// </summary>
        Strict = 0,

        /// <summary>
        /// Scale the badge and its margins uniformly by the cover's width relative to the
        /// reference. Aspect ratio is preserved and the badge stays anchored bottom-right.
        /// </summary>
        Proportional = 1
    }
}

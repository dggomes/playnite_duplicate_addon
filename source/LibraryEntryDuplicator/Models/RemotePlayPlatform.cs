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
        PlayStation = 2,
        GeForceNow = 3,
        AmazonLuna = 4
    }

    /// <summary>
    /// Display names for <see cref="RemotePlayPlatform"/>, since the enum members can't carry
    /// the spacing the services actually use.
    /// </summary>
    public static class RemotePlayPlatforms
    {
        /// <summary>Every badge-able platform, in the order they're offered.</summary>
        public static readonly RemotePlayPlatform[] All =
        {
            RemotePlayPlatform.Xbox,
            RemotePlayPlatform.PlayStation,
            RemotePlayPlatform.GeForceNow,
            RemotePlayPlatform.AmazonLuna
        };

        /// <summary>
        /// The badge file shipped in Resources for a platform, or null if it has none.
        /// </summary>
        /// <remarks>
        /// Lives here beside <see cref="All"/> and <see cref="DisplayName"/> so adding a
        /// service means touching one file — and so the mapping is reachable from tests
        /// without dragging in the Playnite-runtime asset provider.
        /// </remarks>
        public static string BadgeFileName(RemotePlayPlatform platform)
        {
            switch (platform)
            {
                case RemotePlayPlatform.Xbox: return "XB_RemotePlay.png";
                case RemotePlayPlatform.PlayStation: return "PS_RemotePlay.png";
                case RemotePlayPlatform.GeForceNow: return "GFN_RemotePlay.png";
                case RemotePlayPlatform.AmazonLuna: return "LUNA_RemotePlay.png";
                default: return null;
            }
        }

        public static string DisplayName(RemotePlayPlatform platform)
        {
            switch (platform)
            {
                case RemotePlayPlatform.Xbox: return "Xbox";
                case RemotePlayPlatform.PlayStation: return "PlayStation";
                case RemotePlayPlatform.GeForceNow: return "GeForce NOW";
                case RemotePlayPlatform.AmazonLuna: return "Amazon Luna";
                default: return "No badge";
            }
        }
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

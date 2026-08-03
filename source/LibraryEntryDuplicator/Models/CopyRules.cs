using System;

namespace LibraryEntryDuplicator.Models
{
    /// <summary>
    /// How a clone should treat the template's artwork.
    /// </summary>
    public enum MediaMode
    {
        /// <summary>Give the clone its own physical copy of the template's images.</summary>
        Reuse = 0,

        /// <summary>Leave the clone with no artwork, ready for a metadata download.</summary>
        Clear = 1,

        /// <summary>Copy the icon only; clear cover and background.</summary>
        IconOnly = 2
    }

    /// <summary>
    /// Which field groups a clone inherits from its template.
    /// </summary>
    /// <remarks>
    /// Deliberately an allow-list. <see cref="Playnite.SDK.Models.Game.GetCopy"/> carries
    /// everything — including identity, provider ownership and play history — so anything not
    /// explicitly kept here gets cleared by <see cref="Services.GameCloneService"/>.
    /// </remarks>
    public class CopyRules
    {
        /// <summary>Launch actions. The core of the remote-play use case.</summary>
        public bool CopyLaunchActions { get; set; }

        /// <summary>InstallDirectory, IsInstalled, OverrideInstallState.</summary>
        public bool CopyLaunchContext { get; set; }

        /// <summary>Pre/post/game-started scripts and their global flags.</summary>
        public bool CopyScripts { get; set; }

        /// <summary>Links.</summary>
        public bool CopyLinks { get; set; }

        /// <summary>SourceId, PlatformIds, CategoryIds, TagIds — the library grouping fields.</summary>
        public bool CopyOrganization { get; set; }

        /// <summary>SortingName.</summary>
        public bool CopySortingName { get; set; }

        /// <summary>Description.</summary>
        public bool CopyDescription { get; set; }

        /// <summary>Genres, features, series, developers, publishers.</summary>
        public bool CopyTitleProperties { get; set; }

        /// <summary>Age ratings, regions, release date, critic/community/user scores.</summary>
        public bool CopyReleaseInfo { get; set; }

        /// <summary>Favorite, hidden, completion status.</summary>
        public bool CopyUserState { get; set; }

        /// <summary>Notes and manual.</summary>
        public bool CopyNotes { get; set; }

        /// <summary>ROMs and emulator association.</summary>
        public bool CopyRoms { get; set; }

        /// <summary>What to do with cover, background and icon.</summary>
        public MediaMode Media { get; set; }

        /// <summary>Tag to add to every clone. Null or empty adds nothing.</summary>
        public string AddTag { get; set; }

        /// <summary>Source to set on every clone, overriding the template's. Null or empty keeps the template's.</summary>
        public string OverrideSource { get; set; }

        /// <summary>Platform to set on every clone, replacing the template's. Null or empty keeps the template's.</summary>
        public string OverridePlatform { get; set; }

        /// <summary>
        /// Which Remote Play badge created entries should eventually carry. Recorded at
        /// creation time and read back later by cover badging, once metadata has supplied a
        /// cover to composite onto.
        /// </summary>
        public RemotePlayPlatform RemotePlayPlatform { get; set; }

        /// <summary>
        /// Defaults for duplicating a single game: an exact copy apart from identity and
        /// play history. The user usually wants a variant of the same game.
        /// </summary>
        public static CopyRules ExactCopyDefaults()
        {
            return new CopyRules
            {
                CopyLaunchActions = true,
                CopyLaunchContext = true,
                CopyScripts = true,
                CopyLinks = true,
                CopyOrganization = true,
                CopySortingName = false,
                CopyDescription = true,
                CopyTitleProperties = true,
                CopyReleaseInfo = true,
                CopyUserState = false,
                CopyNotes = true,
                CopyRoms = false,
                Media = MediaMode.Reuse
            };
        }

        /// <summary>
        /// Defaults for copies that are meant to become <em>different</em> games: keep what
        /// makes the entry launchable and grouped, drop everything title-specific so a
        /// metadata download can fill it in per entry.
        /// </summary>
        /// <remarks>
        /// This is the preset behind bulk creation and behind renamed copies. It's the
        /// general shape of "one launch configuration, many titles" — cloud-gaming entries
        /// sharing a browser command, emulator entries sharing a profile, launcher shortcuts
        /// sharing an executable.
        /// </remarks>
        public static CopyRules DistinctEntryDefaults()
        {
            return new CopyRules
            {
                // Only what makes the copy launchable. Everything else belongs to the
                // template's own title, not to the games being created from it — including
                // links, scripts and library grouping, which in practice describe the
                // template rather than the entries. A metadata download fills the rest in
                // per entry; anything genuinely wanted from the template can be ticked back
                // on in the create dialog.
                CopyLaunchActions = true,
                CopyLaunchContext = true,
                CopyScripts = false,
                CopyLinks = false,
                CopyOrganization = false,
                CopySortingName = false,
                CopyDescription = false,
                CopyTitleProperties = false,
                CopyReleaseInfo = false,
                CopyUserState = false,
                CopyNotes = false,
                CopyRoms = false,
                Media = MediaMode.Clear
            };
        }

        public CopyRules Clone()
        {
            return (CopyRules)MemberwiseClone();
        }
    }
}

using System;
using LibraryEntryDuplicator.Models;

namespace LibraryEntryDuplicator.Services
{
    /// <summary>
    /// Image decode/encode. The only platform-bound part of cover badging.
    /// </summary>
    public interface IImageCodec
    {
        /// <summary>Decodes an image to a straight-alpha BGRA buffer.</summary>
        RawImage Decode(string path);

        /// <summary>
        /// Decodes and resamples to an exact size. Resampling is delegated here so the
        /// compositor never has to scale — it only ever blends buffers of matching size.
        /// </summary>
        RawImage DecodeScaled(string path, int width, int height);

        /// <summary>Writes a flattened JPEG. Alpha is composited against opaque black.</summary>
        void EncodeJpeg(RawImage image, string path, int quality);
    }

    /// <summary>
    /// The Playnite database operations cover badging needs, narrowed to what's testable.
    /// </summary>
    public interface ICoverMediaGateway
    {
        /// <summary>Resolves a database-relative media path to an absolute one.</summary>
        string GetFullPath(string databasePath);

        /// <summary>Copies a file into the given game's own media folder.</summary>
        string AddFile(string sourcePath, Guid gameId);

        /// <summary>Points the game at a new cover and persists it.</summary>
        void SetCover(Guid gameId, string coverDatabasePath);
    }

    /// <summary>
    /// Where the badge PNGs live.
    /// </summary>
    public interface IBadgeAssetProvider
    {
        /// <summary>Absolute path to the badge for a platform, or null if there isn't one.</summary>
        string GetBadgePath(RemotePlayPlatform platform);
    }

    /// <summary>
    /// What the add-on remembers about a game it has badged.
    /// </summary>
    public class BadgeRecord
    {
        public Guid GameId { get; set; }

        public RemotePlayPlatform Platform { get; set; }

        /// <summary>
        /// Absolute path to the pristine, unbadged cover kept in plugin user data.
        /// </summary>
        /// <remarks>
        /// Load-bearing for two reasons. Playnite physically deletes the previous cover file
        /// when a game's CoverImage changes, so without this copy the original is gone the
        /// moment we badge. And regenerating has to composite from the clean original —
        /// re-badging an already-badged cover would stack a second badge on top of the first.
        /// </remarks>
        public string OriginalCoverFile { get; set; }

        /// <summary>The database path of the badged cover this add-on produced.</summary>
        public string BadgedCoverDatabasePath { get; set; }
    }

    /// <summary>
    /// Persists per-game badge state: the chosen platform, and what has already been done.
    /// </summary>
    public interface IBadgeLedger
    {
        BadgeRecord Get(Guid gameId);

        void Save(BadgeRecord record);

        void Remove(Guid gameId);

        /// <summary>Records the platform a created entry was made for, before any cover exists.</summary>
        void SetPlatform(Guid gameId, RemotePlayPlatform platform);
    }

    public enum BadgeStatus
    {
        Badged = 0,
        SkippedNoPlatform = 1,
        SkippedNoCover = 2,
        SkippedAlreadyBadged = 3,
        SkippedIneligibleCover = 4,
        Failed = 5
    }

    public class BadgeOutcome
    {
        public Guid GameId { get; set; }
        public string GameName { get; set; }
        public BadgeStatus Status { get; set; }
        public string Detail { get; set; }

        public bool IsSuccess => Status == BadgeStatus.Badged;
    }
}

using System;
using System.Collections.Generic;
using Playnite.SDK.Models;
using Playnite.SDK.Plugins;

namespace LibraryEntryDuplicator.Services
{
    /// <summary>
    /// Which library collection a set of <see cref="MetadataProperty"/> values resolves into.
    /// </summary>
    public enum MetadataCollection
    {
        Genres,
        Developers,
        Publishers,
        Features,
        Tags,
        AgeRatings,
        Series,
        Regions
    }

    /// <summary>
    /// One installed metadata provider, wrapped so the download logic can be tested without a
    /// Playnite host.
    /// </summary>
    public interface IMetadataProviderSource
    {
        /// <summary>Display name, used in logs and the result summary.</summary>
        string Name { get; }

        /// <summary>
        /// Opens a provider for one game. The caller disposes it.
        /// Returns null when this source can't handle the game.
        /// </summary>
        /// <remarks>
        /// Always requests a background (non-interactive) match. The SDK also allows an
        /// interactive mode where the provider shows its own modal picker, but Playnite's own
        /// bulk downloader never uses it, and driving it from a plugin locked up the UI. See
        /// docs/sdk-notes.md.
        /// </remarks>
        OnDemandMetadataProvider CreateProvider(Game game);
    }

    /// <summary>
    /// The database operations metadata application needs.
    /// </summary>
    public interface IMetadataGateway
    {
        /// <summary>
        /// Stores a downloaded image as media owned by the game and returns its database path,
        /// or null if it couldn't be stored.
        /// </summary>
        string SaveImage(MetadataFile file, Guid gameId);

        /// <summary>
        /// Resolves metadata properties into library object IDs, creating any that don't exist.
        /// </summary>
        List<Guid> Resolve(MetadataCollection collection, IEnumerable<MetadataProperty> properties);

        /// <summary>Persists the game.</summary>
        void UpdateGame(Game game);
    }

    public enum MetadataStatus
    {
        /// <summary>At least one field was filled in.</summary>
        Updated = 0,

        /// <summary>Providers ran but returned nothing usable.</summary>
        NothingFound = 1,

        /// <summary>The game already had everything this add-on fills.</summary>
        AlreadyComplete = 2,

        /// <summary>No metadata plugins are installed and enabled.</summary>
        NoProviders = 3,

        Failed = 4
    }

    /// <summary>
    /// What the automatic post-creation steps did, for the result summary.
    /// </summary>
    public class PostCreationSummary
    {
        public List<MetadataOutcome> Metadata { get; set; } = new List<MetadataOutcome>();

        public List<BadgeOutcome> Badges { get; set; } = new List<BadgeOutcome>();

        public bool Canceled { get; set; }

        public bool RanAnything => Metadata.Count > 0 || Badges.Count > 0;
    }

    public class MetadataOutcome
    {
        public Guid GameId { get; set; }
        public string GameName { get; set; }
        public MetadataStatus Status { get; set; }

        /// <summary>Fields that were actually filled in.</summary>
        public List<MetadataField> FieldsSet { get; set; } = new List<MetadataField>();

        /// <summary>Which provider supplied the data, when one did.</summary>
        public string Source { get; set; }

        public string Detail { get; set; }

        public bool IsSuccess => Status == MetadataStatus.Updated;
    }
}

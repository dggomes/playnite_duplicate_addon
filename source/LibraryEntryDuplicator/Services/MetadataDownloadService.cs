using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Playnite.SDK.Models;
using Playnite.SDK.Plugins;

namespace LibraryEntryDuplicator.Services
{
    /// <summary>
    /// Fills in a game's metadata by driving the user's own installed metadata plugins.
    /// </summary>
    /// <remarks>
    /// Playnite exposes no single call equivalent to <c>Library &gt; Download metadata...</c>,
    /// but it does expose the pieces that dialog is built on: <see cref="MetadataPlugin"/>
    /// instances via <c>PlayniteApi.Addons.Plugins</c>, and
    /// <see cref="OnDemandMetadataProvider"/> per game. This drives those directly, so it uses
    /// whatever providers the user has configured — IGDB or otherwise — with no second client
    /// and no API key of its own.
    ///
    /// Sources are tried in installation order, and only fields that are still empty get
    /// filled. That makes it safe to run over an entry the user has already curated, and it
    /// means a later provider can supply what an earlier one lacked.
    /// </remarks>
    public class MetadataDownloadService
    {
        private readonly IReadOnlyList<IMetadataProviderSource> sources;
        private readonly IMetadataGateway gateway;

        public MetadataDownloadService(IEnumerable<IMetadataProviderSource> sources, IMetadataGateway gateway)
        {
            this.sources = (sources ?? Enumerable.Empty<IMetadataProviderSource>()).ToList();
            this.gateway = gateway;
        }

        /// <summary>
        /// Fills in a game's missing metadata.
        /// </summary>
        /// <param name="searchName">
        /// Search under a different title than the game's own, without renaming the game.
        /// </param>
        /// <param name="refreshAll">
        /// Ask for every supported field rather than only the empty ones, replacing what's
        /// already there. Providers still only overwrite a field when they actually return a
        /// value for it.
        /// </param>
        public MetadataOutcome Download(
            Game game,
            CancellationToken cancelToken,
            string searchName = null,
            bool refreshAll = false)
        {
            if (game == null)
            {
                throw new ArgumentNullException(nameof(game));
            }

            var outcome = new MetadataOutcome { GameId = game.Id, GameName = game.Name };

            if (sources.Count == 0)
            {
                outcome.Status = MetadataStatus.NoProviders;
                outcome.Detail = "no metadata extensions are installed and enabled";
                return outcome;
            }

            var wanted = refreshAll ? AllFields() : MissingFields(game);
            if (wanted.Count == 0)
            {
                outcome.Status = MetadataStatus.AlreadyComplete;
                return outcome;
            }

            // Mutate a detached copy, never the instance the database handed out. That
            // instance is the one Playnite's UI is data-bound to, and writing to it from a
            // background thread raises PropertyChanged across threads — which corrupts the
            // library view's ListCollectionView and crashes on the next click. Playnite's own
            // downloader clones for exactly this reason.
            var target = game.GetCopy();

            try
            {
                // Providers only read Name, release year and library ids off the request, so a
                // proxy lets the user search under a corrected title while the results still
                // land on the real game — and it can't be mutated by a misbehaving provider.
                var requestGame = target;
                if (!string.IsNullOrWhiteSpace(searchName) &&
                    !string.Equals(searchName.Trim(), game.Name, StringComparison.Ordinal))
                {
                    requestGame = game.GetCopy();
                    requestGame.Name = searchName.Trim();
                }

                foreach (var source in sources)
                {
                    if (cancelToken.IsCancellationRequested || wanted.Count == 0)
                    {
                        break;
                    }

                    var filled = PullFrom(source, target, requestGame, wanted, cancelToken);
                    if (filled.Count > 0)
                    {
                        outcome.FieldsSet.AddRange(filled);
                        outcome.Source = outcome.Source == null
                            ? source.Name
                            : outcome.Source + ", " + source.Name;
                        wanted.ExceptWith(filled);
                    }
                }

                if (outcome.FieldsSet.Count == 0)
                {
                    outcome.Status = MetadataStatus.NothingFound;
                    return outcome;
                }

                gateway.UpdateGame(target);
                outcome.Status = MetadataStatus.Updated;
                return outcome;
            }
            catch (Exception ex)
            {
                outcome.Status = MetadataStatus.Failed;
                outcome.Detail = ex.Message;
                return outcome;
            }
        }

        /// <summary>
        /// Pulls whatever one source can supply of the still-missing fields.
        /// </summary>
        private List<MetadataField> PullFrom(
            IMetadataProviderSource source,
            Game game,
            Game requestGame,
            HashSet<MetadataField> wanted,
            CancellationToken cancelToken)
        {
            var filled = new List<MetadataField>();

            OnDemandMetadataProvider provider = null;
            try
            {
                provider = source.CreateProvider(requestGame);
                if (provider == null)
                {
                    return filled;
                }

                var available = provider.AvailableFields;
                if (available == null || available.Count == 0)
                {
                    return filled;
                }

                // GetMetadataFieldArgs.CancelToken is read-only, so cancellation is honoured
                // by the loop below rather than propagated into the provider.
                var args = new GetMetadataFieldArgs();

                foreach (var field in wanted.ToList())
                {
                    if (cancelToken.IsCancellationRequested)
                    {
                        break;
                    }

                    if (!available.Contains(field))
                    {
                        continue;
                    }

                    // One provider misbehaving on one field shouldn't cost us the others.
                    try
                    {
                        if (Apply(game, field, provider, args))
                        {
                            filled.Add(field);
                        }
                    }
                    catch (Exception)
                    {
                        // Swallowed deliberately: treated as "this source didn't have it",
                        // leaving the field for the next source to try.
                    }
                }
            }
            finally
            {
                provider?.Dispose();
            }

            return filled;
        }

        /// <summary>
        /// Reads one field from the provider and writes it to the game.
        /// Returns false when the provider had nothing.
        /// </summary>
        private bool Apply(Game game, MetadataField field, OnDemandMetadataProvider provider, GetMetadataFieldArgs args)
        {
            switch (field)
            {
                case MetadataField.Description:
                    return SetString(provider.GetDescription(args), v => game.Description = v);

                case MetadataField.CoverImage:
                    return SetImage(game, provider.GetCoverImage(args), v => game.CoverImage = v);

                case MetadataField.BackgroundImage:
                    return SetImage(game, provider.GetBackgroundImage(args), v => game.BackgroundImage = v);

                case MetadataField.Icon:
                    return SetImage(game, provider.GetIcon(args), v => game.Icon = v);

                case MetadataField.Genres:
                    return SetIds(MetadataCollection.Genres, provider.GetGenres(args), v => game.GenreIds = v);

                case MetadataField.Developers:
                    return SetIds(MetadataCollection.Developers, provider.GetDevelopers(args), v => game.DeveloperIds = v);

                case MetadataField.Publishers:
                    return SetIds(MetadataCollection.Publishers, provider.GetPublishers(args), v => game.PublisherIds = v);

                case MetadataField.Features:
                    return SetIds(MetadataCollection.Features, provider.GetFeatures(args), v => game.FeatureIds = v);

                case MetadataField.Tags:
                    return SetIds(MetadataCollection.Tags, provider.GetTags(args), v => game.TagIds = MergeTags(game.TagIds, v));

                case MetadataField.AgeRating:
                    return SetIds(MetadataCollection.AgeRatings, provider.GetAgeRatings(args), v => game.AgeRatingIds = v);

                case MetadataField.Series:
                    return SetIds(MetadataCollection.Series, provider.GetSeries(args), v => game.SeriesIds = v);

                case MetadataField.Region:
                    return SetIds(MetadataCollection.Regions, provider.GetRegions(args), v => game.RegionIds = v);

                case MetadataField.ReleaseDate:
                    var release = provider.GetReleaseDate(args);
                    if (release == null)
                    {
                        return false;
                    }

                    game.ReleaseDate = release;
                    return true;

                case MetadataField.CriticScore:
                    var critic = provider.GetCriticScore(args);
                    if (critic == null)
                    {
                        return false;
                    }

                    game.CriticScore = critic;
                    return true;

                case MetadataField.CommunityScore:
                    var community = provider.GetCommunityScore(args);
                    if (community == null)
                    {
                        return false;
                    }

                    game.CommunityScore = community;
                    return true;

                case MetadataField.Links:
                    var links = provider.GetLinks(args)?.Where(l => l != null).ToList();
                    if (links == null || links.Count == 0)
                    {
                        return false;
                    }

                    game.Links = new System.Collections.ObjectModel.ObservableCollection<Link>(links);
                    return true;

                default:
                    return false;
            }
        }

        private static bool SetString(string value, Action<string> assign)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            assign(value);
            return true;
        }

        private bool SetImage(Game game, MetadataFile file, Action<string> assign)
        {
            if (file == null)
            {
                return false;
            }

            var stored = gateway.SaveImage(file, game.Id);
            if (string.IsNullOrEmpty(stored))
            {
                return false;
            }

            assign(stored);
            return true;
        }

        private bool SetIds(MetadataCollection collection, IEnumerable<MetadataProperty> properties, Action<List<Guid>> assign)
        {
            var list = properties?.Where(p => p != null).ToList();
            if (list == null || list.Count == 0)
            {
                return false;
            }

            var ids = gateway.Resolve(collection, list);
            if (ids == null || ids.Count == 0)
            {
                return false;
            }

            assign(ids);
            return true;
        }

        /// <summary>
        /// Tags are additive: the add-on's own "Remote Play" tag must survive a metadata
        /// download that also supplies tags.
        /// </summary>
        private static List<Guid> MergeTags(List<Guid> existing, List<Guid> incoming)
        {
            var merged = new List<Guid>(existing ?? new List<Guid>());
            foreach (var id in incoming)
            {
                if (!merged.Contains(id))
                {
                    merged.Add(id);
                }
            }

            return merged;
        }

        /// <summary>
        /// Every field this add-on fills, regardless of what the game already has.
        /// </summary>
        public static HashSet<MetadataField> AllFields()
        {
            return new HashSet<MetadataField>
            {
                MetadataField.Description,
                MetadataField.CoverImage,
                MetadataField.BackgroundImage,
                MetadataField.Icon,
                MetadataField.Genres,
                MetadataField.Developers,
                MetadataField.Publishers,
                MetadataField.Features,
                MetadataField.AgeRating,
                MetadataField.Series,
                MetadataField.Region,
                MetadataField.ReleaseDate,
                MetadataField.CriticScore,
                MetadataField.CommunityScore,
                MetadataField.Links,
                MetadataField.Tags
            };
        }

        /// <summary>
        /// The fields this add-on fills, limited to those the game is currently missing.
        /// </summary>
        /// <remarks>
        /// Name is deliberately excluded — the user chose it, and it's what the providers
        /// matched on. Platform is excluded because the add-on's own copy rules manage it.
        /// </remarks>
        public static HashSet<MetadataField> MissingFields(Game game)
        {
            var missing = new HashSet<MetadataField>();

            if (string.IsNullOrWhiteSpace(game.Description)) missing.Add(MetadataField.Description);
            if (string.IsNullOrWhiteSpace(game.CoverImage)) missing.Add(MetadataField.CoverImage);
            if (string.IsNullOrWhiteSpace(game.BackgroundImage)) missing.Add(MetadataField.BackgroundImage);
            if (string.IsNullOrWhiteSpace(game.Icon)) missing.Add(MetadataField.Icon);
            if (IsEmpty(game.GenreIds)) missing.Add(MetadataField.Genres);
            if (IsEmpty(game.DeveloperIds)) missing.Add(MetadataField.Developers);
            if (IsEmpty(game.PublisherIds)) missing.Add(MetadataField.Publishers);
            if (IsEmpty(game.FeatureIds)) missing.Add(MetadataField.Features);
            if (IsEmpty(game.AgeRatingIds)) missing.Add(MetadataField.AgeRating);
            if (IsEmpty(game.SeriesIds)) missing.Add(MetadataField.Series);
            if (IsEmpty(game.RegionIds)) missing.Add(MetadataField.Region);
            if (game.ReleaseDate == null) missing.Add(MetadataField.ReleaseDate);
            if (game.CriticScore == null) missing.Add(MetadataField.CriticScore);
            if (game.CommunityScore == null) missing.Add(MetadataField.CommunityScore);
            if (game.Links == null || game.Links.Count == 0) missing.Add(MetadataField.Links);

            // Tags are merged rather than replaced, so always ask.
            missing.Add(MetadataField.Tags);

            return missing;
        }

        private static bool IsEmpty(List<Guid> ids)
        {
            return ids == null || ids.Count == 0;
        }
    }
}

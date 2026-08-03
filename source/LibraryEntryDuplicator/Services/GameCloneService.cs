using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Playnite.SDK.Models;
using LibraryEntryDuplicator.Models;

namespace LibraryEntryDuplicator.Services
{
    /// <summary>
    /// Resolves library reference objects (tags, sources, platforms) by name, creating them
    /// if they don't exist. Abstracted so the clone service stays unit-testable.
    /// </summary>
    public interface IReferenceResolver
    {
        Guid EnsureTag(string name);
        Guid EnsureSource(string name);
        Guid EnsurePlatform(string name);
    }

    /// <summary>
    /// Builds a new <see cref="Game"/> from a template according to <see cref="CopyRules"/>.
    /// </summary>
    /// <remarks>
    /// All clone field mapping lives here, in one place. That's deliberate: it's what keeps a
    /// Playnite 11 migration tractable, and it's the only place that has to know which fields
    /// are unsafe to inherit.
    /// </remarks>
    public class GameCloneService
    {
        private readonly IMediaStore mediaStore;
        private readonly IReferenceResolver references;

        public GameCloneService(IMediaStore mediaStore, IReferenceResolver references)
        {
            this.mediaStore = mediaStore;
            this.references = references;
        }

        /// <summary>
        /// Produces a clone ready to be handed to <c>Database.Games.Add</c>.
        /// </summary>
        /// <remarks>
        /// The returned game is not yet in the database — the caller adds it.
        /// </remarks>
        public Game CreateClone(Game template, string newName, CopyRules rules)
        {
            if (template == null)
            {
                throw new ArgumentNullException(nameof(template));
            }

            if (rules == null)
            {
                throw new ArgumentNullException(nameof(rules));
            }

            var clone = template.GetCopy();

            ApplyIdentity(clone, newName);
            ApplyPlayHistory(clone);
            ApplyActions(clone, rules);
            ApplyLaunchContext(template, clone, rules);
            ApplyScripts(clone, rules);
            ApplyLinks(clone, rules);
            ApplyMetadata(clone, rules);
            ApplyOrganization(clone, rules);
            ApplyMedia(template, clone, rules);

            return clone;
        }

        /// <summary>
        /// Identity and provider ownership. Must run first: everything downstream — media
        /// copies in particular — is keyed on the clone's new Id.
        /// </summary>
        private static void ApplyIdentity(Game clone, string newName)
        {
            // GetCopy() preserves Id, and ItemCollection.Add throws "Item {id} already exists."
            // on a collision. Without this line every single create fails.
            clone.Id = Guid.NewGuid();

            clone.Name = (newName ?? string.Empty).Trim();

            // Detach from whatever library plugin owned the template. Game.IsCustomGame is
            // derived from PluginId == Guid.Empty; leave it set and a Steam/GOG/Xbox library
            // sync can overwrite or delete the clone.
            clone.PluginId = Guid.Empty;
            clone.GameId = null;
            clone.IncludeLibraryPluginAction = false;

            // Added and Modified are deliberately not set here — GamesCollection.Add stamps
            // both to DateTime.Now itself, overwriting anything we assign.
        }

        /// <summary>A new entry starts with no history and no measured size.</summary>
        private static void ApplyPlayHistory(Game clone)
        {
            clone.Playtime = 0;
            clone.PlayCount = 0;
            clone.LastActivity = null;
            clone.InstallSize = null;
            clone.LastSizeScanDate = null;
        }

        /// <summary>
        /// Launch actions — the core of the remote-play use case.
        /// </summary>
        /// <remarks>
        /// GetCopy() already deep-copies GameActions via GameAction.GetCopy(), which carries
        /// all 15 fields including the easily-missed AdditionalArguments, OverrideDefaultArgs,
        /// Script, EmulatorId and EmulatorProfileId. Enumerating fields by hand here would
        /// silently drop whatever a future SDK adds, so we don't.
        /// </remarks>
        private static void ApplyActions(Game clone, CopyRules rules)
        {
            if (!rules.CopyLaunchActions)
            {
                clone.GameActions = new ObservableCollection<GameAction>();
            }

            if (!rules.CopyRoms)
            {
                clone.Roms = new ObservableCollection<GameRom>();
            }
        }

        private static void ApplyLaunchContext(Game template, Game clone, CopyRules rules)
        {
            if (rules.CopyLaunchContext)
            {
                clone.InstallDirectory = template.InstallDirectory;
                clone.IsInstalled = template.IsInstalled;
                clone.OverrideInstallState = template.OverrideInstallState;
            }
            else
            {
                clone.InstallDirectory = null;
                clone.IsInstalled = false;
                clone.OverrideInstallState = false;
            }
        }

        private static void ApplyScripts(Game clone, CopyRules rules)
        {
            if (rules.CopyScripts)
            {
                return;
            }

            clone.PreScript = null;
            clone.PostScript = null;
            clone.GameStartedScript = null;
            clone.UseGlobalPreScript = false;
            clone.UseGlobalPostScript = false;
            clone.UseGlobalGameStartedScript = false;
        }

        private static void ApplyLinks(Game clone, CopyRules rules)
        {
            if (!rules.CopyLinks)
            {
                clone.Links = new ObservableCollection<Link>();
            }
        }

        /// <summary>
        /// Title-specific metadata. Cleared for bulk runs so each entry can be enriched
        /// individually by a metadata provider.
        /// </summary>
        private static void ApplyMetadata(Game clone, CopyRules rules)
        {
            if (!rules.CopySortingName)
            {
                clone.SortingName = null;
            }

            if (!rules.CopyDescription)
            {
                clone.Description = null;
            }

            if (!rules.CopyTitleProperties)
            {
                clone.GenreIds = new List<Guid>();
                clone.FeatureIds = new List<Guid>();
                clone.SeriesIds = new List<Guid>();
                clone.DeveloperIds = new List<Guid>();
                clone.PublisherIds = new List<Guid>();
            }

            if (!rules.CopyReleaseInfo)
            {
                clone.AgeRatingIds = new List<Guid>();
                clone.RegionIds = new List<Guid>();
                clone.ReleaseDate = null;
                clone.CriticScore = null;
                clone.CommunityScore = null;
                clone.UserScore = null;
                clone.Version = null;
            }

            if (!rules.CopyUserState)
            {
                clone.Favorite = false;
                clone.Hidden = false;
                clone.CompletionStatusId = Guid.Empty;
            }

            if (!rules.CopyNotes)
            {
                clone.Notes = null;
                clone.Manual = null;
            }
        }

        /// <summary>
        /// Library grouping — source, platform, categories, tags — plus any configured
        /// overrides.
        /// </summary>
        private void ApplyOrganization(Game clone, CopyRules rules)
        {
            if (!rules.CopyOrganization)
            {
                clone.SourceId = Guid.Empty;
                clone.PlatformIds = new List<Guid>();
                clone.CategoryIds = new List<Guid>();
                clone.TagIds = new List<Guid>();
            }

            if (references == null)
            {
                return;
            }

            if (!string.IsNullOrWhiteSpace(rules.OverrideSource))
            {
                clone.SourceId = references.EnsureSource(rules.OverrideSource.Trim());
            }

            if (!string.IsNullOrWhiteSpace(rules.OverridePlatform))
            {
                clone.PlatformIds = new List<Guid> { references.EnsurePlatform(rules.OverridePlatform.Trim()) };
            }

            foreach (var tag in (rules.AddTags ?? new List<string>())
                         .Where(t => !string.IsNullOrWhiteSpace(t)))
            {
                var tagId = references.EnsureTag(tag.Trim());
                if (clone.TagIds == null)
                {
                    clone.TagIds = new List<Guid>();
                }

                if (!clone.TagIds.Contains(tagId))
                {
                    clone.TagIds.Add(tagId);
                }
            }
        }

        /// <summary>
        /// Artwork. Runs last, because it needs the clone's final Id.
        /// </summary>
        /// <remarks>
        /// Reuse means a physical per-clone copy, never a shared path — see
        /// <see cref="PlayniteMediaStore.CopyToGame"/> for why that distinction is load-bearing.
        /// </remarks>
        private void ApplyMedia(Game template, Game clone, CopyRules rules)
        {
            switch (rules.Media)
            {
                case MediaMode.Reuse:
                    clone.CoverImage = Copy(template.CoverImage, clone.Id);
                    clone.BackgroundImage = Copy(template.BackgroundImage, clone.Id);
                    clone.Icon = Copy(template.Icon, clone.Id);
                    break;

                case MediaMode.IconOnly:
                    clone.CoverImage = null;
                    clone.BackgroundImage = null;
                    clone.Icon = Copy(template.Icon, clone.Id);
                    break;

                default:
                    clone.CoverImage = null;
                    clone.BackgroundImage = null;
                    clone.Icon = null;
                    break;
            }
        }

        private string Copy(string databasePath, Guid targetId)
        {
            return mediaStore == null ? null : mediaStore.CopyToGame(databasePath, targetId);
        }
    }
}

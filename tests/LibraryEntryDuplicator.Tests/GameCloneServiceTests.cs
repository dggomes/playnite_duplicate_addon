using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Playnite.SDK.Models;
using LibraryEntryDuplicator.Models;
using LibraryEntryDuplicator.Services;
using Xunit;

namespace LibraryEntryDuplicator.Tests
{
    public class GameCloneServiceTests
    {
        private static readonly Guid TagId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        private static readonly Guid SourceId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        private static readonly Guid PlatformId = Guid.Parse("33333333-3333-3333-3333-333333333333");

        private sealed class FakeMediaStore : IMediaStore
        {
            public List<KeyValuePair<string, Guid>> Calls { get; } = new List<KeyValuePair<string, Guid>>();

            public string CopyToGame(string databasePath, Guid targetGameId)
            {
                if (string.IsNullOrWhiteSpace(databasePath))
                {
                    return null;
                }

                Calls.Add(new KeyValuePair<string, Guid>(databasePath, targetGameId));
                return $"{targetGameId}/copy-of-{databasePath}";
            }
        }

        private sealed class FakeResolver : IReferenceResolver
        {
            public List<string> Tags { get; } = new List<string>();

            public Guid EnsureTag(string name)
            {
                Tags.Add(name);
                return TagId;
            }

            public Guid EnsureSource(string name) => SourceId;

            public Guid EnsurePlatform(string name) => PlatformId;
        }

        /// <summary>A template that looks like a library-imported game with full metadata.</summary>
        private static Game Template()
        {
            return new Game("Better xCloud Remote Play")
            {
                Id = Guid.NewGuid(),
                PluginId = Guid.NewGuid(),
                GameId = "steam-12345",
                Playtime = 7200,
                PlayCount = 42,
                LastActivity = new DateTime(2026, 1, 1),
                InstallSize = 1024,
                LastSizeScanDate = new DateTime(2026, 1, 1),
                IncludeLibraryPluginAction = true,
                Description = "template description",
                Notes = "template notes",
                Manual = "manual.pdf",
                SortingName = "Better xCloud",
                Favorite = true,
                Hidden = true,
                CompletionStatusId = Guid.NewGuid(),
                CoverImage = "aaa/cover.png",
                BackgroundImage = "aaa/bg.png",
                Icon = "aaa/icon.png",
                InstallDirectory = @"C:\xcloud",
                IsInstalled = true,
                OverrideInstallState = true,
                PreScript = "pre",
                PostScript = "post",
                GameStartedScript = "started",
                UseGlobalPreScript = true,
                SourceId = Guid.NewGuid(),
                CriticScore = 90,
                CommunityScore = 80,
                UserScore = 70,
                ReleaseDate = new ReleaseDate(2021, 12, 8),
                GenreIds = new List<Guid> { Guid.NewGuid() },
                DeveloperIds = new List<Guid> { Guid.NewGuid() },
                AgeRatingIds = new List<Guid> { Guid.NewGuid() },
                TagIds = new List<Guid> { Guid.NewGuid() },
                CategoryIds = new List<Guid> { Guid.NewGuid() },
                PlatformIds = new List<Guid> { Guid.NewGuid() },
                GameActions = new ObservableCollection<GameAction>
                {
                    new GameAction
                    {
                        Name = "Play",
                        Path = "msedge_proxy.exe",
                        Arguments = "--app-id=xyz --app-url=https://xbox.com/play",
                        WorkingDir = @"C:\Edge",
                        IsPlayAction = true,
                        TrackingMode = TrackingMode.Process,
                        AdditionalArguments = "--extra",
                        OverrideDefaultArgs = true
                    }
                },
                Links = new ObservableCollection<Link> { new Link("Xbox", "https://xbox.com") },
                Roms = new ObservableCollection<GameRom> { new GameRom("rom", "rom.iso") }
            };
        }

        private static GameCloneService Service(out FakeMediaStore media, out FakeResolver refs)
        {
            media = new FakeMediaStore();
            refs = new FakeResolver();
            return new GameCloneService(media, refs);
        }

        // ------------------------------------------------------------------------ identity

        [Fact]
        public void GivesTheCloneAFreshId()
        {
            var template = Template();
            var clone = Service(out _, out _).CreateClone(template, "Halo Infinite", CopyRules.DistinctEntryDefaults());

            // GetCopy() preserves Id, and Games.Add throws on a collision. This is the single
            // most load-bearing line in the clone service.
            Assert.NotEqual(template.Id, clone.Id);
            Assert.NotEqual(Guid.Empty, clone.Id);
        }

        [Fact]
        public void EachCloneGetsADistinctId()
        {
            var template = Template();
            var service = Service(out _, out _);
            var rules = CopyRules.DistinctEntryDefaults();

            var ids = Enumerable.Range(0, 50)
                .Select(i => service.CreateClone(template, $"Game {i}", rules).Id)
                .ToList();

            Assert.Equal(50, ids.Distinct().Count());
        }

        [Fact]
        public void SetsAndTrimsTheNewName()
        {
            var clone = Service(out _, out _)
                .CreateClone(Template(), "  Halo Infinite  ", CopyRules.DistinctEntryDefaults());

            Assert.Equal("Halo Infinite", clone.Name);
        }

        [Fact]
        public void DetachesTheCloneFromItsLibraryPlugin()
        {
            // Otherwise a Steam/GOG/Xbox library sync can overwrite or delete the clone.
            var clone = Service(out _, out _)
                .CreateClone(Template(), "Halo Infinite", CopyRules.DistinctEntryDefaults());

            Assert.Equal(Guid.Empty, clone.PluginId);
            Assert.Null(clone.GameId);
            Assert.False(clone.IncludeLibraryPluginAction);
            Assert.True(clone.IsCustomGame);
        }

        [Fact]
        public void ResetsPlayHistoryRegardlessOfRules()
        {
            var single = Service(out _, out _)
                .CreateClone(Template(), "Copy", CopyRules.ExactCopyDefaults());

            Assert.Equal(0ul, single.Playtime);
            Assert.Equal(0ul, single.PlayCount);
            Assert.Null(single.LastActivity);
            Assert.Null(single.InstallSize);
            Assert.Null(single.LastSizeScanDate);
        }

        // ------------------------------------------------------------------------- actions

        [Fact]
        public void CopiesLaunchActionsInFullWithoutSharingInstances()
        {
            var template = Template();
            var clone = Service(out _, out _)
                .CreateClone(template, "Halo Infinite", CopyRules.DistinctEntryDefaults());

            var original = template.GameActions[0];
            var copied = Assert.Single(clone.GameActions);

            Assert.False(ReferenceEquals(original, copied));
            Assert.Equal(original.Path, copied.Path);
            Assert.Equal(original.Arguments, copied.Arguments);
            Assert.Equal(original.WorkingDir, copied.WorkingDir);
            Assert.Equal(original.TrackingMode, copied.TrackingMode);
            Assert.Equal(original.AdditionalArguments, copied.AdditionalArguments);
            Assert.Equal(original.OverrideDefaultArgs, copied.OverrideDefaultArgs);
            Assert.True(copied.IsPlayAction);
        }

        [Fact]
        public void MutatingACloneActionDoesNotAffectTheTemplate()
        {
            var template = Template();
            var clone = Service(out _, out _)
                .CreateClone(template, "Halo Infinite", CopyRules.DistinctEntryDefaults());

            clone.GameActions[0].Arguments = "--changed";

            Assert.Equal("--app-id=xyz --app-url=https://xbox.com/play", template.GameActions[0].Arguments);
        }

        [Fact]
        public void DropsLaunchActionsWhenNotRequested()
        {
            var rules = CopyRules.DistinctEntryDefaults();
            rules.CopyLaunchActions = false;

            var clone = Service(out _, out _).CreateClone(Template(), "Halo Infinite", rules);

            Assert.Empty(clone.GameActions);
        }

        [Fact]
        public void DropsRomsByDefault()
        {
            var clone = Service(out _, out _)
                .CreateClone(Template(), "Halo Infinite", CopyRules.DistinctEntryDefaults());

            Assert.Empty(clone.Roms);
        }

        [Fact]
        public void CopiesLaunchContext()
        {
            var clone = Service(out _, out _)
                .CreateClone(Template(), "Halo Infinite", CopyRules.DistinctEntryDefaults());

            Assert.Equal(@"C:\xcloud", clone.InstallDirectory);
            Assert.True(clone.IsInstalled);
            Assert.True(clone.OverrideInstallState);
        }

        // --------------------------------------------------------------------------- media

        [Fact]
        public void BulkDefaultsClearArtwork()
        {
            var clone = Service(out var media, out _)
                .CreateClone(Template(), "Halo Infinite", CopyRules.DistinctEntryDefaults());

            Assert.Null(clone.CoverImage);
            Assert.Null(clone.BackgroundImage);
            Assert.Null(clone.Icon);
            Assert.Empty(media.Calls);
        }

        [Fact]
        public void ExactCopyDefaultsGiveTheCloneItsOwnArtworkFiles()
        {
            // Never share a media path: Playnite physically deletes a game's media on remove
            // and on cover change, so a shared path means one entry can destroy another's art.
            var template = Template();
            var clone = Service(out var media, out _)
                .CreateClone(template, "Copy", CopyRules.ExactCopyDefaults());

            Assert.Equal(3, media.Calls.Count);
            Assert.All(media.Calls, call => Assert.Equal(clone.Id, call.Value));

            Assert.NotEqual(template.CoverImage, clone.CoverImage);
            Assert.NotEqual(template.BackgroundImage, clone.BackgroundImage);
            Assert.NotEqual(template.Icon, clone.Icon);
            Assert.Contains(clone.Id.ToString(), clone.CoverImage);
        }

        [Fact]
        public void IconOnlyModeCopiesTheIconAndClearsTheRest()
        {
            var rules = CopyRules.DistinctEntryDefaults();
            rules.Media = MediaMode.IconOnly;

            var clone = Service(out var media, out _).CreateClone(Template(), "Halo Infinite", rules);

            Assert.Null(clone.CoverImage);
            Assert.Null(clone.BackgroundImage);
            Assert.NotNull(clone.Icon);
            Assert.Equal("aaa/icon.png", Assert.Single(media.Calls).Key);
        }

        [Fact]
        public void MediaIsCopiedAgainstTheNewIdNotTheTemplateId()
        {
            var template = Template();
            var clone = Service(out var media, out _)
                .CreateClone(template, "Copy", CopyRules.ExactCopyDefaults());

            Assert.DoesNotContain(media.Calls, call => call.Value == template.Id);
            Assert.All(media.Calls, call => Assert.Equal(clone.Id, call.Value));
        }

        // ------------------------------------------------------------------------ metadata

        [Fact]
        public void BulkDefaultsClearTitleSpecificMetadata()
        {
            var clone = Service(out _, out _)
                .CreateClone(Template(), "Halo Infinite", CopyRules.DistinctEntryDefaults());

            Assert.Null(clone.Description);
            Assert.Null(clone.Notes);
            Assert.Null(clone.Manual);
            Assert.Null(clone.SortingName);
            Assert.Null(clone.ReleaseDate);
            Assert.Null(clone.CriticScore);
            Assert.Null(clone.CommunityScore);
            Assert.Null(clone.UserScore);
            Assert.Empty(clone.GenreIds);
            Assert.Empty(clone.DeveloperIds);
            Assert.Empty(clone.AgeRatingIds);
        }

        [Fact]
        public void ExactCopyDefaultsKeepTitleSpecificMetadata()
        {
            var template = Template();
            var clone = Service(out _, out _)
                .CreateClone(template, "Copy", CopyRules.ExactCopyDefaults());

            Assert.Equal("template description", clone.Description);
            Assert.Equal("template notes", clone.Notes);
            Assert.Equal(template.GenreIds, clone.GenreIds);
            Assert.Equal(template.ReleaseDate, clone.ReleaseDate);
        }

        [Fact]
        public void NeverInheritsUserStateByDefault()
        {
            foreach (var rules in new[] { CopyRules.ExactCopyDefaults(), CopyRules.DistinctEntryDefaults() })
            {
                var clone = Service(out _, out _).CreateClone(Template(), "Copy", rules);

                Assert.False(clone.Favorite);
                Assert.False(clone.Hidden);
                Assert.Equal(Guid.Empty, clone.CompletionStatusId);
            }
        }

        [Fact]
        public void CopiesScriptsWhenRequestedAndClearsThemOtherwise()
        {
            var withScripts = CopyRules.DistinctEntryDefaults();
            withScripts.CopyScripts = true;
            var clone = Service(out _, out _).CreateClone(Template(), "Copy", withScripts);
            Assert.Equal("pre", clone.PreScript);
            Assert.True(clone.UseGlobalPreScript);

            // Scripts are off by default for distinct entries.
            var bare = Service(out _, out _)
                .CreateClone(Template(), "Copy", CopyRules.DistinctEntryDefaults());

            Assert.Null(bare.PreScript);
            Assert.Null(bare.PostScript);
            Assert.Null(bare.GameStartedScript);
            Assert.False(bare.UseGlobalPreScript);
        }

        // -------------------------------------------------------------------- organization

        [Fact]
        public void KeepsOrganizationFieldsAndAddsTheConfiguredTag()
        {
            var template = Template();
            var rules = CopyRules.DistinctEntryDefaults();
            rules.CopyOrganization = true;
            rules.AddTag = "Cloud";

            var service = Service(out _, out var refs);
            var clone = service.CreateClone(template, "Halo Infinite", rules);

            Assert.Equal(template.CategoryIds, clone.CategoryIds);
            Assert.Equal(template.PlatformIds, clone.PlatformIds);
            Assert.Contains(TagId, clone.TagIds);
            Assert.Contains(template.TagIds[0], clone.TagIds);
            Assert.Equal("Cloud", Assert.Single(refs.Tags));
        }

        [Fact]
        public void DistinctEntryDefaultsDropTheTemplatesOrganization()
        {
            var template = Template();

            var clone = Service(out _, out _)
                .CreateClone(template, "Halo Infinite", CopyRules.DistinctEntryDefaults());

            Assert.Equal(Guid.Empty, clone.SourceId);
            Assert.Empty(clone.PlatformIds);
            Assert.Empty(clone.CategoryIds);
            Assert.Empty(clone.TagIds);
        }

        [Fact]
        public void AddsNoTagWhenNoneIsConfigured()
        {
            // The presets no longer assume a use case, so an untouched preset must not
            // silently stamp a tag onto every copy.
            var template = Template();
            var rules = CopyRules.DistinctEntryDefaults();
            rules.CopyOrganization = true;

            var service = Service(out _, out var refs);
            var clone = service.CreateClone(template, "Halo Infinite", rules);

            Assert.Empty(refs.Tags);
            Assert.Equal(template.TagIds, clone.TagIds);
        }

        [Fact]
        public void AddsEveryConfiguredTag()
        {
            var rules = CopyRules.DistinctEntryDefaults();
            rules.AddTags.Add("Remote Play");
            rules.AddTags.Add("Xbox Remote Play");

            var service = Service(out _, out var refs);
            var clone = service.CreateClone(Template(), "Halo Infinite", rules);

            Assert.Equal(new[] { "Remote Play", "Xbox Remote Play" }, refs.Tags);
            Assert.Single(clone.TagIds);   // the fake resolver maps both to one id
        }

        [Fact]
        public void IgnoresBlankTagEntries()
        {
            var rules = CopyRules.DistinctEntryDefaults();
            rules.AddTags.Add("   ");
            rules.AddTags.Add(null);

            var service = Service(out _, out var refs);
            service.CreateClone(Template(), "Halo Infinite", rules);

            Assert.Empty(refs.Tags);
        }

        [Fact]
        public void TagsFromTheDialogApplyToEveryEntry()
        {
            // These are typed by hand, so they're not conditional on anything.
            var rules = CopyRules.DistinctEntryDefaults();
            rules.AddTag = "Cloud, Streaming";

            var service = Service(out _, out var refs);
            service.CreateClone(Template(), "Halo Infinite", rules);

            Assert.Equal(new[] { "Cloud", "Streaming" }, refs.Tags);
        }

        [Fact]
        public void AnUntaggedPresetAddsNothing()
        {
            // A plain duplicate has no business carrying a cloud-gaming tag. The badge-driven
            // tag is folded in by the plugin per entry, not by the preset.
            var service = Service(out _, out var refs);
            service.CreateClone(Template(), "Halo Infinite", CopyRules.DistinctEntryDefaults());

            Assert.Empty(refs.Tags);
        }

        [Fact]
        public void AppliesSourceAndPlatformOverrides()
        {
            var rules = CopyRules.DistinctEntryDefaults();
            rules.OverrideSource = "Xbox Remote";
            rules.OverridePlatform = "Xbox Cloud Gaming";

            var clone = Service(out _, out _).CreateClone(Template(), "Halo Infinite", rules);

            Assert.Equal(SourceId, clone.SourceId);
            Assert.Equal(PlatformId, Assert.Single(clone.PlatformIds));
        }

        [Fact]
        public void ClearsOrganizationWhenNotRequested()
        {
            var rules = CopyRules.DistinctEntryDefaults();
            rules.CopyOrganization = false;
            rules.AddTag = null;

            var clone = Service(out _, out _).CreateClone(Template(), "Halo Infinite", rules);

            Assert.Equal(Guid.Empty, clone.SourceId);
            Assert.Empty(clone.PlatformIds);
            Assert.Empty(clone.CategoryIds);
            Assert.Empty(clone.TagIds);
        }

        [Fact]
        public void DoesNotAddTheSameTagTwice()
        {
            var template = Template();
            template.TagIds = new List<Guid> { TagId };
            var rules = CopyRules.DistinctEntryDefaults();
            rules.CopyOrganization = true;
            rules.AddTag = "Cloud";

            var clone = Service(out _, out _).CreateClone(template, "Halo Infinite", rules);

            Assert.Single(clone.TagIds);
        }

        // ----------------------------------------------------------------------- edge cases

        [Fact]
        public void HandlesATemplateWithNullCollections()
        {
            // Game's collection properties default to null, not empty.
            var bare = new Game("Bare") { Id = Guid.NewGuid() };
            var rules = CopyRules.DistinctEntryDefaults();
            rules.AddTag = "Cloud";

            var clone = Service(out _, out _).CreateClone(bare, "Copy", rules);

            Assert.Equal("Copy", clone.Name);
            Assert.NotEqual(bare.Id, clone.Id);
            Assert.Contains(TagId, clone.TagIds);
        }

        [Fact]
        public void MutatingCloneCollectionsDoesNotAffectTheTemplate()
        {
            var template = Template();
            var clone = Service(out _, out _)
                .CreateClone(template, "Copy", CopyRules.ExactCopyDefaults());

            clone.TagIds.Add(Guid.NewGuid());
            clone.GenreIds.Clear();

            Assert.Single(template.TagIds);
            Assert.Single(template.GenreIds);
        }

        [Fact]
        public void RejectsNullArguments()
        {
            var service = Service(out _, out _);

            Assert.Throws<ArgumentNullException>(() => service.CreateClone(null, "x", CopyRules.DistinctEntryDefaults()));
            Assert.Throws<ArgumentNullException>(() => service.CreateClone(Template(), "x", null));
        }
    }
}

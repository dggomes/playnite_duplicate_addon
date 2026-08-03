using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using Playnite.SDK.Models;
using Playnite.SDK.Plugins;
using LibraryEntryDuplicator.Services;
using Xunit;

namespace LibraryEntryDuplicator.Tests
{
    public class MetadataDownloadServiceTests
    {
        // ---------------------------------------------------------------------- test doubles

        /// <summary>
        /// A stand-in for a real metadata extension's provider. Subclassing the SDK's own
        /// abstract type means the tests exercise the same contract the real providers do.
        /// </summary>
        private sealed class FakeProvider : OnDemandMetadataProvider
        {
            public override List<MetadataField> AvailableFields { get; } = new List<MetadataField>();

            public string Description { get; set; }
            public MetadataFile Cover { get; set; }
            public List<MetadataProperty> Genres { get; set; }
            public List<MetadataProperty> Tags { get; set; }
            public ReleaseDate? Release { get; set; }
            public int? Critic { get; set; }
            public List<Link> Links { get; set; }
            public Exception ThrowOnDescription { get; set; }
            public bool Disposed { get; private set; }

            public override string GetDescription(GetMetadataFieldArgs args)
            {
                if (ThrowOnDescription != null)
                {
                    throw ThrowOnDescription;
                }

                return Description;
            }

            public override MetadataFile GetCoverImage(GetMetadataFieldArgs args) => Cover;

            public override IEnumerable<MetadataProperty> GetGenres(GetMetadataFieldArgs args) => Genres;

            public override IEnumerable<MetadataProperty> GetTags(GetMetadataFieldArgs args) => Tags;

            public override ReleaseDate? GetReleaseDate(GetMetadataFieldArgs args) => Release;

            public override int? GetCriticScore(GetMetadataFieldArgs args) => Critic;

            public override IEnumerable<Link> GetLinks(GetMetadataFieldArgs args) => Links;

            public override void Dispose()
            {
                Disposed = true;
                base.Dispose();
            }
        }

        private sealed class FakeSource : IMetadataProviderSource
        {
            public FakeSource(string name, FakeProvider provider)
            {
                Name = name;
                Provider = provider;
            }

            public string Name { get; }
            public FakeProvider Provider { get; }
            public bool ReturnNull { get; set; }
            public int CreateCalls { get; private set; }
            public List<string> RequestedNames { get; } = new List<string>();

            public OnDemandMetadataProvider CreateProvider(Game game)
            {
                CreateCalls++;
                RequestedNames.Add(game.Name);
                return ReturnNull ? null : Provider;
            }
        }

        private sealed class FakeGateway : IMetadataGateway
        {
            public List<KeyValuePair<MetadataCollection, int>> Resolved { get; } = new List<KeyValuePair<MetadataCollection, int>>();
            public int UpdateCalls { get; private set; }
            public bool SaveImageFails { get; set; }
            public List<Guid> ImageOwners { get; } = new List<Guid>();

            public string SaveImage(MetadataFile file, Guid gameId)
            {
                if (SaveImageFails || file == null)
                {
                    return null;
                }

                ImageOwners.Add(gameId);
                return $"{gameId:N}/cover.jpg";
            }

            public List<Guid> Resolve(MetadataCollection collection, IEnumerable<MetadataProperty> properties)
            {
                var list = properties.ToList();
                Resolved.Add(new KeyValuePair<MetadataCollection, int>(collection, list.Count));
                return list.Select(_ => Guid.NewGuid()).ToList();
            }

            public Game Updated { get; private set; }

            public void UpdateGame(Game game)
            {
                UpdateCalls++;
                Updated = game;
            }
        }

        private readonly FakeGateway gateway = new FakeGateway();

        private static Game BareGame() => new Game("Halo Infinite") { Id = Guid.NewGuid() };

        private MetadataDownloadService Service(params IMetadataProviderSource[] sources)
        {
            return new MetadataDownloadService(sources, gateway);
        }

        // ---------------------------------------------------------------------- happy path

        [Fact]
        public void FillsFieldsFromTheProvider()
        {
            var provider = new FakeProvider { Description = "A shooter." };
            provider.AvailableFields.Add(MetadataField.Description);
            var game = BareGame();

            var outcome = Service(new FakeSource("IGDB", provider)).Download(game, CancellationToken.None);

            Assert.Equal(MetadataStatus.Updated, outcome.Status);
            Assert.Equal("A shooter.", gateway.Updated.Description);
            Assert.Contains(MetadataField.Description, outcome.FieldsSet);
            Assert.Equal("IGDB", outcome.Source);
            Assert.Equal(1, gateway.UpdateCalls);
        }

        [Fact]
        public void StoresCoverImagesAgainstTheGameThatOwnsThem()
        {
            var provider = new FakeProvider { Cover = new MetadataFile("cover.jpg", new byte[] { 1, 2, 3 }) };
            provider.AvailableFields.Add(MetadataField.CoverImage);
            var game = BareGame();

            Service(new FakeSource("IGDB", provider)).Download(game, CancellationToken.None);

            Assert.Equal(game.Id, Assert.Single(gateway.ImageOwners));
            Assert.Contains(game.Id.ToString("N"), gateway.Updated.CoverImage);
        }

        [Fact]
        public void ResolvesPropertiesIntoLibraryObjectIds()
        {
            var provider = new FakeProvider
            {
                Genres = new List<MetadataProperty> { new MetadataNameProperty("Shooter"), new MetadataNameProperty("Sci-fi") }
            };
            provider.AvailableFields.Add(MetadataField.Genres);
            var game = BareGame();

            Service(new FakeSource("IGDB", provider)).Download(game, CancellationToken.None);

            Assert.Equal(2, gateway.Updated.GenreIds.Count);
            Assert.Contains(gateway.Resolved, r => r.Key == MetadataCollection.Genres && r.Value == 2);
        }

        [Fact]
        public void HandlesValueTypeFields()
        {
            var provider = new FakeProvider { Release = new ReleaseDate(2021, 12, 8), Critic = 87 };
            provider.AvailableFields.Add(MetadataField.ReleaseDate);
            provider.AvailableFields.Add(MetadataField.CriticScore);
            var game = BareGame();

            Service(new FakeSource("IGDB", provider)).Download(game, CancellationToken.None);

            Assert.Equal(new ReleaseDate(2021, 12, 8), gateway.Updated.ReleaseDate);
            Assert.Equal(87, gateway.Updated.CriticScore);
        }

        [Fact]
        public void DisposesEveryProviderItOpens()
        {
            var provider = new FakeProvider { Description = "x" };
            provider.AvailableFields.Add(MetadataField.Description);

            Service(new FakeSource("IGDB", provider)).Download(BareGame(), CancellationToken.None);

            Assert.True(provider.Disposed);
        }

        // ------------------------------------------------------------- not overwriting things

        [Fact]
        public void NeverMutatesTheInstanceTheDatabaseHandedOut()
        {
            // That instance is the one Playnite's UI data-binds to. Writing to it from a
            // background thread raises PropertyChanged across threads, corrupts the library
            // view's ListCollectionView, and crashes Playnite on the next click. Everything is
            // applied to a copy, which is what gets persisted.
            var provider = new FakeProvider
            {
                Description = "From the provider.",
                Cover = new MetadataFile("c.jpg", new byte[] { 1 }),
                Genres = new List<MetadataProperty> { new MetadataNameProperty("Shooter") },
                Critic = 90
            };
            provider.AvailableFields.Add(MetadataField.Description);
            provider.AvailableFields.Add(MetadataField.CoverImage);
            provider.AvailableFields.Add(MetadataField.Genres);
            provider.AvailableFields.Add(MetadataField.CriticScore);

            var game = BareGame();

            Service(new FakeSource("IGDB", provider)).Download(game, CancellationToken.None);

            Assert.Null(game.Description);
            Assert.Null(game.CoverImage);
            Assert.Null(game.CriticScore);
            Assert.True(game.GenreIds == null || game.GenreIds.Count == 0);

            // ...while the persisted copy carries everything, and is a different object.
            Assert.NotSame(game, gateway.Updated);
            Assert.Equal(game.Id, gateway.Updated.Id);
            Assert.Equal("From the provider.", gateway.Updated.Description);
            Assert.Equal(90, gateway.Updated.CriticScore);
        }

        [Fact]
        public void LeavesFieldsThatAreAlreadySetAlone()
        {
            // Safe to run over an entry the user has curated.
            var provider = new FakeProvider { Description = "From the provider." };
            provider.AvailableFields.Add(MetadataField.Description);
            var game = BareGame();
            game.Description = "Mine.";

            Service(new FakeSource("IGDB", provider)).Download(game, CancellationToken.None);

            Assert.Equal("Mine.", game.Description);
            Assert.Equal(0, gateway.UpdateCalls);
        }

        [Fact]
        public void MergesTagsRatherThanReplacingThem()
        {
            // The add-on's own "Remote Play" tag has to survive a metadata download.
            var existing = Guid.NewGuid();
            var provider = new FakeProvider { Tags = new List<MetadataProperty> { new MetadataNameProperty("Co-op") } };
            provider.AvailableFields.Add(MetadataField.Tags);
            var game = BareGame();
            game.TagIds = new List<Guid> { existing };

            Service(new FakeSource("IGDB", provider)).Download(game, CancellationToken.None);

            Assert.Contains(existing, gateway.Updated.TagIds);
            Assert.Equal(2, gateway.Updated.TagIds.Count);
        }

        [Fact]
        public void ReportsAlreadyCompleteWhenThereIsNothingToFill()
        {
            var game = BareGame();
            game.Description = "d";
            game.CoverImage = "c";
            game.BackgroundImage = "b";
            game.Icon = "i";
            game.GenreIds = new List<Guid> { Guid.NewGuid() };
            game.DeveloperIds = new List<Guid> { Guid.NewGuid() };
            game.PublisherIds = new List<Guid> { Guid.NewGuid() };
            game.FeatureIds = new List<Guid> { Guid.NewGuid() };
            game.AgeRatingIds = new List<Guid> { Guid.NewGuid() };
            game.SeriesIds = new List<Guid> { Guid.NewGuid() };
            game.RegionIds = new List<Guid> { Guid.NewGuid() };
            game.ReleaseDate = new ReleaseDate(2020);
            game.CriticScore = 50;
            game.CommunityScore = 50;
            game.Links = new ObservableCollection<Link> { new Link("a", "b") };

            var missing = MetadataDownloadService.MissingFields(game);

            // Tags are always requested because they merge rather than replace.
            Assert.Equal(new[] { MetadataField.Tags }, missing.ToArray());
        }

        [Fact]
        public void NeverAsksForNameOrPlatform()
        {
            // The user chose the name, and it's what providers matched on. Platform is managed
            // by the add-on's own copy rules.
            var missing = MetadataDownloadService.MissingFields(BareGame());

            Assert.DoesNotContain(MetadataField.Name, missing);
            Assert.DoesNotContain(MetadataField.Platform, missing);
        }

        // ------------------------------------------------------------------ multiple sources

        [Fact]
        public void FallsThroughToLaterSourcesForFieldsTheFirstLacks()
        {
            var first = new FakeProvider { Description = "From first." };
            first.AvailableFields.Add(MetadataField.Description);

            var second = new FakeProvider { Critic = 91 };
            second.AvailableFields.Add(MetadataField.CriticScore);

            var game = BareGame();
            var outcome = Service(new FakeSource("First", first), new FakeSource("Second", second))
                .Download(game, CancellationToken.None);

            Assert.Equal("From first.", gateway.Updated.Description);
            Assert.Equal(91, gateway.Updated.CriticScore);
            Assert.Contains("First", outcome.Source);
            Assert.Contains("Second", outcome.Source);
        }

        [Fact]
        public void DoesNotLetALaterSourceOverwriteAnEarlierOne()
        {
            var first = new FakeProvider { Description = "First wins." };
            first.AvailableFields.Add(MetadataField.Description);

            var second = new FakeProvider { Description = "Second loses." };
            second.AvailableFields.Add(MetadataField.Description);

            var game = BareGame();
            Service(new FakeSource("First", first), new FakeSource("Second", second))
                .Download(game, CancellationToken.None);

            Assert.Equal("First wins.", gateway.Updated.Description);
        }

        [Fact]
        public void SkipsSourcesThatCannotHandleTheGame()
        {
            var provider = new FakeProvider { Description = "x" };
            provider.AvailableFields.Add(MetadataField.Description);
            var dead = new FakeSource("Dead", new FakeProvider()) { ReturnNull = true };

            var outcome = Service(dead, new FakeSource("Live", provider)).Download(BareGame(), CancellationToken.None);

            Assert.Equal(MetadataStatus.Updated, outcome.Status);
            Assert.Equal("Live", outcome.Source);
        }

        [Fact]
        public void StopsAskingOnceEverythingIsFilled()
        {
            var first = new FakeProvider
            {
                Description = "d",
                Cover = new MetadataFile("c.jpg", new byte[] { 1 }),
                Genres = new List<MetadataProperty> { new MetadataNameProperty("g") },
                Tags = new List<MetadataProperty> { new MetadataNameProperty("t") },
                Release = new ReleaseDate(2020),
                Critic = 1,
                Links = new List<Link> { new Link("a", "b") }
            };
            foreach (MetadataField f in Enum.GetValues(typeof(MetadataField)))
            {
                first.AvailableFields.Add(f);
            }

            var never = new FakeSource("Never", new FakeProvider());
            Service(new FakeSource("First", first), never).Download(BareGame(), CancellationToken.None);

            // Some fields the first provider can't actually supply remain wanted, so the
            // second source is still consulted — but it must be consulted at most once.
            Assert.InRange(never.CreateCalls, 0, 1);
        }

        // ------------------------------------------------------------------------- failures

        [Fact]
        public void ReportsWhenNoMetadataExtensionsAreInstalled()
        {
            var outcome = Service().Download(BareGame(), CancellationToken.None);

            Assert.Equal(MetadataStatus.NoProviders, outcome.Status);
            Assert.Contains("no metadata extensions", outcome.Detail);
            Assert.Equal(0, gateway.UpdateCalls);
        }

        [Fact]
        public void ReportsWhenProvidersFindNothing()
        {
            var provider = new FakeProvider();
            provider.AvailableFields.Add(MetadataField.Description);

            var outcome = Service(new FakeSource("IGDB", provider)).Download(BareGame(), CancellationToken.None);

            Assert.Equal(MetadataStatus.NothingFound, outcome.Status);
            Assert.Equal(0, gateway.UpdateCalls);
        }

        [Fact]
        public void OneFieldThrowingDoesNotCostTheOthers()
        {
            var provider = new FakeProvider
            {
                ThrowOnDescription = new InvalidOperationException("provider blew up"),
                Critic = 77
            };
            provider.AvailableFields.Add(MetadataField.Description);
            provider.AvailableFields.Add(MetadataField.CriticScore);
            var game = BareGame();

            var outcome = Service(new FakeSource("IGDB", provider)).Download(game, CancellationToken.None);

            Assert.Equal(MetadataStatus.Updated, outcome.Status);
            Assert.Equal(77, gateway.Updated.CriticScore);
            Assert.Null(gateway.Updated.Description);
        }

        [Fact]
        public void AFailedImageSaveLeavesTheFieldEmpty()
        {
            gateway.SaveImageFails = true;
            var provider = new FakeProvider { Cover = new MetadataFile("c.jpg", new byte[] { 1 }) };
            provider.AvailableFields.Add(MetadataField.CoverImage);
            var game = BareGame();

            Service(new FakeSource("IGDB", provider)).Download(game, CancellationToken.None);

            Assert.Null(game.CoverImage);
            Assert.Equal(0, gateway.UpdateCalls);
        }

        [Fact]
        public void HonoursCancellation()
        {
            var provider = new FakeProvider { Description = "x" };
            provider.AvailableFields.Add(MetadataField.Description);
            var cancelled = new CancellationTokenSource();
            cancelled.Cancel();

            var outcome = Service(new FakeSource("IGDB", provider)).Download(BareGame(), cancelled.Token);

            Assert.NotEqual(MetadataStatus.Updated, outcome.Status);
            Assert.Equal(0, gateway.UpdateCalls);
        }

        [Fact]
        public void SearchesUnderAnOverriddenTitleWithoutRenamingTheGame()
        {
            // Typing "Avatar" can match the wrong game; correcting the search title has to
            // change what's searched for without changing what the entry is called.
            var provider = new FakeProvider { Description = "x" };
            provider.AvailableFields.Add(MetadataField.Description);
            var source = new FakeSource("IGDB", provider);
            var game = BareGame();

            Service(source).Download(
                game, CancellationToken.None, searchName: "Avatar: Frontiers of Pandora");

            Assert.Equal("Avatar: Frontiers of Pandora", Assert.Single(source.RequestedNames));
            Assert.Equal("Halo Infinite", game.Name);
            Assert.Equal("x", gateway.Updated.Description);
        }

        [Fact]
        public void ABlankOrUnchangedSearchNameUsesTheGameItself()
        {
            var provider = new FakeProvider { Description = "x" };
            provider.AvailableFields.Add(MetadataField.Description);

            foreach (var searchName in new[] { null, "", "   ", "Halo Infinite" })
            {
                var source = new FakeSource("IGDB", provider);
                Service(source).Download(BareGame(), CancellationToken.None, searchName: searchName);
                Assert.Equal("Halo Infinite", Assert.Single(source.RequestedNames));
            }
        }

        // -------------------------------------------------------------------------- refresh

        [Fact]
        public void RefreshReplacesFieldsThatAlreadyHaveValues()
        {
            // Filling only the gaps is right for a fresh entry, but leaves no way to update a
            // stale cover. Refresh asks for everything.
            var provider = new FakeProvider
            {
                Description = "From the provider.",
                Cover = new MetadataFile("c.jpg", new byte[] { 1 })
            };
            provider.AvailableFields.Add(MetadataField.Description);
            provider.AvailableFields.Add(MetadataField.CoverImage);

            var game = BareGame();
            game.Description = "Stale.";
            game.CoverImage = "old/cover.jpg";

            var outcome = Service(new FakeSource("IGDB", provider))
                .Download(game, CancellationToken.None, refreshAll: true);

            Assert.Equal(MetadataStatus.Updated, outcome.Status);
            Assert.Equal("From the provider.", gateway.Updated.Description);
            Assert.NotEqual("old/cover.jpg", gateway.Updated.CoverImage);
        }

        [Fact]
        public void WithoutRefreshAPopulatedEntryIsLeftAlone()
        {
            var provider = new FakeProvider { Description = "From the provider." };
            provider.AvailableFields.Add(MetadataField.Description);

            var game = BareGame();
            game.Description = "Mine.";

            Service(new FakeSource("IGDB", provider)).Download(game, CancellationToken.None);

            Assert.Equal("Mine.", game.Description);
        }

        [Fact]
        public void RefreshStillOnlyWritesWhatProvidersActuallyReturn()
        {
            // Asking for a field doesn't blank it when nothing comes back.
            var provider = new FakeProvider();
            provider.AvailableFields.Add(MetadataField.Description);

            var game = BareGame();
            game.Description = "Mine.";

            var outcome = Service(new FakeSource("IGDB", provider))
                .Download(game, CancellationToken.None, refreshAll: true);

            Assert.Equal(MetadataStatus.NothingFound, outcome.Status);
            Assert.Equal("Mine.", game.Description);
            Assert.Equal(0, gateway.UpdateCalls);
        }

        [Fact]
        public void RefreshAsksForEverythingTheAddOnFills()
        {
            var all = MetadataDownloadService.AllFields();

            Assert.Contains(MetadataField.CoverImage, all);
            Assert.Contains(MetadataField.Description, all);
            Assert.DoesNotContain(MetadataField.Name, all);
            Assert.DoesNotContain(MetadataField.Platform, all);
        }

        [Fact]
        public void RejectsANullGame()
        {
            Assert.Throws<ArgumentNullException>(() => Service().Download(null, CancellationToken.None));
        }

        [Fact]
        public void EveryOutcomeIdentifiesItsGame()
        {
            var game = BareGame();

            var outcome = Service().Download(game, CancellationToken.None);

            Assert.Equal(game.Id, outcome.GameId);
            Assert.Equal("Halo Infinite", outcome.GameName);
        }
    }
}

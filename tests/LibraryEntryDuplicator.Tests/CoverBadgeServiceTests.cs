using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Playnite.SDK.Models;
using LibraryEntryDuplicator.Models;
using LibraryEntryDuplicator.Services;
using Xunit;

namespace LibraryEntryDuplicator.Tests
{
    public class CoverBadgeServiceTests : IDisposable
    {
        private readonly string root;
        private readonly string originalsDir;
        private readonly FakeCodec codec = new FakeCodec();
        private readonly FakeGateway gateway = new FakeGateway();
        private readonly InMemoryLedger ledger = new InMemoryLedger();
        private readonly FakeAssets assets = new FakeAssets();

        public CoverBadgeServiceTests()
        {
            root = Path.Combine(Path.GetTempPath(), "rpd-tests-" + Guid.NewGuid().ToString("N"));
            originalsDir = Path.Combine(root, "original-covers");
            Directory.CreateDirectory(root);
        }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }
            catch
            {
                // Best effort.
            }
        }

        // ---------------------------------------------------------------------- test doubles

        private sealed class FakeCodec : IImageCodec
        {
            public Dictionary<string, RawImage> Images { get; } = new Dictionary<string, RawImage>(StringComparer.OrdinalIgnoreCase);
            public List<string> Decoded { get; } = new List<string>();
            public List<string> Encoded { get; } = new List<string>();
            public RawImage LastEncoded { get; private set; }
            public Exception EncodeError { get; set; }

            public RawImage Decode(string path)
            {
                Decoded.Add(path);
                if (!Images.TryGetValue(path, out var image))
                {
                    throw new FileNotFoundException("No fake image registered.", path);
                }

                // Hand back a copy so the service can mutate freely between calls.
                return new RawImage(image.Width, image.Height, (byte[])image.Pixels.Clone());
            }

            public List<string> ScaledDecodes { get; } = new List<string>();

            public RawImage DecodeScaled(string path, int width, int height)
            {
                Decoded.Add(path);
                ScaledDecodes.Add($"{path}@{width}x{height}");
                if (!Images.ContainsKey(path))
                {
                    throw new FileNotFoundException("No fake image registered.", path);
                }

                var scaled = RawImage.Empty(width, height);
                for (var i = 0; i < width * height; i++)
                {
                    scaled.Pixels[i * 4 + 3] = 255;
                }

                return scaled;
            }

            public void EncodeJpeg(RawImage image, string path, int quality)
            {
                if (EncodeError != null)
                {
                    throw EncodeError;
                }

                LastEncoded = image;
                Encoded.Add(path);
                File.WriteAllText(path, "fake-jpeg");
            }
        }

        private sealed class FakeGateway : ICoverMediaGateway
        {
            public Dictionary<string, string> FullPaths { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            public List<KeyValuePair<string, Guid>> Added { get; } = new List<KeyValuePair<string, Guid>>();
            public List<KeyValuePair<Guid, string>> CoversSet { get; } = new List<KeyValuePair<Guid, string>>();
            public bool AddFileReturnsNull { get; set; }
            public Exception SetCoverError { get; set; }

            public string GetFullPath(string databasePath)
            {
                return FullPaths.TryGetValue(databasePath ?? string.Empty, out var full) ? full : null;
            }

            public string AddFile(string sourcePath, Guid gameId)
            {
                Added.Add(new KeyValuePair<string, Guid>(sourcePath, gameId));
                return AddFileReturnsNull ? null : $"{gameId:N}/badged.jpg";
            }

            public void SetCover(Guid gameId, string coverDatabasePath)
            {
                if (SetCoverError != null)
                {
                    throw SetCoverError;
                }

                CoversSet.Add(new KeyValuePair<Guid, string>(gameId, coverDatabasePath));
            }
        }

        private sealed class InMemoryLedger : IBadgeLedger
        {
            public Dictionary<Guid, BadgeRecord> Records { get; } = new Dictionary<Guid, BadgeRecord>();

            public BadgeRecord Get(Guid gameId) => Records.TryGetValue(gameId, out var r) ? r : null;

            public void Save(BadgeRecord record) => Records[record.GameId] = record;

            public void Remove(Guid gameId) => Records.Remove(gameId);

            public void SetPlatform(Guid gameId, RemotePlayPlatform platform)
            {
                if (Records.TryGetValue(gameId, out var existing))
                {
                    existing.Platform = platform;
                }
                else
                {
                    Records[gameId] = new BadgeRecord { GameId = gameId, Platform = platform };
                }
            }
        }

        private sealed class FakeAssets : IBadgeAssetProvider
        {
            public Dictionary<RemotePlayPlatform, string> Paths { get; } = new Dictionary<RemotePlayPlatform, string>();

            public string GetBadgePath(RemotePlayPlatform platform)
            {
                return Paths.TryGetValue(platform, out var p) ? p : null;
            }
        }

        // ---------------------------------------------------------------------------- setup

        private CoverBadgeService Service(BadgeFitPolicy policy = BadgeFitPolicy.Strict)
        {
            return new CoverBadgeService(codec, gateway, ledger, assets, originalsDir) { FitPolicy = policy };
        }

        private static RawImage OpaqueCover(int width, int height)
        {
            var image = RawImage.Empty(width, height);
            for (var i = 0; i < width * height; i++)
            {
                image.Pixels[i * 4 + 3] = 255;
            }

            return image;
        }

        /// <summary>A game with a real on-disk cover file the service can find and copy.</summary>
        private Game GameWithCover(int width = 810, int height = 1080, RemotePlayPlatform platform = RemotePlayPlatform.Xbox)
        {
            var game = new Game("Halo Infinite") { Id = Guid.NewGuid(), CoverImage = "aaa/cover.jpg" };

            var coverFile = Path.Combine(root, $"cover-{game.Id:N}.jpg");
            File.WriteAllText(coverFile, "cover-bytes");
            gateway.FullPaths[game.CoverImage] = coverFile;

            var cover = RawImage.Empty(width, height);
            for (var i = 0; i < width * height; i++)
            {
                cover.Pixels[i * 4 + 3] = 255;
            }

            codec.Images[coverFile] = cover;

            var badgeFile = Path.Combine(root, "badge.png");
            File.WriteAllText(badgeFile, "badge-bytes");
            codec.Images[badgeFile] = RawImage.Empty(261, 282);
            foreach (var known in RemotePlayPlatforms.All)
            {
                assets.Paths[known] = badgeFile;
            }

            if (platform != RemotePlayPlatform.None)
            {
                ledger.SetPlatform(game.Id, platform);
            }

            return game;
        }

        // ------------------------------------------------------------------------ happy path

        [Fact]
        public void BadgesAGameThatHasAPlatformAndACover()
        {
            var game = GameWithCover();

            var outcome = Service().Apply(game, RemotePlayPlatform.None, regenerate: false);

            Assert.Equal(BadgeStatus.Badged, outcome.Status);
            Assert.True(outcome.IsSuccess);
            Assert.Single(codec.Encoded);
        }

        [Fact]
        public void DerivedCoverIsOwnedByTheGameItself()
        {
            // The whole point: deleting or re-covering this entry must not touch the template
            // or any sibling clone, which requires the file to live under this game's own Id.
            var game = GameWithCover();

            Service().Apply(game, RemotePlayPlatform.None, regenerate: false);

            var added = Assert.Single(gateway.Added);
            Assert.Equal(game.Id, added.Value);

            var set = Assert.Single(gateway.CoversSet);
            Assert.Equal(game.Id, set.Key);
            Assert.Contains(game.Id.ToString("N"), set.Value);
        }

        [Fact]
        public void RecordsWhatItDidInTheLedger()
        {
            var game = GameWithCover();

            Service().Apply(game, RemotePlayPlatform.None, regenerate: false);

            var record = ledger.Get(game.Id);
            Assert.NotNull(record);
            Assert.Equal(RemotePlayPlatform.Xbox, record.Platform);
            Assert.False(string.IsNullOrEmpty(record.BadgedCoverDatabasePath));
            Assert.True(File.Exists(record.OriginalCoverFile));
        }

        [Fact]
        public void PreservesThePristineOriginalOutsideThePlayniteDatabase()
        {
            // Playnite deletes the previous cover file when CoverImage changes, so without
            // this copy the unbadged original would be unrecoverable.
            var game = GameWithCover();

            Service().Apply(game, RemotePlayPlatform.None, regenerate: false);

            var record = ledger.Get(game.Id);
            Assert.StartsWith(originalsDir, record.OriginalCoverFile);
            Assert.Equal("cover-bytes", File.ReadAllText(record.OriginalCoverFile));
        }

        [Fact]
        public void CompositesTheBadgeAtTheReferenceCoordinates()
        {
            var game = GameWithCover();
            var badgeFile = assets.Paths[RemotePlayPlatform.Xbox];

            // An opaque red badge, so its footprint is unambiguous in the output.
            var badge = RawImage.Empty(261, 282);
            for (var i = 0; i < 261 * 282; i++)
            {
                badge.Pixels[i * 4 + 2] = 255;
                badge.Pixels[i * 4 + 3] = 255;
            }

            codec.Images[badgeFile] = badge;

            Service().Apply(game, RemotePlayPlatform.None, regenerate: false);

            var result = codec.LastEncoded;
            Assert.Equal(810, result.Width);
            Assert.Equal(1080, result.Height);

            // Inside the badge rect.
            Assert.Equal(255, result.Pixels[result.OffsetOf(518, 768) + 2]);
            Assert.Equal(255, result.Pixels[result.OffsetOf(809 - 31, 1079 - 30) + 2]);

            // Just outside it, on all four sides.
            Assert.Equal(0, result.Pixels[result.OffsetOf(517, 768) + 2]);
            Assert.Equal(0, result.Pixels[result.OffsetOf(518, 767) + 2]);
            Assert.Equal(0, result.Pixels[result.OffsetOf(809, 1079) + 2]);
        }

        [Fact]
        public void UsesTheNativeBadgeWithoutResamplingOnTheReferenceCanvas()
        {
            // Resampling the badge on the canvas it was authored for would only lose detail.
            var game = GameWithCover();

            var outcome = Service().Apply(game, RemotePlayPlatform.None, regenerate: false);

            Assert.Empty(codec.ScaledDecodes);
            Assert.Null(outcome.Detail);
        }

        [Fact]
        public void ResamplesTheBadgeOnlyWhenTheCoverIsNotTheReferenceSize()
        {
            var game = GameWithCover(1620, 2160);

            Service(BadgeFitPolicy.Proportional).Apply(game, RemotePlayPlatform.None, regenerate: false);

            Assert.Contains("@522x564", Assert.Single(codec.ScaledDecodes));
        }

        [Fact]
        public void PlatformOverrideBeatsTheLedger()
        {
            var game = GameWithCover(platform: RemotePlayPlatform.Xbox);

            Service().Apply(game, RemotePlayPlatform.PlayStation, regenerate: false);

            Assert.Equal(RemotePlayPlatform.PlayStation, ledger.Get(game.Id).Platform);
        }

        // --------------------------------------------------------------------------- skips

        [Fact]
        public void SkipsAGameWithNoRecordedPlatform()
        {
            var game = GameWithCover(platform: RemotePlayPlatform.None);

            var outcome = Service().Apply(game, RemotePlayPlatform.None, regenerate: false);

            Assert.Equal(BadgeStatus.SkippedNoPlatform, outcome.Status);
            Assert.Empty(gateway.CoversSet);
        }

        [Fact]
        public void SkipsAGameWithNoCoverYet()
        {
            var game = GameWithCover();
            game.CoverImage = null;

            var outcome = Service().Apply(game, RemotePlayPlatform.None, regenerate: false);

            Assert.Equal(BadgeStatus.SkippedNoCover, outcome.Status);
            Assert.Empty(gateway.CoversSet);
        }

        [Theory]
        [InlineData("http://example.com/cover.jpg")]
        [InlineData("https://example.com/cover.jpg")]
        public void SkipsACoverThatIsStillARemoteUrl(string url)
        {
            // Metadata hasn't been downloaded into the database yet — there's no local file.
            var game = GameWithCover();
            game.CoverImage = url;

            var outcome = Service().Apply(game, RemotePlayPlatform.None, regenerate: false);

            Assert.Equal(BadgeStatus.SkippedNoCover, outcome.Status);
        }

        [Fact]
        public void SkipsACoverThatIsNotTheExpectedSizeUnderStrictPolicy()
        {
            var game = GameWithCover(600, 900);

            var outcome = Service().Apply(game, RemotePlayPlatform.None, regenerate: false);

            Assert.Equal(BadgeStatus.SkippedIneligibleCover, outcome.Status);
            Assert.Contains("600x900", outcome.Detail);
            Assert.Empty(gateway.CoversSet);
        }

        [Fact]
        public void ProportionalPolicyBadgesAnUnusualCoverAndSaysSo()
        {
            var game = GameWithCover(1620, 2160);

            var outcome = Service(BadgeFitPolicy.Proportional).Apply(game, RemotePlayPlatform.None, regenerate: false);

            Assert.Equal(BadgeStatus.Badged, outcome.Status);
            Assert.Contains("scaled", outcome.Detail);
            Assert.Equal(1620, codec.LastEncoded.Width);
        }

        // -------------------------------------------------------------------- idempotency

        [Fact]
        public void DoesNotBadgeTheSameGameTwice()
        {
            var game = GameWithCover();
            var service = Service();

            service.Apply(game, RemotePlayPlatform.None, regenerate: false);
            game.CoverImage = ledger.Get(game.Id).BadgedCoverDatabasePath;

            var second = service.Apply(game, RemotePlayPlatform.None, regenerate: false);

            Assert.Equal(BadgeStatus.SkippedAlreadyBadged, second.Status);
            Assert.Single(gateway.CoversSet);
            Assert.Single(codec.Encoded);
        }

        [Fact]
        public void RegenerateCompositesFromThePristineOriginalNotTheBadgedCover()
        {
            // Otherwise regeneration would stack a second badge on top of the first.
            var game = GameWithCover();
            var service = Service();

            service.Apply(game, RemotePlayPlatform.None, regenerate: false);
            var pristine = ledger.Get(game.Id).OriginalCoverFile;
            game.CoverImage = ledger.Get(game.Id).BadgedCoverDatabasePath;

            codec.Images[pristine] = codec.Images.First(kv => kv.Key.Contains("cover-")).Value;
            codec.Decoded.Clear();

            var second = service.Apply(game, RemotePlayPlatform.None, regenerate: true);

            Assert.Equal(BadgeStatus.Badged, second.Status);
            Assert.Contains(pristine, codec.Decoded);
            Assert.Equal(2, gateway.CoversSet.Count);
        }

        [Fact]
        public void BadgesTheNewCoverAfterTheArtworkIsReplaced()
        {
            // The reported bug: badge an entry, download a better cover, badge again — and the
            // old artwork came back. The preserved original outlived the cover it described,
            // so compositing onto it silently reverted the new one.
            var game = GameWithCover();
            var service = Service();

            service.Apply(game, RemotePlayPlatform.None, regenerate: false);
            var staleOriginal = ledger.Get(game.Id).OriginalCoverFile;

            // A new cover arrives — a metadata download, or a hand-picked match.
            var replacement = Path.Combine(root, "replacement.jpg");
            File.WriteAllText(replacement, "replacement-bytes");
            game.CoverImage = "bbb/replacement.jpg";
            gateway.FullPaths[game.CoverImage] = replacement;
            codec.Images[replacement] = OpaqueCover(810, 1080);
            codec.Decoded.Clear();

            var outcome = service.Apply(game, RemotePlayPlatform.None, regenerate: false);

            Assert.Equal(BadgeStatus.Badged, outcome.Status);
            Assert.Contains(replacement, codec.Decoded);
            Assert.DoesNotContain(staleOriginal, codec.Decoded);

            // ...and the replacement becomes the new pristine original for future switches.
            Assert.Equal("replacement-bytes", File.ReadAllText(ledger.Get(game.Id).OriginalCoverFile));
        }

        [Fact]
        public void StillUsesThePristineOriginalWhenTheBadgeIsStillOn()
        {
            // The counterpart: nothing replaced the cover, so regenerating must composite from
            // the clean original rather than stacking onto the badged one.
            var game = GameWithCover();
            var service = Service();

            service.Apply(game, RemotePlayPlatform.None, regenerate: false);
            var pristine = ledger.Get(game.Id).OriginalCoverFile;
            game.CoverImage = ledger.Get(game.Id).BadgedCoverDatabasePath;
            codec.Images[pristine] = OpaqueCover(810, 1080);
            codec.Decoded.Clear();

            var outcome = service.Apply(game, RemotePlayPlatform.None, regenerate: true);

            Assert.Equal(BadgeStatus.Badged, outcome.Status);
            Assert.Contains(pristine, codec.Decoded);
        }

        [Fact]
        public void RefusesToRegenerateWhenThePristineOriginalIsGone()
        {
            var game = GameWithCover();
            var service = Service();

            service.Apply(game, RemotePlayPlatform.None, regenerate: false);
            var record = ledger.Get(game.Id);
            game.CoverImage = record.BadgedCoverDatabasePath;
            File.Delete(record.OriginalCoverFile);

            var second = service.Apply(game, RemotePlayPlatform.None, regenerate: true);

            // Better to skip than to double-badge.
            Assert.Equal(BadgeStatus.SkippedNoCover, second.Status);
            Assert.Single(gateway.CoversSet);
        }

        // ------------------------------------------------------------ failure is non-destructive

        [Fact]
        public void AnEncodeFailureLeavesTheExistingCoverUntouched()
        {
            var game = GameWithCover();
            var originalCover = game.CoverImage;
            codec.EncodeError = new IOException("disk full");

            var outcome = Service().Apply(game, RemotePlayPlatform.None, regenerate: false);

            Assert.Equal(BadgeStatus.Failed, outcome.Status);
            Assert.Contains("disk full", outcome.Detail);
            Assert.Empty(gateway.Added);
            Assert.Empty(gateway.CoversSet);
            Assert.Equal(originalCover, game.CoverImage);
            Assert.Null(ledger.Get(game.Id).BadgedCoverDatabasePath);
        }

        [Fact]
        public void AFailedDatabaseAddDoesNotChangeTheCover()
        {
            var game = GameWithCover();
            gateway.AddFileReturnsNull = true;

            var outcome = Service().Apply(game, RemotePlayPlatform.None, regenerate: false);

            Assert.Equal(BadgeStatus.Failed, outcome.Status);
            Assert.Empty(gateway.CoversSet);
        }

        [Fact]
        public void AFailedCoverUpdateIsReportedNotSwallowed()
        {
            var game = GameWithCover();
            gateway.SetCoverError = new InvalidOperationException("game vanished");

            var outcome = Service().Apply(game, RemotePlayPlatform.None, regenerate: false);

            Assert.Equal(BadgeStatus.Failed, outcome.Status);
            Assert.Contains("game vanished", outcome.Detail);
        }

        [Fact]
        public void AMissingBadgeAssetFailsThatGameOnly()
        {
            var game = GameWithCover();
            assets.Paths.Clear();

            var outcome = Service().Apply(game, RemotePlayPlatform.None, regenerate: false);

            Assert.Equal(BadgeStatus.Failed, outcome.Status);
            Assert.Contains("badge asset", outcome.Detail);
            Assert.Empty(gateway.CoversSet);
        }

        [Fact]
        public void DoesNotLeaveTemporaryFilesBehind()
        {
            var game = GameWithCover();

            Service().Apply(game, RemotePlayPlatform.None, regenerate: false);

            var temp = Assert.Single(codec.Encoded);
            Assert.False(File.Exists(temp));
        }

        [Fact]
        public void EveryOutcomeIdentifiesItsGame()
        {
            var game = GameWithCover();

            var outcome = Service().Apply(game, RemotePlayPlatform.None, regenerate: false);

            Assert.Equal(game.Id, outcome.GameId);
            Assert.Equal("Halo Infinite", outcome.GameName);
        }

        // ------------------------------------------------------------------ switch / remove

        [Fact]
        public void RemovingABadgeRestoresTheOriginalCover()
        {
            var game = GameWithCover();
            var service = Service();
            service.Apply(game, RemotePlayPlatform.None, regenerate: false);
            game.CoverImage = ledger.Get(game.Id).BadgedCoverDatabasePath;

            var outcome = service.Remove(game);

            Assert.Equal(BadgeStatus.Badged, outcome.Status);
            Assert.Equal("badge removed", outcome.Detail);

            // The restored cover comes from the preserved pristine file, owned by this game.
            var restore = gateway.Added.Last();
            Assert.Equal(game.Id, restore.Value);
            Assert.Equal(ledger.Get(game.Id).OriginalCoverFile, restore.Key);
            Assert.Equal(2, gateway.CoversSet.Count);
        }

        [Fact]
        public void RemovingClearsTheRecordedBadgeAndPlatform()
        {
            var game = GameWithCover();
            var service = Service();
            service.Apply(game, RemotePlayPlatform.None, regenerate: false);
            game.CoverImage = ledger.Get(game.Id).BadgedCoverDatabasePath;

            service.Remove(game);

            var record = ledger.Get(game.Id);
            Assert.Null(record.BadgedCoverDatabasePath);
            Assert.Equal(RemotePlayPlatform.None, record.Platform);
        }

        [Fact]
        public void RemovingAnUnbadgedEntryIsANoOp()
        {
            var game = GameWithCover();

            var outcome = Service().Remove(game);

            Assert.Equal(BadgeStatus.SkippedAlreadyBadged, outcome.Status);
            Assert.Empty(gateway.CoversSet);
        }

        [Fact]
        public void RemovingFailsCleanlyWhenTheOriginalIsGone()
        {
            var game = GameWithCover();
            var service = Service();
            service.Apply(game, RemotePlayPlatform.None, regenerate: false);
            game.CoverImage = ledger.Get(game.Id).BadgedCoverDatabasePath;
            File.Delete(ledger.Get(game.Id).OriginalCoverFile);

            var outcome = service.Remove(game);

            Assert.Equal(BadgeStatus.Failed, outcome.Status);
            Assert.Contains("no longer available", outcome.Detail);
            Assert.Single(gateway.CoversSet);
        }

        [Fact]
        public void SwitchingPlatformCompositesFromThePristineOriginal()
        {
            // Otherwise switching Xbox to PlayStation would stack a second badge on the first.
            var game = GameWithCover(platform: RemotePlayPlatform.Xbox);
            var service = Service();
            service.Apply(game, RemotePlayPlatform.Xbox, regenerate: false);

            var pristine = ledger.Get(game.Id).OriginalCoverFile;
            game.CoverImage = ledger.Get(game.Id).BadgedCoverDatabasePath;
            codec.Images[pristine] = codec.Images.First(kv => kv.Key.Contains("cover-")).Value;
            codec.Decoded.Clear();

            var outcome = service.Apply(game, RemotePlayPlatform.PlayStation, regenerate: true);

            Assert.Equal(BadgeStatus.Badged, outcome.Status);
            Assert.Contains(pristine, codec.Decoded);
            Assert.Equal(RemotePlayPlatform.PlayStation, ledger.Get(game.Id).Platform);
        }

        // ------------------------------------------------------------------------ platforms

        [Theory]
        [InlineData(RemotePlayPlatform.Xbox)]
        [InlineData(RemotePlayPlatform.PlayStation)]
        [InlineData(RemotePlayPlatform.GeForceNow)]
        [InlineData(RemotePlayPlatform.AmazonLuna)]
        public void BadgesEverySupportedPlatform(RemotePlayPlatform platform)
        {
            var game = GameWithCover(platform: platform);

            var outcome = Service().Apply(game, RemotePlayPlatform.None, regenerate: false);

            Assert.Equal(BadgeStatus.Badged, outcome.Status);
            Assert.Equal(platform, ledger.Get(game.Id).Platform);
        }

        [Fact]
        public void EverySupportedPlatformHasAShippedBadgeFile()
        {
            // A platform with no asset would fail at badge time rather than compile time.
            foreach (var platform in RemotePlayPlatforms.All)
            {
                Assert.False(
                    string.IsNullOrEmpty(RemotePlayPlatforms.BadgeFileName(platform)),
                    $"{platform} has no badge file mapped");
            }

            Assert.Null(RemotePlayPlatforms.BadgeFileName(RemotePlayPlatform.None));
        }

        [Fact]
        public void EverySupportedPlatformHasADisplayName()
        {
            foreach (var platform in RemotePlayPlatforms.All)
            {
                var name = RemotePlayPlatforms.DisplayName(platform);
                Assert.False(string.IsNullOrWhiteSpace(name));
                Assert.NotEqual("No badge", name);
            }
        }

        [Fact]
        public void RejectsANullGame()
        {
            Assert.Throws<ArgumentNullException>(() => Service().Apply(null, RemotePlayPlatform.Xbox, false));
            Assert.Throws<ArgumentNullException>(() => Service().Remove(null));
        }
    }
}

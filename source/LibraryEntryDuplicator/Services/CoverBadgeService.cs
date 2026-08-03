using System;
using System.IO;
using Playnite.SDK.Models;
using LibraryEntryDuplicator.Models;

namespace LibraryEntryDuplicator.Services
{
    /// <summary>
    /// Composites a Remote Play badge onto a game's cover and saves the result as media owned
    /// by that game.
    /// </summary>
    /// <remarks>
    /// Ordering here is deliberate and load-bearing. Nothing about the game is mutated until
    /// the derived JPEG has been written and successfully added to the database, so any
    /// failure leaves the existing cover exactly as it was. The pristine original is preserved
    /// first, because Playnite deletes the previous cover file the instant CoverImage changes.
    /// </remarks>
    public class CoverBadgeService
    {
        /// <summary>Matches the validated poster assets — visually lossless, reasonable size.</summary>
        public const int JpegQuality = 92;

        private readonly IImageCodec codec;
        private readonly ICoverMediaGateway media;
        private readonly IBadgeLedger ledger;
        private readonly IBadgeAssetProvider assets;
        private readonly string originalsDirectory;

        public BadgeFitPolicy FitPolicy { get; set; } = BadgeFitPolicy.Strict;

        public CoverBadgeService(
            IImageCodec codec,
            ICoverMediaGateway media,
            IBadgeLedger ledger,
            IBadgeAssetProvider assets,
            string originalsDirectory)
        {
            this.codec = codec;
            this.media = media;
            this.ledger = ledger;
            this.assets = assets;
            this.originalsDirectory = originalsDirectory;
        }

        /// <summary>
        /// Badges one game's cover.
        /// </summary>
        /// <param name="game">The game to process.</param>
        /// <param name="platformOverride">
        /// Platform to use instead of the one recorded in the ledger. <see cref="RemotePlayPlatform.None"/>
        /// falls back to the ledger.
        /// </param>
        /// <param name="regenerate">
        /// Re-badge from the pristine original even if this game has already been processed.
        /// </param>
        public BadgeOutcome Apply(Game game, RemotePlayPlatform platformOverride, bool regenerate)
        {
            if (game == null)
            {
                throw new ArgumentNullException(nameof(game));
            }

            var record = ledger.Get(game.Id);
            var platform = platformOverride != RemotePlayPlatform.None
                ? platformOverride
                : record?.Platform ?? RemotePlayPlatform.None;

            if (platform == RemotePlayPlatform.None)
            {
                return Skip(game, BadgeStatus.SkippedNoPlatform, "no Remote Play platform recorded for this game");
            }

            var alreadyBadged = record?.BadgedCoverDatabasePath != null &&
                                string.Equals(record.BadgedCoverDatabasePath, game.CoverImage, StringComparison.OrdinalIgnoreCase);
            if (alreadyBadged && !regenerate)
            {
                return Skip(game, BadgeStatus.SkippedAlreadyBadged, "already badged");
            }

            // Prefer the pristine original: compositing onto an already-badged cover would
            // stack a second badge on top of the first.
            var sourcePath = ResolveSourceCover(game, record, alreadyBadged, out var sourceIsPristine);
            if (sourcePath == null)
            {
                return Skip(game, BadgeStatus.SkippedNoCover, "no local cover to badge");
            }

            var badgePath = assets.GetBadgePath(platform);
            if (string.IsNullOrEmpty(badgePath))
            {
                return Fail(game, $"no badge asset available for {RemotePlayPlatforms.DisplayName(platform)}");
            }

            try
            {
                var cover = codec.Decode(sourcePath);

                var placement = CoverBadgeGeometry.Resolve(cover.Width, cover.Height, FitPolicy);
                if (!placement.IsEligible)
                {
                    return Skip(game, BadgeStatus.SkippedIneligibleCover, placement.Reason);
                }

                // Preserve the untouched original before anything can replace it.
                var preserved = sourceIsPristine
                    ? sourcePath
                    : PreserveOriginal(game.Id, sourcePath);

                var badge = placement.IsNativeSize
                    ? codec.Decode(badgePath)
                    : codec.DecodeScaled(badgePath, placement.Width, placement.Height);

                AlphaCompositor.Over(cover, badge, placement.X, placement.Y);

                var temp = Path.Combine(Path.GetTempPath(), $"rpd-{game.Id:N}-{platform}.jpg");
                try
                {
                    codec.EncodeJpeg(cover, temp, JpegQuality);

                    // Only now is anything about the game touched.
                    var newCover = media.AddFile(temp, game.Id);
                    if (string.IsNullOrEmpty(newCover))
                    {
                        return Fail(game, "the badged cover could not be added to the database");
                    }

                    media.SetCover(game.Id, newCover);

                    ledger.Save(new BadgeRecord
                    {
                        GameId = game.Id,
                        Platform = platform,
                        OriginalCoverFile = preserved,
                        BadgedCoverDatabasePath = newCover
                    });

                    return new BadgeOutcome
                    {
                        GameId = game.Id,
                        GameName = game.Name,
                        Status = BadgeStatus.Badged,
                        Detail = placement.IsNativeSize
                            ? null
                            : $"badge scaled to {placement.Width}x{placement.Height} for a {cover.Width}x{cover.Height} cover"
                    };
                }
                finally
                {
                    TryDelete(temp);
                }
            }
            catch (Exception ex)
            {
                return Fail(game, ex.Message);
            }
        }

        /// <summary>
        /// Puts a badged game back to its original unbadged cover.
        /// </summary>
        /// <remarks>
        /// Only possible because the pristine original is preserved at badge time — Playnite
        /// deletes the previous cover file whenever CoverImage changes, so without that copy
        /// the unbadged artwork would be long gone.
        /// </remarks>
        public BadgeOutcome Remove(Game game)
        {
            if (game == null)
            {
                throw new ArgumentNullException(nameof(game));
            }

            var record = ledger.Get(game.Id);
            if (record == null || string.IsNullOrEmpty(record.BadgedCoverDatabasePath))
            {
                return Skip(game, BadgeStatus.SkippedAlreadyBadged, "no badge to remove");
            }

            if (string.IsNullOrEmpty(record.OriginalCoverFile) || !File.Exists(record.OriginalCoverFile))
            {
                return Fail(game, "the original unbadged cover is no longer available");
            }

            try
            {
                var restored = media.AddFile(record.OriginalCoverFile, game.Id);
                if (string.IsNullOrEmpty(restored))
                {
                    return Fail(game, "the original cover could not be restored");
                }

                media.SetCover(game.Id, restored);

                record.BadgedCoverDatabasePath = null;
                record.Platform = RemotePlayPlatform.None;
                ledger.Save(record);

                return new BadgeOutcome
                {
                    GameId = game.Id,
                    GameName = game.Name,
                    Status = BadgeStatus.Badged,
                    Detail = "badge removed"
                };
            }
            catch (Exception ex)
            {
                return Fail(game, ex.Message);
            }
        }

        /// <summary>
        /// Picks the image to composite onto: the preserved original when we have one,
        /// otherwise the game's current cover.
        /// </summary>
        private string ResolveSourceCover(Game game, BadgeRecord record, bool alreadyBadged, out bool isPristine)
        {
            isPristine = false;

            // The preserved original is only valid while the game still wears the badge that
            // was made from it. Once the cover has changed — a metadata download, a manual
            // pick, anything — that original describes an image the user has replaced, and
            // compositing onto it would quietly restore the old artwork. Only trust it when
            // the current cover is still the badged one this add-on produced.
            if (alreadyBadged)
            {
                if (!string.IsNullOrEmpty(record?.OriginalCoverFile) && File.Exists(record.OriginalCoverFile))
                {
                    isPristine = true;
                    return record.OriginalCoverFile;
                }

                // Regenerating, but the pristine copy is gone. Re-badging the badged cover
                // would double up, so refuse rather than produce a wrong image.
                return null;
            }

            if (string.IsNullOrWhiteSpace(game.CoverImage))
            {
                return null;
            }

            // A cover still pointing at an http URL hasn't been downloaded into the database
            // yet, so there's no local file to composite onto.
            if (game.CoverImage.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                game.CoverImage.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var full = media.GetFullPath(game.CoverImage);
            return !string.IsNullOrEmpty(full) && File.Exists(full) ? full : null;
        }

        /// <summary>
        /// Copies the unbadged cover into plugin user data, where extension updates and
        /// Playnite's own media lifecycle can't reach it.
        /// </summary>
        private string PreserveOriginal(Guid gameId, string sourcePath)
        {
            Directory.CreateDirectory(originalsDirectory);

            var extension = Path.GetExtension(sourcePath);
            if (string.IsNullOrEmpty(extension))
            {
                extension = ".jpg";
            }

            var target = Path.Combine(originalsDirectory, gameId.ToString("N") + extension);
            File.Copy(sourcePath, target, true);
            return target;
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // A leftover temp file is not worth failing or reporting over.
            }
        }

        private static BadgeOutcome Skip(Game game, BadgeStatus status, string detail)
        {
            return new BadgeOutcome { GameId = game.Id, GameName = game.Name, Status = status, Detail = detail };
        }

        private static BadgeOutcome Fail(Game game, string detail)
        {
            return new BadgeOutcome { GameId = game.Id, GameName = game.Name, Status = BadgeStatus.Failed, Detail = detail };
        }
    }
}

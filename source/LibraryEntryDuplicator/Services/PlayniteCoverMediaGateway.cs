using System;
using Playnite.SDK;

namespace LibraryEntryDuplicator.Services
{
    /// <summary>
    /// <see cref="ICoverMediaGateway"/> over the live Playnite database.
    /// </summary>
    public class PlayniteCoverMediaGateway : ICoverMediaGateway
    {
        private readonly IPlayniteAPI api;
        private readonly ILogger logger;

        public PlayniteCoverMediaGateway(IPlayniteAPI api, ILogger logger)
        {
            this.api = api;
            this.logger = logger;
        }

        public string GetFullPath(string databasePath)
        {
            if (string.IsNullOrWhiteSpace(databasePath))
            {
                return null;
            }

            try
            {
                return api.Database.GetFullFilePath(databasePath);
            }
            catch (Exception ex)
            {
                logger?.Error(ex, $"Could not resolve media path '{databasePath}'.");
                return null;
            }
        }

        public string AddFile(string sourcePath, Guid gameId)
        {
            return api.Database.AddFile(sourcePath, gameId);
        }

        /// <summary>
        /// Points the game at its new cover.
        /// </summary>
        /// <remarks>
        /// Re-reads the game from the database rather than mutating a caller-held instance,
        /// so this can't write back a stale snapshot of the rest of the record.
        ///
        /// It then writes to a <em>copy</em>, because the instance the database hands out is
        /// the one Playnite's UI is data-bound to. Setting a property on it from a background
        /// thread raises PropertyChanged across threads and corrupts the library view's
        /// ListCollectionView, which then throws on the next click. Playnite's own metadata
        /// downloader clones for the same reason.
        ///
        /// Playnite deletes the previously referenced cover file as part of Update — correct
        /// here, since the unbadged original has already been preserved in plugin user data.
        /// </remarks>
        public void SetCover(Guid gameId, string coverDatabasePath)
        {
            var game = api.Database.Games.Get(gameId);
            if (game == null)
            {
                throw new InvalidOperationException($"Game {gameId} is no longer in the database.");
            }

            var update = game.GetCopy();
            update.CoverImage = coverDatabasePath;
            api.Database.Games.Update(update);
        }
    }
}

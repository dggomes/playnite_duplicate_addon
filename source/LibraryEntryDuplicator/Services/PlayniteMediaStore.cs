using System;
using Playnite.SDK;

namespace LibraryEntryDuplicator.Services
{
    /// <summary>
    /// <see cref="IMediaStore"/> backed by Playnite's database.
    /// </summary>
    public class PlayniteMediaStore : IMediaStore
    {
        private readonly IGameDatabaseAPI database;
        private readonly ILogger logger;

        public PlayniteMediaStore(IGameDatabaseAPI database, ILogger logger)
        {
            this.database = database;
            this.logger = logger;
        }

        /// <inheritdoc />
        /// <remarks>
        /// Never share a media path between two games. Playnite scopes media under
        /// <c>files\{gameId}\</c>, and <c>GamesCollection.Remove</c> and <c>Update</c> both
        /// physically delete the file at the old path — so a shared path means deleting or
        /// re-covering one game destroys the other's artwork. Every clone gets its own file.
        /// </remarks>
        public string CopyToGame(string databasePath, Guid targetGameId)
        {
            if (string.IsNullOrWhiteSpace(databasePath))
            {
                return null;
            }

            // BackgroundImage legitimately holds raw HTTP URLs. Those aren't database-owned
            // files, so pass them straight through: AddFile would throw FileNotFoundException
            // and GetFullFilePath would happily Path.Combine them into nonsense.
            if (databasePath.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                databasePath.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                return databasePath;
            }

            try
            {
                var fullPath = database.GetFullFilePath(databasePath);
                return database.AddFile(fullPath, targetGameId);
            }
            catch (Exception ex)
            {
                // A missing source image shouldn't abort creating the game. Losing artwork is
                // recoverable by a metadata download; losing the entry isn't.
                logger?.Error(ex, $"Failed to copy media '{databasePath}' to game {targetGameId}.");
                return null;
            }
        }
    }
}

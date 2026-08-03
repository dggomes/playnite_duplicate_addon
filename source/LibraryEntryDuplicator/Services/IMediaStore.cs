using System;

namespace LibraryEntryDuplicator.Services
{
    /// <summary>
    /// Gives a cloned game its own physical copy of an image.
    /// </summary>
    /// <remarks>
    /// Abstracted so <see cref="GameCloneService"/> can be unit-tested without a Playnite
    /// runtime.
    /// </remarks>
    public interface IMediaStore
    {
        /// <summary>
        /// Copies the image at <paramref name="databasePath"/> into
        /// <paramref name="targetGameId"/>'s own media folder and returns the new database
        /// path, or null if there was nothing to copy.
        /// </summary>
        string CopyToGame(string databasePath, Guid targetGameId);
    }
}

using System;
using System.Linq;
using Playnite.SDK;
using Playnite.SDK.Models;

namespace LibraryEntryDuplicator.Services
{
    /// <summary>
    /// Finds library reference objects by name, creating them only when missing.
    /// </summary>
    public class ReferenceService : IReferenceResolver
    {
        private readonly IGameDatabase database;

        public ReferenceService(IGameDatabase database)
        {
            this.database = database;
        }

        public Guid EnsureTag(string name)
        {
            return Ensure(name, () => database.Tags.FirstOrDefault(
                t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase))?.Id,
                () => database.Tags.Add(name)?.Id);
        }

        public Guid EnsureSource(string name)
        {
            return Ensure(name, () => database.Sources.FirstOrDefault(
                s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase))?.Id,
                () => database.Sources.Add(name)?.Id);
        }

        public Guid EnsurePlatform(string name)
        {
            return Ensure(name, () => database.Platforms.FirstOrDefault(
                p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))?.Id,
                () => database.Platforms.Add(name)?.Id);
        }

        /// <summary>
        /// Look up by name first so existing library objects are reused rather than
        /// duplicated; only create when there's genuinely no match.
        /// </summary>
        private static Guid Ensure(string name, Func<Guid?> find, Func<Guid?> create)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return Guid.Empty;
            }

            return find() ?? create() ?? Guid.Empty;
        }
    }
}

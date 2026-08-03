using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Playnite.SDK;
using Playnite.SDK.Data;
using LibraryEntryDuplicator.Models;

namespace LibraryEntryDuplicator.Services
{
    /// <summary>
    /// File-backed <see cref="IBadgeLedger"/>, stored in the plugin's user-data directory.
    /// </summary>
    /// <remarks>
    /// User data, not the install directory — extension install and update replace the latter,
    /// which would lose every pristine original and make regeneration impossible.
    /// </remarks>
    public class BadgeLedger : IBadgeLedger
    {
        private readonly string path;
        private readonly ILogger logger;
        private readonly object gate = new object();
        private Dictionary<Guid, BadgeRecord> records;

        public BadgeLedger(string path, ILogger logger)
        {
            this.path = path;
            this.logger = logger;
        }

        public BadgeRecord Get(Guid gameId)
        {
            lock (gate)
            {
                Load();
                return records.TryGetValue(gameId, out var record) ? record : null;
            }
        }

        public void Save(BadgeRecord record)
        {
            if (record == null)
            {
                throw new ArgumentNullException(nameof(record));
            }

            lock (gate)
            {
                Load();
                records[record.GameId] = record;
                Persist();
            }
        }

        public void Remove(Guid gameId)
        {
            lock (gate)
            {
                Load();
                if (records.Remove(gameId))
                {
                    Persist();
                }
            }
        }

        public void SetPlatform(Guid gameId, RemotePlayPlatform platform)
        {
            lock (gate)
            {
                Load();
                if (records.TryGetValue(gameId, out var existing))
                {
                    existing.Platform = platform;
                }
                else
                {
                    records[gameId] = new BadgeRecord { GameId = gameId, Platform = platform };
                }

                Persist();
            }
        }

        private void Load()
        {
            if (records != null)
            {
                return;
            }

            records = new Dictionary<Guid, BadgeRecord>();

            try
            {
                if (!File.Exists(path))
                {
                    return;
                }

                var stored = Serialization.FromJson<List<BadgeRecord>>(File.ReadAllText(path));
                if (stored == null)
                {
                    return;
                }

                foreach (var record in stored.Where(r => r != null && r.GameId != Guid.Empty))
                {
                    records[record.GameId] = record;
                }
            }
            catch (Exception ex)
            {
                // A corrupt ledger costs idempotency, not data. Start clean rather than
                // breaking every badge operation.
                logger?.Error(ex, $"Could not read the badge ledger at '{path}'. Starting empty.");
                records = new Dictionary<Guid, BadgeRecord>();
            }
        }

        private void Persist()
        {
            try
            {
                var directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllText(path, Serialization.ToJson(records.Values.ToList(), true));
            }
            catch (Exception ex)
            {
                logger?.Error(ex, $"Could not write the badge ledger at '{path}'.");
            }
        }
    }

    /// <summary>
    /// Resolves badge assets shipped alongside the extension, with optional per-platform
    /// overrides from settings.
    /// </summary>
    /// <remarks>
    /// The shipped images carry third-party trademarks owned by Microsoft and Sony, and are
    /// not covered by this project's licence — see NOTICE.md. The override path is checked
    /// first precisely so users and redistributors can substitute their own artwork without
    /// touching any code.
    /// </remarks>
    public class BadgeAssetProvider : IBadgeAssetProvider
    {
        private readonly string resourcesDirectory;
        private readonly Func<RemotePlayPlatform, string> overrideLookup;

        public BadgeAssetProvider(string resourcesDirectory, Func<RemotePlayPlatform, string> overrideLookup = null)
        {
            this.resourcesDirectory = resourcesDirectory;
            this.overrideLookup = overrideLookup;
        }

        public string GetBadgePath(RemotePlayPlatform platform)
        {
            var configured = overrideLookup?.Invoke(platform);
            if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured))
            {
                return configured;
            }

            var fileName = FileNameFor(platform);
            if (fileName == null)
            {
                return null;
            }

            var shipped = Path.Combine(resourcesDirectory, fileName);
            return File.Exists(shipped) ? shipped : null;
        }

        public static string FileNameFor(RemotePlayPlatform platform)
        {
            switch (platform)
            {
                case RemotePlayPlatform.Xbox: return "XB_RemotePlay.png";
                case RemotePlayPlatform.PlayStation: return "PS_RemotePlay.png";
                default: return null;
            }
        }
    }
}

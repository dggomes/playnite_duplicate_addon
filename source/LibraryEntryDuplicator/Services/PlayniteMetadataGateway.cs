using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using Playnite.SDK;
using Playnite.SDK.Models;
using Playnite.SDK.Plugins;

namespace LibraryEntryDuplicator.Services
{
    /// <summary>
    /// Wraps one installed <see cref="MetadataPlugin"/>.
    /// </summary>
    public class PlayniteMetadataProviderSource : IMetadataProviderSource
    {
        private readonly MetadataPlugin plugin;
        private readonly ILogger logger;

        public PlayniteMetadataProviderSource(MetadataPlugin plugin, ILogger logger)
        {
            this.plugin = plugin;
            this.logger = logger;
        }

        public string Name => plugin.Name;

        public OnDemandMetadataProvider CreateProvider(Game game, bool background)
        {
            try
            {
                // background: true matches on name alone and silently gives up when it can't.
                // false lets the provider show its own match picker, which is modal — only
                // ever passed from the UI thread.
                return plugin.GetMetadataProvider(new MetadataRequestOptions(game, background));
            }
            catch (Exception ex)
            {
                logger?.Error(ex, $"Metadata provider '{plugin.Name}' failed to start for \"{game.Name}\".");
                return null;
            }
        }

        /// <summary>
        /// Every enabled metadata extension, in load order.
        /// </summary>
        /// <remarks>
        /// This includes Playnite's built-in IGDB provider — built-ins are loaded through the
        /// same <c>ExtensionFactory</c> path as user extensions and land in the same
        /// <c>Addons.Plugins</c> list.
        ///
        /// Must be called on demand, never from the plugin constructor. Built-ins are scanned
        /// last, so a plugin enumerating this list while it is itself being constructed would
        /// see an incomplete set — quite possibly one without IGDB in it.
        /// </remarks>
        public static List<IMetadataProviderSource> Discover(IPlayniteAPI api, ILogger logger)
        {
            try
            {
                var sources = api.Addons.Plugins
                    .OfType<MetadataPlugin>()
                    .Select(p => (IMetadataProviderSource)new PlayniteMetadataProviderSource(p, logger))
                    .ToList();

                if (sources.Count == 0)
                {
                    logger?.Warn(
                        $"No metadata providers found. Addons.Plugins held {api.Addons.Plugins.Count} " +
                        "plugin(s), none of them a MetadataPlugin. Is the IGDB Metadata extension disabled?");
                }
                else
                {
                    logger?.Info($"Metadata providers: {string.Join(", ", sources.Select(s => s.Name))}");
                }

                return sources;
            }
            catch (Exception ex)
            {
                logger?.Error(ex, "Could not enumerate metadata plugins.");
                return new List<IMetadataProviderSource>();
            }
        }
    }

    /// <summary>
    /// <see cref="IMetadataGateway"/> over the live Playnite database.
    /// </summary>
    public class PlayniteMetadataGateway : IMetadataGateway
    {
        private readonly IPlayniteAPI api;
        private readonly ILogger logger;

        public PlayniteMetadataGateway(IPlayniteAPI api, ILogger logger)
        {
            this.api = api;
            this.logger = logger;
        }

        /// <summary>
        /// Stores a provider's image as media owned by the game.
        /// </summary>
        /// <remarks>
        /// A <see cref="MetadataFile"/> arrives as raw bytes, a local path, or a URL. All three
        /// end up copied into the game's own media folder — never referenced in place — so the
        /// resulting file follows the same ownership rule as everything else this add-on
        /// writes, and cover badging has a local file to composite onto.
        /// </remarks>
        public string SaveImage(MetadataFile file, Guid gameId)
        {
            if (file == null)
            {
                return null;
            }

            string temp = null;
            try
            {
                if (file.HasContent)
                {
                    temp = Path.Combine(Path.GetTempPath(), $"rpd-meta-{Guid.NewGuid():N}{Extension(file.FileName, file.Path)}");
                    File.WriteAllBytes(temp, file.Content);
                    return api.Database.AddFile(temp, gameId);
                }

                if (string.IsNullOrWhiteSpace(file.Path))
                {
                    return null;
                }

                if (file.Path.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                    file.Path.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    temp = Download(file.Path);
                    return temp == null ? null : api.Database.AddFile(temp, gameId);
                }

                return File.Exists(file.Path) ? api.Database.AddFile(file.Path, gameId) : null;
            }
            catch (Exception ex)
            {
                logger?.Error(ex, $"Could not store metadata image for game {gameId}.");
                return null;
            }
            finally
            {
                if (temp != null)
                {
                    try
                    {
                        if (File.Exists(temp))
                        {
                            File.Delete(temp);
                        }
                    }
                    catch
                    {
                        // Leftover temp file isn't worth reporting.
                    }
                }
            }
        }

        private string Download(string url)
        {
            // .NET Framework 4.6.2 defaults to protocols most image CDNs no longer accept.
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;

            var target = Path.Combine(Path.GetTempPath(), $"rpd-meta-{Guid.NewGuid():N}{Extension(null, url)}");
            using (var client = new WebClient())
            {
                client.Headers.Add(HttpRequestHeader.UserAgent, "LibraryEntryDuplicator");
                client.DownloadFile(url, target);
            }

            return File.Exists(target) ? target : null;
        }

        private static string Extension(string fileName, string path)
        {
            foreach (var candidate in new[] { fileName, path })
            {
                if (string.IsNullOrWhiteSpace(candidate))
                {
                    continue;
                }

                try
                {
                    var trimmed = candidate.Split('?')[0];
                    var extension = Path.GetExtension(trimmed);
                    if (!string.IsNullOrEmpty(extension) && extension.Length <= 5)
                    {
                        return extension;
                    }
                }
                catch (ArgumentException)
                {
                    // Invalid path characters — fall through to the default.
                }
            }

            return ".jpg";
        }

        public List<Guid> Resolve(MetadataCollection collection, IEnumerable<MetadataProperty> properties)
        {
            var list = properties?.ToList();
            if (list == null || list.Count == 0)
            {
                return new List<Guid>();
            }

            try
            {
                // Playnite's own conversion: matches existing library objects by name and
                // creates only what's genuinely missing.
                switch (collection)
                {
                    case MetadataCollection.Genres: return Ids(api.Database.Genres.Add(list));
                    case MetadataCollection.Developers: return Ids(api.Database.Companies.Add(list));
                    case MetadataCollection.Publishers: return Ids(api.Database.Companies.Add(list));
                    case MetadataCollection.Features: return Ids(api.Database.Features.Add(list));
                    case MetadataCollection.Tags: return Ids(api.Database.Tags.Add(list));
                    case MetadataCollection.AgeRatings: return Ids(api.Database.AgeRatings.Add(list));
                    case MetadataCollection.Series: return Ids(api.Database.Series.Add(list));
                    case MetadataCollection.Regions: return Ids(api.Database.Regions.Add(list));
                    default: return new List<Guid>();
                }
            }
            catch (Exception ex)
            {
                logger?.Error(ex, $"Could not resolve {collection} metadata properties.");
                return new List<Guid>();
            }
        }

        private static List<Guid> Ids<T>(IEnumerable<T> items) where T : DatabaseObject
        {
            return items?.Where(i => i != null).Select(i => i.Id).Distinct().ToList() ?? new List<Guid>();
        }

        public void UpdateGame(Game game)
        {
            api.Database.Games.Update(game);
        }
    }
}

using System.Collections.Generic;
using Playnite.SDK;
using Playnite.SDK.Plugins;

namespace RemotePlayDuplicator.Models
{
    /// <summary>
    /// Persisted plugin settings.
    /// </summary>
    public class RemotePlayDuplicatorSettings
    {
        public CopyRules SingleDuplicateDefaults { get; set; } = CopyRules.SingleDuplicateDefaults();

        public CopyRules BulkRemoteDefaults { get; set; } = CopyRules.BulkRemoteDefaults();

        /// <summary>Warn before creating a game whose name already exists in the library.</summary>
        public bool WarnWhenNameExists { get; set; } = true;

        /// <summary>Select the created entries in library view once a run finishes.</summary>
        public bool SelectCreatedGames { get; set; } = true;

        /// <summary>
        /// After creating entries, fill in their metadata using the installed metadata
        /// extensions.
        /// </summary>
        public bool AutoDownloadMetadata { get; set; } = true;

        /// <summary>
        /// After metadata, badge the covers — only when a Remote Play platform was chosen.
        /// </summary>
        public bool AutoApplyBadges { get; set; } = true;

        /// <summary>
        /// How to handle covers that aren't the reference 810x1080 canvas. Strict by default —
        /// skip and report rather than guess at an unfamiliar image.
        /// </summary>
        public BadgeFitPolicy BadgeFitPolicy { get; set; } = BadgeFitPolicy.Strict;

        /// <summary>Optional path overriding the shipped Xbox badge.</summary>
        public string XboxBadgePath { get; set; }

        /// <summary>Optional path overriding the shipped PlayStation badge.</summary>
        public string PlayStationBadgePath { get; set; }

        public string GetBadgeOverride(RemotePlayPlatform platform)
        {
            switch (platform)
            {
                case RemotePlayPlatform.Xbox: return XboxBadgePath;
                case RemotePlayPlatform.PlayStation: return PlayStationBadgePath;
                default: return null;
            }
        }

        public RemotePlayDuplicatorSettings Copy()
        {
            return new RemotePlayDuplicatorSettings
            {
                SingleDuplicateDefaults = SingleDuplicateDefaults?.Clone(),
                BulkRemoteDefaults = BulkRemoteDefaults?.Clone(),
                WarnWhenNameExists = WarnWhenNameExists,
                SelectCreatedGames = SelectCreatedGames,
                AutoDownloadMetadata = AutoDownloadMetadata,
                AutoApplyBadges = AutoApplyBadges,
                BadgeFitPolicy = BadgeFitPolicy,
                XboxBadgePath = XboxBadgePath,
                PlayStationBadgePath = PlayStationBadgePath
            };
        }
    }

    /// <summary>
    /// Settings view model. Playnite calls Begin/End/CancelEdit around the settings UI.
    /// </summary>
    public class SettingsViewModel : ObservableObject, ISettings
    {
        private readonly Plugin plugin;
        private RemotePlayDuplicatorSettings editing;

        private RemotePlayDuplicatorSettings settings;
        public RemotePlayDuplicatorSettings Settings
        {
            get { return settings; }
            set
            {
                settings = value;
                OnPropertyChanged();
            }
        }

        public SettingsViewModel(Plugin plugin)
        {
            this.plugin = plugin;
            Settings = plugin.LoadPluginSettings<RemotePlayDuplicatorSettings>()
                       ?? new RemotePlayDuplicatorSettings();
        }

        public void BeginEdit()
        {
            // A snapshot, not a reference — the settings view mutates the live object in
            // place, so holding a reference here would make Cancel a no-op.
            editing = Settings.Copy();
        }

        public void CancelEdit()
        {
            Settings = editing;
        }

        public void EndEdit()
        {
            plugin.SavePluginSettings(Settings);
        }

        public bool VerifySettings(out List<string> errors)
        {
            errors = new List<string>();
            return true;
        }
    }
}

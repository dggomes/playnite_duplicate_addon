using System.Collections.Generic;
using Playnite.SDK;
using Playnite.SDK.Plugins;

namespace LibraryEntryDuplicator.Models
{
    /// <summary>
    /// Persisted plugin settings.
    /// </summary>
    public class DuplicatorSettings
    {
        public CopyRules ExactCopyDefaults { get; set; } = CopyRules.ExactCopyDefaults();

        public CopyRules DistinctEntryDefaults { get; set; } = CopyRules.DistinctEntryDefaults();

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
        /// Which matching mode the create dialogs start on.
        /// </summary>
        public FinishMode DefaultFinishMode { get; set; } = FinishMode.PickMatches;

        /// <summary>
        /// Tags added to entries that carry a Remote Play badge. Comma-separated; blank
        /// disables it.
        /// </summary>
        /// <remarks>
        /// Applied per entry, driven by that row's badge — so a plain duplicate never picks up
        /// a cloud-gaming tag it has no business having, and a badged one gets tagged without
        /// anyone having to remember. Tags typed into the dialog apply to every row regardless.
        /// </remarks>
        public string RemotePlayTag { get; set; } = "Remote Play";

        /// <summary>
        /// Also tag with the specific service, e.g. "Xbox Remote Play", alongside
        /// <see cref="RemotePlayTag"/>. Useful for filtering one service out from another.
        /// </summary>
        public bool TagWithPlatformName { get; set; }

        /// <summary>
        /// How to handle covers that aren't the reference 810x1080 canvas.
        /// </summary>
        /// <remarks>
        /// Proportional by default. Strict was the original choice, made before there was any
        /// real data — in practice metadata providers return covers in a spread of sizes, and
        /// strict silently skipped about half of a typical batch. Scaling by cover width keeps
        /// the badge's aspect ratio and its bottom-right anchoring, which looks right at any
        /// size, so refusing to badge is the worse trade.
        /// </remarks>
        public BadgeFitPolicy BadgeFitPolicy { get; set; } = BadgeFitPolicy.Proportional;

        /// <summary>Optional path overriding the shipped Xbox badge.</summary>
        public string XboxBadgePath { get; set; }

        /// <summary>Optional path overriding the shipped PlayStation badge.</summary>
        public string PlayStationBadgePath { get; set; }

        /// <summary>Optional path overriding the shipped GeForce NOW badge.</summary>
        public string GeForceNowBadgePath { get; set; }

        /// <summary>Optional path overriding the shipped Amazon Luna badge.</summary>
        public string AmazonLunaBadgePath { get; set; }

        public string GetBadgeOverride(RemotePlayPlatform platform)
        {
            switch (platform)
            {
                case RemotePlayPlatform.Xbox: return XboxBadgePath;
                case RemotePlayPlatform.PlayStation: return PlayStationBadgePath;
                case RemotePlayPlatform.GeForceNow: return GeForceNowBadgePath;
                case RemotePlayPlatform.AmazonLuna: return AmazonLunaBadgePath;
                default: return null;
            }
        }

        public DuplicatorSettings Copy()
        {
            return new DuplicatorSettings
            {
                ExactCopyDefaults = ExactCopyDefaults?.Clone(),
                DistinctEntryDefaults = DistinctEntryDefaults?.Clone(),
                WarnWhenNameExists = WarnWhenNameExists,
                SelectCreatedGames = SelectCreatedGames,
                AutoDownloadMetadata = AutoDownloadMetadata,
                AutoApplyBadges = AutoApplyBadges,
                DefaultFinishMode = DefaultFinishMode,
                BadgeFitPolicy = BadgeFitPolicy,
                RemotePlayTag = RemotePlayTag,
                TagWithPlatformName = TagWithPlatformName,
                XboxBadgePath = XboxBadgePath,
                PlayStationBadgePath = PlayStationBadgePath,
                GeForceNowBadgePath = GeForceNowBadgePath,
                AmazonLunaBadgePath = AmazonLunaBadgePath
            };
        }
    }

    /// <summary>
    /// Settings view model. Playnite calls Begin/End/CancelEdit around the settings UI.
    /// </summary>
    public class SettingsViewModel : ObservableObject, ISettings
    {
        private readonly Plugin plugin;
        private DuplicatorSettings editing;

        private DuplicatorSettings settings;
        public DuplicatorSettings Settings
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
            Settings = plugin.LoadPluginSettings<DuplicatorSettings>()
                       ?? new DuplicatorSettings();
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

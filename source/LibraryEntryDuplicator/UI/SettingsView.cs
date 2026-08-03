using System.Windows;
using System.Windows.Controls;
using LibraryEntryDuplicator.Models;

namespace LibraryEntryDuplicator.UI
{
    /// <summary>
    /// Plugin settings panel. Deliberately small — the copy rules that matter are chosen per
    /// run in the bulk dialog, so only the cross-run preferences live here.
    /// </summary>
    public class SettingsView : UserControl
    {
        public SettingsView(SettingsViewModel model)
        {
            var warn = new CheckBox
            {
                Content = "Warn when a game with the same name already exists",
                IsChecked = model.Settings.WarnWhenNameExists,
                Margin = new Thickness(0, 4, 0, 4)
            };
            warn.Checked += (s, e) => model.Settings.WarnWhenNameExists = true;
            warn.Unchecked += (s, e) => model.Settings.WarnWhenNameExists = false;

            var select = new CheckBox
            {
                Content = "Select created entries in library view after a run",
                IsChecked = model.Settings.SelectCreatedGames,
                Margin = new Thickness(0, 4, 0, 4)
            };
            select.Checked += (s, e) => model.Settings.SelectCreatedGames = true;
            select.Unchecked += (s, e) => model.Settings.SelectCreatedGames = false;

            var metadata = new CheckBox
            {
                Content = "After creating entries, download their metadata automatically",
                IsChecked = model.Settings.AutoDownloadMetadata,
                Margin = new Thickness(0, 4, 0, 0)
            };
            metadata.Checked += (s, e) => model.Settings.AutoDownloadMetadata = true;
            metadata.Unchecked += (s, e) => model.Settings.AutoDownloadMetadata = false;

            var badges = new CheckBox
            {
                Content = "Then apply the Remote Play cover badge",
                IsChecked = model.Settings.AutoApplyBadges,
                Margin = new Thickness(0, 4, 0, 4)
            };
            badges.Checked += (s, e) => model.Settings.AutoApplyBadges = true;
            badges.Unchecked += (s, e) => model.Settings.AutoApplyBadges = false;

            var tagBox = new TextBox
            {
                Text = model.Settings.RemotePlayTag ?? string.Empty,
                Margin = new Thickness(20, 2, 0, 0)
            };
            tagBox.TextChanged += (s, e) => model.Settings.RemotePlayTag = tagBox.Text;

            var platformTag = new CheckBox
            {
                Content = "Also tag with the service, e.g. \"Xbox Remote Play\"",
                IsChecked = model.Settings.TagWithPlatformName,
                Margin = new Thickness(20, 6, 0, 0)
            };
            platformTag.Checked += (s, e) => model.Settings.TagWithPlatformName = true;
            platformTag.Unchecked += (s, e) => model.Settings.TagWithPlatformName = false;

            var fitCombo = new ComboBox { Margin = new Thickness(20, 2, 0, 0) };
            fitCombo.Items.Add("Scale the badge to fit any cover size (recommended)");
            fitCombo.Items.Add("Only badge covers that are exactly 810x1080");
            fitCombo.SelectedIndex = model.Settings.BadgeFitPolicy == BadgeFitPolicy.Strict ? 1 : 0;
            fitCombo.SelectionChanged += (s, e) =>
                model.Settings.BadgeFitPolicy = fitCombo.SelectedIndex == 1
                    ? BadgeFitPolicy.Strict
                    : BadgeFitPolicy.Proportional;

            var panel = new StackPanel { Margin = new Thickness(12) };
            panel.Children.Add(new TextBlock
            {
                Text = "Copy rules are chosen per run in the create dialog.",
                Opacity = 0.8,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 12)
            });
            panel.Children.Add(warn);
            panel.Children.Add(select);
            panel.Children.Add(metadata);
            panel.Children.Add(badges);
            panel.Children.Add(new TextBlock
            {
                Text = "Metadata comes from whichever metadata extensions you have installed " +
                       "(IGDB and so on). Only empty fields are filled, so curated entries are " +
                       "left alone. Badging needs a downloaded cover, so it runs after metadata " +
                       "and only when a Remote Play platform was chosen.",
                Opacity = 0.8,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(20, 4, 0, 0)
            });

            panel.Children.Add(new TextBlock
            {
                Text = "Tag added to badged entries (blank for none)",
                Opacity = 0.8,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 14, 0, 0)
            });
            panel.Children.Add(tagBox);
            panel.Children.Add(platformTag);

            panel.Children.Add(new TextBlock
            {
                Text = "Covers that aren't the badge's reference size",
                Opacity = 0.8,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 14, 0, 0)
            });
            panel.Children.Add(fitCombo);

            Content = panel;
        }
    }
}

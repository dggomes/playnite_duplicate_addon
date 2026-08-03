using System.Windows;
using System.Windows.Controls;
using RemotePlayDuplicator.Models;

namespace RemotePlayDuplicator.UI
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

            Content = panel;
        }
    }
}

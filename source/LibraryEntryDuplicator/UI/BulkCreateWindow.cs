using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using Playnite.SDK;
using LibraryEntryDuplicator.Models;

namespace LibraryEntryDuplicator.UI
{
    /// <summary>
    /// What the user asked for in the bulk dialog.
    /// </summary>
    public class BulkCreateRequest
    {
        public string RawNames { get; set; }
        public CopyRules Rules { get; set; }
    }

    /// <summary>
    /// The bulk-create dialog: a name-per-line textbox plus the copy rules.
    /// </summary>
    /// <remarks>
    /// Built in C# rather than XAML. Playnite's own window chrome and theme apply because the
    /// window comes from <see cref="IDialogsFactory.CreateWindow"/>, and controls inherit the
    /// active theme's styles for their base types. Avoiding XAML also keeps the project
    /// buildable without PresentationBuildTasks — see docs/development.md.
    /// </remarks>
    public static class BulkCreateWindow
    {
        /// <summary>
        /// Shows the dialog. Returns null if the user cancelled.
        /// </summary>
        public static BulkCreateRequest Show(IDialogsFactory dialogs, string templateName, CopyRules defaults)
        {
            var rules = defaults.Clone();

            var window = dialogs.CreateWindow(new WindowCreationOptions
            {
                ShowMinimizeButton = false,
                ShowMaximizeButton = false,
                ShowCloseButton = true
            });

            window.Title = "Create multiple copies";
            window.Width = 560;
            window.Height = 680;
            window.WindowStartupLocation = WindowStartupLocation.CenterOwner;

            var namesBox = new TextBox
            {
                AcceptsReturn = true,
                AcceptsTab = false,
                TextWrapping = TextWrapping.NoWrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                MinHeight = 180,
                VerticalContentAlignment = VerticalAlignment.Top
            };

            var mediaCombo = new ComboBox { Margin = new Thickness(0, 4, 0, 0) };
            mediaCombo.Items.Add("Clear artwork (recommended — lets metadata download fill it in)");
            mediaCombo.Items.Add("Copy the template's artwork to every entry");
            mediaCombo.Items.Add("Copy the icon only");
            mediaCombo.SelectedIndex = MediaModeToIndex(rules.Media);

            var tagBox = new TextBox { Text = rules.AddTag ?? string.Empty };

            var platformCombo = new ComboBox { Margin = new Thickness(0, 4, 0, 0) };
            platformCombo.Items.Add("None");
            platformCombo.Items.Add("Xbox");
            platformCombo.Items.Add("PlayStation");
            platformCombo.SelectedIndex = (int)rules.RemotePlayPlatform;

            var actionsCheck = Check("Copy launch actions", rules.CopyLaunchActions);
            var contextCheck = Check("Copy install directory and install state", rules.CopyLaunchContext);
            var scriptsCheck = Check("Copy scripts", rules.CopyScripts);
            var linksCheck = Check("Copy links", rules.CopyLinks);
            var orgCheck = Check("Copy source, platforms, categories and tags", rules.CopyOrganization);
            var descCheck = Check("Copy description", rules.CopyDescription);
            var titleCheck = Check("Copy genres, features, series, developers, publishers", rules.CopyTitleProperties);
            var releaseCheck = Check("Copy age rating, release date and scores", rules.CopyReleaseInfo);
            var notesCheck = Check("Copy notes and manual", rules.CopyNotes);

            var options = new StackPanel();
            options.Children.Add(Header("Copy from template"));
            options.Children.Add(actionsCheck);
            options.Children.Add(contextCheck);
            options.Children.Add(scriptsCheck);
            options.Children.Add(linksCheck);
            options.Children.Add(orgCheck);
            options.Children.Add(descCheck);
            options.Children.Add(titleCheck);
            options.Children.Add(releaseCheck);
            options.Children.Add(notesCheck);
            options.Children.Add(Header("Artwork"));
            options.Children.Add(mediaCombo);
            options.Children.Add(Header("Add tag to every entry (blank for none)"));
            options.Children.Add(tagBox);
            options.Children.Add(Header(
                "Remote Play badge — applied later, after you download metadata, via " +
                "\"Apply Remote Play cover badges\""));
            options.Children.Add(platformCombo);

            var createButton = new Button
            {
                Content = "Create",
                IsDefault = true,
                MinWidth = 90,
                Margin = new Thickness(0, 0, 8, 0),
                Padding = new Thickness(10, 4, 10, 4)
            };
            var cancelButton = new Button
            {
                Content = "Cancel",
                IsCancel = true,
                MinWidth = 90,
                Padding = new Thickness(10, 4, 10, 4)
            };

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 12, 0, 0)
            };
            buttons.Children.Add(createButton);
            buttons.Children.Add(cancelButton);

            var grid = new Grid { Margin = new Thickness(16) };
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(2, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(3, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            grid.Children.Add(Place(new TextBlock
            {
                Text = "Template: " + templateName,
                FontWeight = FontWeights.Bold,
                TextTrimming = TextTrimming.CharacterEllipsis
            }, 0));

            grid.Children.Add(Place(Header("One game name per line. Blank lines and # comments are ignored."), 1));
            grid.Children.Add(Place(namesBox, 2));

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = options,
                Margin = new Thickness(0, 12, 0, 0)
            };
            grid.Children.Add(Place(scroll, 3));
            grid.Children.Add(Place(buttons, 4));

            window.Content = grid;

            BulkCreateRequest result = null;
            createButton.Click += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(namesBox.Text))
                {
                    dialogs.ShowErrorMessage("Enter at least one game name.", "Nothing to create");
                    return;
                }

                rules.CopyLaunchActions = actionsCheck.IsChecked == true;
                rules.CopyLaunchContext = contextCheck.IsChecked == true;
                rules.CopyScripts = scriptsCheck.IsChecked == true;
                rules.CopyLinks = linksCheck.IsChecked == true;
                rules.CopyOrganization = orgCheck.IsChecked == true;
                rules.CopyDescription = descCheck.IsChecked == true;
                rules.CopyTitleProperties = titleCheck.IsChecked == true;
                rules.CopyReleaseInfo = releaseCheck.IsChecked == true;
                rules.CopyNotes = notesCheck.IsChecked == true;
                rules.Media = IndexToMediaMode(mediaCombo.SelectedIndex);
                rules.AddTag = tagBox.Text;
                rules.RemotePlayPlatform = IndexToPlatform(platformCombo.SelectedIndex);

                result = new BulkCreateRequest { RawNames = namesBox.Text, Rules = rules };
                window.Close();
            };

            cancelButton.Click += (s, e) => window.Close();

            namesBox.Focus();
            window.ShowDialog();
            return result;
        }

        private static CheckBox Check(string text, bool isChecked)
        {
            return new CheckBox
            {
                Content = text,
                IsChecked = isChecked,
                Margin = new Thickness(0, 3, 0, 3)
            };
        }

        private static TextBlock Header(string text)
        {
            return new TextBlock
            {
                Text = text,
                Margin = new Thickness(0, 10, 0, 4),
                TextWrapping = TextWrapping.Wrap,
                Opacity = 0.8
            };
        }

        private static UIElement Place(UIElement element, int row)
        {
            Grid.SetRow(element, row);
            return element;
        }

        private static RemotePlayPlatform IndexToPlatform(int index)
        {
            switch (index)
            {
                case 1: return RemotePlayPlatform.Xbox;
                case 2: return RemotePlayPlatform.PlayStation;
                default: return RemotePlayPlatform.None;
            }
        }

        private static int MediaModeToIndex(MediaMode mode)
        {
            switch (mode)
            {
                case MediaMode.Reuse: return 1;
                case MediaMode.IconOnly: return 2;
                default: return 0;
            }
        }

        private static MediaMode IndexToMediaMode(int index)
        {
            switch (index)
            {
                case 1: return MediaMode.Reuse;
                case 2: return MediaMode.IconOnly;
                default: return MediaMode.Clear;
            }
        }
    }
}

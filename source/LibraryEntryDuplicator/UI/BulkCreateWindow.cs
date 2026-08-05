using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Playnite.SDK;
using LibraryEntryDuplicator.Models;
using LibraryEntryDuplicator.Services;

namespace LibraryEntryDuplicator.UI
{
    /// <summary>
    /// What the user asked for in the create dialog.
    /// </summary>
    public class BulkCreateRequest
    {
        public List<DuplicateEntry> Entries { get; set; } = new List<DuplicateEntry>();

        public CopyRules Rules { get; set; }

        /// <summary>How metadata should be matched once the entries exist.</summary>
        public FinishMode Finish { get; set; } = FinishMode.PickMatches;
    }

    /// <summary>
    /// The create dialog: one row per entry, each with its own name and badge platform.
    /// </summary>
    /// <remarks>
    /// Built in C# rather than XAML. Playnite's window chrome and theme apply because the
    /// window comes from <see cref="IDialogsFactory.CreateWindow"/>, and controls inherit the
    /// active theme's styles for their base types. Avoiding XAML also keeps the project
    /// buildable without PresentationBuildTasks — see docs/development.md.
    /// </remarks>
    public static class BulkCreateWindow
    {
        private const int InitialRows = 6;

        private sealed class Row
        {
            public TextBox Name;
            public ComboBox Platform;
            public Grid Container;
        }

        public static BulkCreateRequest Show(
            IDialogsFactory dialogs,
            string templateName,
            CopyRules defaults,
            FinishMode defaultFinish,
            string windowTitle = "Create multiple copies",
            string prefillName = null,
            string defaultTag = null)
        {
            var rules = defaults.Clone();

            var window = dialogs.CreateWindow(new WindowCreationOptions
            {
                ShowMinimizeButton = false,
                ShowMaximizeButton = false,
                ShowCloseButton = true
            });

            window.Title = windowTitle;
            window.Width = 640;
            window.Height = 720;
            window.WindowStartupLocation = WindowStartupLocation.CenterOwner;

            var rows = new List<Row>();
            var rowPanel = new StackPanel();

            // Declared first so the auto-append handler inside can call it recursively.
            Action<string, RemotePlayPlatform, bool> addRow = null;
            addRow = (name, platform, focus) =>
            {
                var row = new Row();

                row.Name = new TextBox
                {
                    Text = name ?? string.Empty,
                    VerticalContentAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 6, 0)
                };

                row.Platform = new ComboBox
                {
                    Width = 150,
                    VerticalContentAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 6, 0)
                };
                row.Platform.Items.Add(RemotePlayPlatforms.DisplayName(RemotePlayPlatform.None));
                foreach (var known in RemotePlayPlatforms.All)
                {
                    row.Platform.Items.Add(RemotePlayPlatforms.DisplayName(known));
                }

                row.Platform.SelectedIndex = PlatformToIndex(platform);

                var remove = new Button
                {
                    Content = "✕",
                    Width = 28,
                    ToolTip = "Remove this row",
                    Padding = new Thickness(0)
                };

                row.Container = new Grid { Margin = new Thickness(0, 0, 0, 4) };
                row.Container.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.Container.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.Container.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                Grid.SetColumn(row.Name, 0);
                Grid.SetColumn(row.Platform, 1);
                Grid.SetColumn(remove, 2);
                row.Container.Children.Add(row.Name);
                row.Container.Children.Add(row.Platform);
                row.Container.Children.Add(remove);

                remove.Click += (s, e) =>
                {
                    // Always leave one row, so the dialog can't become unusable.
                    if (rows.Count == 1)
                    {
                        row.Name.Clear();
                        return;
                    }

                    rows.Remove(row);
                    rowPanel.Children.Remove(row.Container);
                };

                // Typing in the last row appends a fresh one, so a long list never needs the
                // Add button.
                row.Name.TextChanged += (s, e) =>
                {
                    if (rows.Count > 0 &&
                        ReferenceEquals(rows[rows.Count - 1], row) &&
                        !string.IsNullOrWhiteSpace(row.Name.Text))
                    {
                        addRow(null, PlatformFromIndex(row.Platform.SelectedIndex), false);
                    }
                };

                rows.Add(row);
                rowPanel.Children.Add(row.Container);

                if (focus)
                {
                    row.Name.Focus();
                }
            };

            for (var i = 0; i < InitialRows; i++)
            {
                // Prefilling the first row is what lets the duplicate flow reuse this window:
                // one row already holding "Name (Copy)", ready to edit or add to.
                addRow(i == 0 ? prefillName : null, RemotePlayPlatform.None, i == 0);
            }

            // ------------------------------------------------------------------ row toolbar

            var addButton = SmallButton("Add row");
            addButton.Click += (s, e) => addRow(null, LastPlatform(rows), true);

            var pasteButton = SmallButton("Paste list...");
            pasteButton.ToolTip = "Fill the rows from a pasted list";
            pasteButton.Click += (s, e) =>
            {
                var pasted = TextInputWindow.Show(
                    dialogs,
                    "Paste list",
                    "One name per line, or a single line of names separated by commas.\n" +
                    "Blank lines and # comments are ignored.",
                    string.Empty,
                    multiline: true);
                if (string.IsNullOrWhiteSpace(pasted))
                {
                    return;
                }

                var platform = LastPlatform(rows);
                foreach (var parsed in BulkNameParser.Parse(pasted, null).Names)
                {
                    var empty = rows.FirstOrDefault(r => string.IsNullOrWhiteSpace(r.Name.Text));
                    if (empty != null)
                    {
                        empty.Name.Text = parsed.Name;
                    }
                    else
                    {
                        addRow(parsed.Name, platform, false);
                    }
                }
            };

            var applyAll = SmallButton("Set all badges...");
            applyAll.ToolTip = "Pick one badge and apply it to every row";
            applyAll.Click += (s, e) =>
            {
                var choices = RemotePlayPlatforms.All
                    .Select(p => new Choice(RemotePlayPlatforms.DisplayName(p), p))
                    .ToList();
                choices.Add(new Choice("No badge", RemotePlayPlatform.None,
                    "Clear the badge on every row."));

                var chosen = ChoiceWindow.Show(
                    dialogs,
                    "Set all badges",
                    $"Apply one badge to all {rows.Count} row(s), replacing what each is set to.",
                    choices);

                if (chosen is RemotePlayPlatform platform)
                {
                    var index = PlatformToIndex(platform);
                    foreach (var row in rows)
                    {
                        row.Platform.SelectedIndex = index;
                    }
                }
            };

            var rowTools = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 6, 0, 0)
            };
            rowTools.Children.Add(addButton);
            rowTools.Children.Add(pasteButton);
            rowTools.Children.Add(applyAll);

            // --------------------------------------------------------------------- options

            var mediaCombo = new ComboBox { Margin = new Thickness(0, 4, 0, 0) };
            mediaCombo.Items.Add("Clear artwork (recommended — lets metadata download fill it in)");
            mediaCombo.Items.Add("Copy the template's artwork to every entry");
            mediaCombo.Items.Add("Copy the icon only");
            mediaCombo.SelectedIndex = MediaModeToIndex(rules.Media);

            var tagBox = new TextBox { Text = rules.AddTag ?? defaultTag ?? string.Empty };

            var finishCombo = new ComboBox { Margin = new Thickness(0, 4, 0, 0) };
            finishCombo.Items.Add("Pick each match \u2014 open Playnite's editor to choose from search results");
            finishCombo.Items.Add("Match automatically on the names above");
            finishCombo.Items.Add("Don't download metadata");
            finishCombo.SelectedIndex = (int)defaultFinish;

            var actionsCheck = Check("Copy launch actions", rules.CopyLaunchActions);
            var contextCheck = Check("Copy install directory and install state", rules.CopyLaunchContext);
            var scriptsCheck = Check("Copy scripts", rules.CopyScripts);
            var linksCheck = Check("Copy links", rules.CopyLinks);
            var orgCheck = Check("Copy source, platforms, categories and tags", rules.CopyOrganization);
            var descCheck = Check("Copy description", rules.CopyDescription);
            var titleCheck = Check("Copy genres, features, series, developers, publishers", rules.CopyTitleProperties);
            var releaseCheck = Check("Copy age rating, release date and scores", rules.CopyReleaseInfo);
            var notesCheck = Check("Copy notes and manual", rules.CopyNotes);

            // Order matters: what happens next, then the two things most often adjusted, and
            // only then the copy rules — which are correct by default and rarely touched.
            var options = new StackPanel();
            options.Children.Add(Header("After creating"));
            options.Children.Add(finishCombo);
            options.Children.Add(Header("Artwork"));
            options.Children.Add(mediaCombo);
            options.Children.Add(Header("Extra tags for every entry — separate several with commas. Badged rows are tagged automatically."));
            options.Children.Add(tagBox);
            options.Children.Add(Header("Copy from template — launch settings only by default; " +
                                        "everything else is filled in per entry by the metadata download"));
            options.Children.Add(actionsCheck);
            options.Children.Add(contextCheck);
            options.Children.Add(scriptsCheck);
            options.Children.Add(linksCheck);
            options.Children.Add(orgCheck);
            options.Children.Add(descCheck);
            options.Children.Add(titleCheck);
            options.Children.Add(releaseCheck);
            options.Children.Add(notesCheck);

            // --------------------------------------------------------------------- buttons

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

            // ---------------------------------------------------------------------- layout

            var grid = new Grid { Margin = new Thickness(16) };
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });   // template
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });   // hint

            // The rows size to their content rather than claiming a fixed share of the window.
            // A star height reserved the same space whether there were two rows or twenty,
            // leaving a large gap under a short list while squeezing the options below it.
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });   // rows
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });   // row tools

            // The options take whatever is left, so they get the room the gap was wasting.
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });   // buttons

            var templateLabel = Theme.Text("Template: " + templateName);
            templateLabel.FontWeight = FontWeights.Bold;
            templateLabel.TextTrimming = TextTrimming.CharacterEllipsis;
            grid.Children.Add(Place(templateLabel, 0));

            grid.Children.Add(Place(
                Header("One entry per row. The badge is applied later, once metadata supplies a cover."), 1));

            grid.Children.Add(Place(new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                // Grows with the list, then scrolls — so a long list can't push the options
                // and buttons off the bottom of the window.
                MaxHeight = 320,
                Content = rowPanel
            }, 2));

            grid.Children.Add(Place(rowTools, 3));

            grid.Children.Add(Place(new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = options,
                Margin = new Thickness(0, 12, 0, 0)
            }, 4));

            grid.Children.Add(Place(buttons, 5));

            window.Content = grid;

            BulkCreateRequest result = null;
            createButton.Click += (s, e) =>
            {
                var entries = new List<DuplicateEntry>();
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (var row in rows)
                {
                    var name = (row.Name.Text ?? string.Empty).Trim();
                    if (name.Length == 0 || !seen.Add(name))
                    {
                        continue;
                    }

                    entries.Add(new DuplicateEntry(name, PlatformFromIndex(row.Platform.SelectedIndex)));
                }

                if (entries.Count == 0)
                {
                    dialogs.ShowErrorMessage("Enter at least one entry name.", "Nothing to create");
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

                result = new BulkCreateRequest
                {
                    Entries = entries,
                    Rules = rules,
                    Finish = (FinishMode)Math.Max(0, finishCombo.SelectedIndex)
                };
                window.Close();
            };

            cancelButton.Click += (s, e) => window.Close();

            window.ShowDialog();
            return result;
        }

        /// <summary>
        /// The most recent non-empty badge choice — a batch is usually all one platform, so
        /// new rows inherit rather than resetting.
        /// </summary>
        private static RemotePlayPlatform LastPlatform(List<Row> rows)
        {
            var last = rows.LastOrDefault(r => r.Platform.SelectedIndex > 0);
            return last == null ? RemotePlayPlatform.None : PlatformFromIndex(last.Platform.SelectedIndex);
        }

        private static Button SmallButton(string text)
        {
            return new Button
            {
                Content = text,
                Margin = new Thickness(0, 0, 6, 0),
                Padding = new Thickness(10, 3, 10, 3)
            };
        }

        private static CheckBox Check(string text, bool isChecked)
        {
            return new CheckBox
            {
                Content = Theme.Text(text),
                IsChecked = isChecked,
                Margin = new Thickness(0, 3, 0, 3)
            };
        }

        private static TextBlock Header(string text)
        {
            var block = Theme.Subtle(text);
            block.Margin = new Thickness(0, 10, 0, 4);
            return block;
        }

        private static UIElement Place(UIElement element, int row)
        {
            Grid.SetRow(element, row);
            return element;
        }

        // Index 0 is "No badge"; the rest follow RemotePlayPlatforms.All, so adding a
        // platform there is all it takes to appear here.
        private static int PlatformToIndex(RemotePlayPlatform platform)
        {
            var found = Array.IndexOf(RemotePlayPlatforms.All, platform);
            return found < 0 ? 0 : found + 1;
        }

        private static RemotePlayPlatform PlatformFromIndex(int index)
        {
            return index >= 1 && index <= RemotePlayPlatforms.All.Length
                ? RemotePlayPlatforms.All[index - 1]
                : RemotePlayPlatform.None;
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

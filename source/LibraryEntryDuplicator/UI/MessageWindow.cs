using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using Playnite.SDK;

namespace LibraryEntryDuplicator.UI
{
    /// <summary>
    /// A themed message with one or more action buttons.
    /// </summary>
    /// <remarks>
    /// Replaces the <c>ShowMessage</c> overload that takes a <c>List&lt;MessageBoxOption&gt;</c>.
    /// That overload renders unthemed — white background, white text, unreadable — whether it
    /// carries two options or four. The overloads without an option list are fine, so plain
    /// results still use those; only the ones needing custom buttons come here.
    /// </remarks>
    public static class MessageWindow
    {
        /// <summary>
        /// Shows the message and returns the label of the button pressed, or null if the window
        /// was closed instead. The last button is the cancel/default-close one.
        /// </summary>
        public static string Show(
            IDialogsFactory dialogs,
            string title,
            string message,
            params string[] buttons)
        {
            var window = dialogs.CreateWindow(new WindowCreationOptions
            {
                ShowMinimizeButton = false,
                ShowMaximizeButton = false,
                ShowCloseButton = true
            });

            window.Title = title;
            window.Width = 580;
            window.Height = EstimateHeight(message);
            window.WindowStartupLocation = WindowStartupLocation.CenterOwner;

            string result = null;

            var buttonRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 14, 0, 0)
            };

            for (var i = 0; i < buttons.Length; i++)
            {
                var label = buttons[i];
                var isLast = i == buttons.Length - 1;

                var button = new Button
                {
                    Content = label,
                    MinWidth = 90,
                    Padding = new Thickness(10, 4, 10, 4),
                    Margin = new Thickness(isLast ? 0 : 8, 0, 0, 0),
                    IsDefault = isLast,
                    IsCancel = isLast
                };

                button.Click += (s, e) =>
                {
                    result = label;
                    window.Close();
                };

                buttonRow.Children.Add(button);
            }

            var grid = new Grid { Margin = new Thickness(20) };
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var scroller = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = Theme.Text(message)
            };

            Grid.SetRow(scroller, 0);
            Grid.SetRow(buttonRow, 1);
            grid.Children.Add(scroller);
            grid.Children.Add(buttonRow);

            window.Content = grid;
            window.ShowDialog();

            return result;
        }

        /// <summary>
        /// Tall enough for the message, capped so a long run summary scrolls rather than
        /// growing a window taller than the screen.
        /// </summary>
        private static double EstimateHeight(string message)
        {
            var lines = 1;
            foreach (var line in (message ?? string.Empty).Split('\n'))
            {
                lines += 1 + line.Length / 70;
            }

            var height = 140 + (lines * 19);
            return height < 200 ? 200 : (height > 620 ? 620 : height);
        }
    }
}

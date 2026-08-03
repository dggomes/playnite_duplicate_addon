using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Playnite.SDK;

namespace LibraryEntryDuplicator.UI
{
    /// <summary>
    /// One selectable option, with room to explain itself.
    /// </summary>
    public class Choice
    {
        public string Title { get; set; }

        /// <summary>Optional one-line explanation shown under the title.</summary>
        public string Description { get; set; }

        public object Value { get; set; }

        public Choice(string title, object value, string description = null)
        {
            Title = title;
            Value = value;
            Description = description;
        }
    }

    /// <summary>
    /// A themed "pick one of these" window.
    /// </summary>
    /// <remarks>
    /// Replaces <c>IDialogsFactory.ShowMessage</c> with a custom <c>MessageBoxOption</c> list.
    /// That overload lays its buttons out in a single row sized to the message text, so a long
    /// explanation plus four options rendered with the later buttons pushed out of the window
    /// entirely — the option the user was looking for simply wasn't visible — and the window's
    /// background came out unthemed white with white-on-white text.
    ///
    /// Building the window here instead means the layout is ours: one full-width button per
    /// option, each able to carry its own explanation, so the descriptions live next to the
    /// choices rather than in one dense blob above them.
    /// </remarks>
    public static class ChoiceWindow
    {
        /// <summary>
        /// Shows the options and returns the chosen <see cref="Choice.Value"/>, or null if the
        /// user cancelled or closed the window.
        /// </summary>
        public static object Show(
            IDialogsFactory dialogs,
            string title,
            string message,
            List<Choice> choices,
            string cancelText = "Cancel")
        {
            var window = dialogs.CreateWindow(new WindowCreationOptions
            {
                ShowMinimizeButton = false,
                ShowMaximizeButton = false,
                ShowCloseButton = true
            });

            window.Title = title;
            window.Width = 580;

            // Explicit height, never SizeToContent. Playnite's CreateWindow returns a window
            // with custom chrome, and asking WPF to size that to its content measures the
            // template rather than the panel — which lays out wrong or blank. Nor is
            // ResizeMode touched, for the same reason: the working dialogs leave both alone.
            window.Height = EstimateHeight(message, choices.Count);
            window.WindowStartupLocation = WindowStartupLocation.CenterOwner;

            var panel = new StackPanel { Margin = new Thickness(20) };

            if (!string.IsNullOrWhiteSpace(message))
            {
                var intro = Theme.Text(message);
                intro.Margin = new Thickness(0, 0, 0, 14);
                panel.Children.Add(intro);
            }

            object result = null;

            foreach (var choice in choices)
            {
                var content = new StackPanel();
                content.Children.Add(Theme.Text(choice.Title));

                if (!string.IsNullOrWhiteSpace(choice.Description))
                {
                    var description = Theme.Subtle(choice.Description);
                    description.Margin = new Thickness(0, 3, 0, 0);
                    description.FontSize = 11;
                    content.Children.Add(description);
                }

                var button = new Button
                {
                    Content = content,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Padding = new Thickness(12, 8, 12, 8),
                    Margin = new Thickness(0, 0, 0, 6)
                };

                var captured = choice;
                button.Click += (s, e) =>
                {
                    result = captured.Value;
                    window.Close();
                };

                panel.Children.Add(button);
            }

            var cancel = new Button
            {
                Content = cancelText,
                IsCancel = true,
                MinWidth = 90,
                Padding = new Thickness(10, 4, 10, 4),
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 10, 0, 0)
            };
            cancel.Click += (s, e) => window.Close();
            panel.Children.Add(cancel);

            // Scrolls rather than clipping if the estimate is short on an unusual theme.
            window.Content = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = panel
            };

            window.ShowDialog();
            return result;
        }

        /// <summary>
        /// A height that comfortably fits the content, erring generous — the window scrolls
        /// if it's short, but a too-small window would clip the options out of reach.
        /// </summary>
        private static double EstimateHeight(string message, int choiceCount)
        {
            const double chrome = 90;      // title bar and window padding
            const double perChoice = 62;   // button with a description line
            const double cancelRow = 56;
            const double padding = 40;

            var messageLines = string.IsNullOrWhiteSpace(message)
                ? 0
                : Math.Max(1, (int)Math.Ceiling(message.Length / 70.0) + message.Count(c => c == '\n'));

            var height = chrome + padding + cancelRow +
                         (choiceCount * perChoice) +
                         (messageLines * 20);

            return Math.Min(Math.Max(height, 220), 700);
        }
    }
}

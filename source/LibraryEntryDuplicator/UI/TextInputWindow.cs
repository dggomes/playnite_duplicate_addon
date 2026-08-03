using System.Windows;
using System.Windows.Controls;
using Playnite.SDK;

namespace LibraryEntryDuplicator.UI
{
    /// <summary>
    /// A themed text prompt.
    /// </summary>
    /// <remarks>
    /// Replaces <c>IDialogsFactory.SelectString</c>, which renders with an unthemed white
    /// background on some setups — white-on-white and unreadable. Playnite's own windows are
    /// out of our control, so anywhere the add-on needs input it builds the window itself,
    /// using the same recipe as the create dialog that renders correctly: explicit size,
    /// chrome left alone, text bound to the theme's brush.
    /// </remarks>
    public static class TextInputWindow
    {
        /// <summary>
        /// Prompts for text. Returns null if the user cancelled.
        /// </summary>
        public static string Show(
            IDialogsFactory dialogs,
            string title,
            string prompt,
            string initialValue = "",
            bool multiline = false)
        {
            var window = dialogs.CreateWindow(new WindowCreationOptions
            {
                ShowMinimizeButton = false,
                ShowMaximizeButton = false,
                ShowCloseButton = true
            });

            window.Title = title;
            window.Width = 560;
            window.Height = multiline ? 460 : 230;
            window.WindowStartupLocation = WindowStartupLocation.CenterOwner;

            var input = new TextBox
            {
                Text = initialValue ?? string.Empty,
                Margin = new Thickness(0, 8, 0, 0),
                VerticalContentAlignment = VerticalAlignment.Center
            };

            if (multiline)
            {
                input.AcceptsReturn = true;
                input.TextWrapping = TextWrapping.NoWrap;
                input.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
                input.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
                input.VerticalContentAlignment = VerticalAlignment.Top;
                input.Height = 280;
            }
            else
            {
                input.MinHeight = 28;
            }

            string result = null;

            var ok = new Button
            {
                Content = "OK",
                IsDefault = !multiline,
                MinWidth = 90,
                Margin = new Thickness(0, 0, 8, 0),
                Padding = new Thickness(10, 4, 10, 4)
            };
            ok.Click += (s, e) =>
            {
                result = input.Text;
                window.Close();
            };

            var cancel = new Button
            {
                Content = "Cancel",
                IsCancel = true,
                MinWidth = 90,
                Padding = new Thickness(10, 4, 10, 4)
            };
            cancel.Click += (s, e) => window.Close();

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 14, 0, 0)
            };
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);

            var panel = new StackPanel { Margin = new Thickness(20) };
            panel.Children.Add(Theme.Text(prompt));
            panel.Children.Add(input);
            panel.Children.Add(buttons);

            window.Content = panel;

            input.Focus();
            input.SelectAll();

            window.ShowDialog();
            return result;
        }
    }
}

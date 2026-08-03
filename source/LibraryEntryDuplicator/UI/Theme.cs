using System.Windows;
using System.Windows.Controls;

namespace LibraryEntryDuplicator.UI
{
    /// <summary>
    /// Helpers for building controls that pick up Playnite's active theme.
    /// </summary>
    /// <remarks>
    /// A <see cref="TextBlock"/> created in code does not inherit the theme's text colour the
    /// way a themed control does — Playnite styles specific control types, and a bare TextBlock
    /// falls back to the WPF default, which is near-black and unreadable on a dark theme. Every
    /// TextBlock this add-on creates goes through here so its foreground is bound to the
    /// theme's own brush and follows whatever theme the user has active.
    /// </remarks>
    public static class Theme
    {
        /// <summary>Playnite's primary text brush, defined by every desktop theme.</summary>
        public const string TextBrush = "TextBrush";

        /// <summary>A text block that follows the active theme's text colour.</summary>
        public static TextBlock Text(string content)
        {
            var block = new TextBlock
            {
                Text = content,
                TextWrapping = TextWrapping.Wrap
            };

            block.SetResourceReference(TextBlock.ForegroundProperty, TextBrush);
            return block;
        }

        /// <summary>Secondary text — themed, and dimmed just enough to recede.</summary>
        public static TextBlock Subtle(string content)
        {
            var block = Text(content);
            block.Opacity = 0.75;
            return block;
        }

        /// <summary>Applies the theme's text colour to an existing element.</summary>
        public static T Themed<T>(this T control) where T : Control
        {
            control.SetResourceReference(Control.ForegroundProperty, TextBrush);
            return control;
        }
    }
}

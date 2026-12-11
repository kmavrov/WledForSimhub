// The colour picker used all over the settings screen.
//
// SimHub ships the Xceed WPF Toolkit, which has a good one: a swatch that drops down
// a palette, with an "Advanced" tab for picking any colour. The plugin borrows it
// rather than bundling a picker of its own, which would break the "one DLL" rule.
//
// Borrowing has a risk: that toolkit is SimHub's choice, not ours, and a later SimHub
// could ship without it. So everything that touches it is fenced into Create() below,
// and TryCreate() turns any failure to load it into "no picker". The settings screen
// then falls back to a plain swatch and the #RRGGBB box, which always works.

using System;
using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;

namespace WledForSimHub
{
    public static class ColorPicker
    {
        /// <summary>
        /// The colours offered first: the ones the plugin's defaults use, plus the
        /// primaries. They are chosen for LEDs, where pale and dark shades mostly just
        /// look dim.
        /// </summary>
        private static readonly string[][] StripColours =
        {
            new[] { "#FF0000", "Red" },
            new[] { "#FF3000", "Orange-red" },
            new[] { "#FF6400", "Orange" },
            new[] { "#FFB400", "Amber" },
            new[] { "#FFFF00", "Yellow" },
            new[] { "#00FF00", "Green" },
            new[] { "#00FFC8", "Turquoise" },
            new[] { "#00C8FF", "Cyan" },
            new[] { "#0050FF", "Azure" },
            new[] { "#0000FF", "Blue" },
            new[] { "#B000FF", "Violet" },
            new[] { "#FF00FF", "Magenta" },
            new[] { "#FFFFFF", "White" },
            new[] { "#808080", "Half white" },
            new[] { "#303030", "Dim white" },
            new[] { "#000000", "Off" }
        };

        /// <summary>
        /// Makes a picker showing <paramref name="hex"/>, or returns null when the
        /// toolkit it comes from cannot be loaded.
        /// </summary>
        /// <param name="changed">Called with #RRGGBB every time the colour changes, also while dragging in the Advanced tab.</param>
        /// <param name="closed">Called when the drop-down closes: the moment to save.</param>
        /// <param name="show">Receives a function that makes the picker show another colour.</param>
        public static UIElement TryCreate(string hex, string toolTip, Action<string> changed, Action closed, out Action<string> show)
        {
            show = null;
            try
            {
                return Create(hex, toolTip, changed, closed, out show);
            }
            catch (Exception)
            {
                // Most likely the toolkit DLL is missing or is a version without this
                // control. The caller draws a plain swatch instead.
                show = null;
                return null;
            }
        }

        // NoInlining matters: the runtime loads the toolkit when it first compiles a
        // method that mentions its types. Kept out of line, that happens inside the
        // try block above rather than in whatever called it.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static UIElement Create(string hex, string toolTip, Action<string> changed, Action closed, out Action<string> show)
        {
            Xceed.Wpf.Toolkit.ColorPicker picker = new Xceed.Wpf.Toolkit.ColorPicker();
            picker.Width = 46;
            picker.Height = 24;
            picker.Margin = new Thickness(0, 0, 6, 0);
            picker.VerticalAlignment = VerticalAlignment.Center;
            picker.ToolTip = toolTip;
            picker.UsingAlphaChannel = false;     // an LED has no transparency
            picker.DisplayColorAndName = false;   // just the swatch; the #RRGGBB box is next to it
            picker.ShowTabHeaders = true;         // gives access to the Advanced tab
            picker.ShowRecentColors = true;
            picker.AvailableColorsHeader = "Strip colours";

            ObservableCollection<Xceed.Wpf.Toolkit.ColorItem> palette = new ObservableCollection<Xceed.Wpf.Toolkit.ColorItem>();
            foreach (string[] entry in StripColours)
            {
                palette.Add(new Xceed.Wpf.Toolkit.ColorItem(Parse(entry[0]), entry[1]));
            }
            picker.AvailableColors = palette;

            picker.SelectedColor = Parse(hex);
            picker.SelectedColorChanged += delegate
            {
                Color? picked = picker.SelectedColor;
                if (picked.HasValue) changed(ToHex(picked.Value));
            };
            picker.Closed += delegate { closed(); };

            show = delegate(string other) { picker.SelectedColor = Parse(other); };
            return picker;
        }

        public static string ToHex(Color colour)
        {
            return "#" + colour.R.ToString("X2") + colour.G.ToString("X2") + colour.B.ToString("X2");
        }

        /// <summary>#RRGGBB as a WPF colour; white when the text is not a colour.</summary>
        public static Color Parse(string hex)
        {
            byte r, g, b;
            if (!WledSettings.TryParseColor(hex, out r, out g, out b)) return Colors.White;
            return Color.FromRgb(r, g, b);
        }
    }
}

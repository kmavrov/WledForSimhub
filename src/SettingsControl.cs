// The plugin's settings screen, shown inside SimHub.
//
// It is built in code rather than XAML, because the compiler available in a Wine
// prefix cannot compile XAML. The class is split over four files:
//
//   SettingsControl.cs           the screen itself, the general section, shared helpers
//   SettingsControl.Updates.cs   the update line of the general section
//   SettingsControl.Devices.cs   profiles, devices and their segments
//   SettingsControl.Features.cs  one section per feature
//
// ColorPicker.cs holds the colour picker those sections use.
//
// Each section can be folded away by a click on its title; which ones are folded is
// kept in the settings.
//
// Every control writes straight into the plugin's Settings and then calls
// SettingsChanged(), which saves. The render thread draws from those same settings on
// its next tick, so there is no separate "apply" step.

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SimHub.Plugins.Styles;

namespace WledForSimHub
{
    public partial class SettingsControl : UserControl
    {
        private const int TestDurationMs = 4000;
        /// <summary>Width of the label that starts a feature's row: wide enough for the longest, "Traction control".</summary>
        private const double LabelColumnWidth = 140;
        /// <summary>Space between two buttons that sit next to each other.</summary>
        private const double ButtonGap = 8;

        private const int IdentifyDurationMs = 4000;

        private const int TrackerTestDurationMs = 10000;

        private readonly WledPlugin _plugin;

        private readonly StackPanel _devicePanel = new StackPanel();

        private readonly StackPanel _profilePanel = new StackPanel();

        private readonly TextBlock _nowDriving = new TextBlock();

        private readonly TextBlock _status = new TextBlock();

        /// <summary>Every section of the screen, for the fold and unfold buttons.</summary>
        private readonly List<SHSection> _sections = new List<SHSection>();

        public SettingsControl(WledPlugin plugin)
        {
            _plugin = plugin;

            StackPanel root = new StackPanel();
            root.Margin = new Thickness(10);
            root.Children.Add(Section("WLED FOR SIMHUB", BuildGeneral()));
            root.Children.Add(Section("PROFILES", BuildProfiles()));
            root.Children.Add(Section("DEVICES", BuildDevices()));
            // The features, in the order the README describes them.
            root.Children.Add(Section("FLAGS", BuildFlags()));
            root.Children.Add(Section("PIT LIMITER", BuildPitLimiter()));
            root.Children.Add(Section("IMPACT LIGHTS", BuildImpact()));
            root.Children.Add(Section("RACE START LIGHTS", BuildStartLights()));
            root.Children.Add(Section("LAP RESULT FLASH", BuildLapResult()));
            root.Children.Add(Section("REV LIGHTS", BuildRevLights()));
            root.Children.Add(Section("ABS / TRACTION CONTROL", BuildAssists()));
            root.Children.Add(Section("SPOTTER", BuildSpotter()));
            root.Children.Add(Section("DRS / PUSH-TO-PASS", BuildDrs()));
            root.Children.Add(Section("FUEL WARNING", BuildFuel()));
            root.Children.Add(Section("CAR TRACKER", BuildTracker()));
            root.Children.Add(Section("DELTA TO BEST LAP", BuildDelta()));
            root.Children.Add(Section("GAP TO CARS AHEAD AND BEHIND", BuildGap()));
            root.Children.Add(Section("SECTOR COLOURS", BuildSectors()));
            root.Children.Add(Section("PEDAL BARS", BuildPedals()));
            root.Children.Add(Section("WHEEL LOCK / WHEELSPIN", BuildWheelSlip()));
            root.Children.Add(Section("G-FORCE BALL", BuildBall()));
            root.Children.Add(Section("SPEED GLOW", BuildSpeed()));
            root.Children.Add(Section("GEAR INDICATOR (MATRIX)", BuildGear()));
            root.Children.Add(Section("TYRES AND DAMAGE (MATRIX)", BuildCar()));
            root.Children.Add(Section("IDLE", BuildIdle()));

            ScrollViewer scroll = new ScrollViewer();
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.Content = root;
            Content = scroll;

            // The plugin can change profile by itself when the game or car changes; it
            // tells us from its own thread, so hop to the UI thread before redrawing.
            Action onProfileChanged = delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    RebuildProfiles();
                    RebuildDevices();
                }));
            };
            Action onUpdateChanged = delegate { Dispatcher.BeginInvoke(new Action(OnUpdateChanged)); };
            System.Windows.Threading.DispatcherTimer clock = new System.Windows.Threading.DispatcherTimer();
            clock.Interval = TimeSpan.FromSeconds(1);
            clock.Tick += delegate { ShowNowDriving(); };
            Loaded += delegate
            {
                _plugin.ProfileChanged -= onProfileChanged;
                _plugin.ProfileChanged += onProfileChanged;
                _plugin.Updater.Changed -= onUpdateChanged;
                _plugin.Updater.Changed += onUpdateChanged;
                ShowUpdateState();
                RebuildProfiles();
                RebuildDevices();
                clock.Start();
            };
            Unloaded += delegate
            {
                _plugin.ProfileChanged -= onProfileChanged;
                _plugin.Updater.Changed -= onUpdateChanged;
                clock.Stop();
            };
        }

        private WledSettings Settings
        {
            get { return _plugin.Settings; }
        }

        /// <summary>
        /// One titled part of the screen. A click on its title folds it away or unfolds
        /// it, and the screen comes back the way it was left.
        /// </summary>
        private UIElement Section(string title, UIElement content)
        {
            SHSection section = new SHSection();
            section.Title = title;
            section.ShowSeparator = true;
            section.Content = content;
            section.Expandable = true;
            section.IsExpanded = Settings.IsSectionOpen(title);
            DependencyPropertyDescriptor.FromProperty(SHSection.IsExpandedProperty, typeof(SHSection)).AddValueChanged(section, delegate
            {
                lock (_plugin.SettingsLock)
                {
                    Settings.SetSectionOpen(title, section.IsExpanded);
                }
                _plugin.SaveSettings();
            });
            _sections.Add(section);
            return section;
        }

        /// <summary>Folds every section away, or unfolds them all. The first one, which holds the buttons, stays open.</summary>
        private void FoldSections(bool open)
        {
            for (int i = 1; i < _sections.Count; i++)
            {
                _sections[i].IsExpanded = open;
            }
        }

        private UIElement BuildFoldButtons()
        {
            StackPanel row = Row(0, 8);
            SHButtonSecondary fold = Button("Fold all sections", "Show only the titles of the sections below. Click a title to open that section");
            fold.Click += delegate { FoldSections(false); };
            row.Children.Add(fold);
            SHButtonSecondary unfold = Button("Unfold all", "Open every section below", true);
            unfold.Click += delegate { FoldSections(true); };
            row.Children.Add(unfold);
            return row;
        }

        // ------------------------------------------------------------------ general section

        private UIElement BuildGeneral()
        {
            StackPanel panel = new StackPanel();

            TextBlock version = new TextBlock();
            version.Text = "Version " + WledPlugin.Version + ". An independent project, not affiliated with WLED or SimHub.";
            version.Opacity = 0.7;
            panel.Children.Add(version);
            panel.Children.Add(BuildUpdates());
            panel.Children.Add(BuildFoldButtons());
            panel.Children.Add(BuildDebugLog());

            if (_plugin.OldPluginStillInstalled)
            {
                TextBlock leftover = new TextBlock();
                leftover.Text = "The old version of this plugin, " + Legacy.OldDllName + ", is still in the SimHub folder. "
                    + "Close SimHub and delete that file, or both will drive your strips at once.";
                leftover.TextWrapping = TextWrapping.Wrap;
                leftover.Foreground = Brushes.Orange;
                leftover.Margin = new Thickness(0, 4, 0, 4);
                panel.Children.Add(leftover);
            }

            CheckBox enabled = new CheckBox();
            enabled.Content = "Show game telemetry on WLED devices";
            enabled.IsChecked = Settings.Enabled;
            enabled.Margin = new Thickness(0, 4, 0, 8);
            RoutedEventHandler toggle = delegate
            {
                Settings.Enabled = enabled.IsChecked == true;
                _plugin.SettingsChanged();
            };
            enabled.Checked += toggle;
            enabled.Unchecked += toggle;
            panel.Children.Add(enabled);

            panel.Children.Add(NumberRow("Effect tempo (ms): flash and swap interval, pulse and chase scale with it", Settings.FlashIntervalMs, 50, 5000,
                delegate(int v) { Settings.FlashIntervalMs = v; }));
            panel.Children.Add(NumberRow("Green flag duration (s, 0 = while active)", Settings.GreenDurationSec, 0, 3600,
                delegate(int v) { Settings.GreenDurationSec = v; }));
            panel.Children.Add(NumberRow("Master brightness (%), multiplied by each device's own brightness", Settings.BrightnessPercent, 1, 100,
                delegate(int v) { Settings.BrightnessPercent = v; }));

            TextBlock note = new TextBlock();
            note.Text = "Everything is sent over WLED's UDP realtime protocol: when there is nothing to show the strip returns to its own effect. "
                + "\"Receive UDP realtime\" must be enabled in the WLED sync settings (it is by default).";
            note.TextWrapping = TextWrapping.Wrap;
            note.Opacity = 0.7;
            note.Margin = new Thickness(0, 8, 0, 0);
            panel.Children.Add(note);
            return panel;
        }

        /// <summary>The debug log: a switch, and the two ways to get at what it wrote.</summary>
        private UIElement BuildDebugLog()
        {
            StackPanel row = Row(0, 8);
            CheckBox on = new CheckBox();
            on.Content = "Debug log";
            on.ToolTip = "Write what the plugin does to a file of its own, for reporting a problem. It switches itself off when SimHub restarts. "
                + "Device addresses and user folders are left out";
            on.IsChecked = _plugin.Log.Enabled;
            on.VerticalAlignment = VerticalAlignment.Center;
            on.Margin = new Thickness(0, 0, 16, 0);
            RoutedEventHandler toggle = delegate
            {
                _plugin.SetDebugLog(on.IsChecked == true);
                _status.Text = on.IsChecked == true
                    ? "Debug log on. Reproduce the problem, then press \"Copy report\" and paste it into a new issue on GitHub."
                    : "Debug log off.";
            };
            on.Checked += toggle;
            on.Unchecked += toggle;
            row.Children.Add(on);

            SHButtonSecondary copy = Button("Copy report", "Copy the versions, the setup and the last " + DebugLog.ReportLines
                + " lines of the debug log, ready to paste into an issue on GitHub. Device addresses and user folders are left out");
            copy.Click += delegate
            {
                try
                {
                    Clipboard.SetText(_plugin.DebugReport());
                    _status.Text = "Report copied. Paste it into a new issue on GitHub.";
                }
                catch (Exception ex)
                {
                    _status.Text = "Could not copy the report: " + ex.Message + " The log is in " + _plugin.Log.Folder;
                }
            };
            row.Children.Add(copy);

            SHButtonSecondary folder = Button("Open log folder", "Open the folder that holds " + DebugLog.FileName, true);
            folder.Click += delegate
            {
                try
                {
                    System.IO.Directory.CreateDirectory(_plugin.Log.Folder);
                    System.Diagnostics.Process.Start(_plugin.Log.Folder);
                }
                catch (Exception ex)
                {
                    _status.Text = "Could not open " + _plugin.Log.Folder + ": " + ex.Message;
                }
            };
            row.Children.Add(folder);
            return row;
        }

        // ------------------------------------------------------------------ testing

        /// <summary>
        /// Starts a preview and says so, or explains why nothing would light up.
        /// </summary>
        /// <param name="flag">Which flag, when <paramref name="kind"/> is TestKind.Flag.</param>
        private void RunTest(TestKind kind, TrackFlag flag)
        {
            Feature feature = Preview.FeatureOf(kind);
            string name = LabelOf(feature);

            int segments = 0;
            lock (_plugin.SettingsLock)
            {
                foreach (WledDeviceSettings device in Settings.Devices)
                {
                    if (!device.Enabled || device.Segments == null) continue;
                    foreach (SegmentSettings segment in device.Segments)
                    {
                        if (segment.Shows(feature)) segments++;
                    }
                }
            }
            if (segments == 0)
            {
                _status.Text = "Nothing to test: no segment on a switched-on device has \"" + name + "\" ticked under Shows.";
                return;
            }

            _status.Text = "Testing " + name + " on " + segments + " segment(s).";
            _plugin.Test(kind, flag, kind == TestKind.Tracker ? TrackerTestDurationMs : TestDurationMs);
        }

        private static string LabelOf(Feature feature)
        {
            foreach (ShowsChoice choice in ShowsChoices)
            {
                if (choice.Feature == feature) return choice.Label;
            }
            return feature.ToString();
        }

        /// <summary>One tick under "Shows" on a segment.</summary>
        private sealed class ShowsChoice
        {
            public readonly Feature Feature;
            public readonly string Label;
            public readonly string ToolTip;

            public ShowsChoice(Feature feature, string label, string toolTip)
            {
                Feature = feature;
                Label = label;
                ToolTip = toolTip;
            }
        }

        /// <summary>The ticks under "Shows", in the order they appear on every segment.</summary>
        private static readonly ShowsChoice[] ShowsChoices =
        {
            new ShowsChoice(Feature.Flags, "Flags",
                "Show track flags on this segment"),
            new ShowsChoice(Feature.PitLimiter, "Pit limiter",
                "Show the pit limiter effect on this segment. It takes over from everything else here."),
            new ShowsChoice(Feature.Impact, "Impact",
                "Flash this segment after a hard hit. It takes over from everything else here, the pit limiter included."),
            new ShowsChoice(Feature.StartLights, "Start lights",
                "Show the race start lights on this segment. During the start they take over from flags, rev lights and everything below them here."),
            new ShowsChoice(Feature.LapResult, "Lap result",
                "Flash this segment when a lap was your best of the session or your best ever. For those few seconds it takes over from flags and everything below them here."),
            new ShowsChoice(Feature.WheelSlip, "Lock / spin",
                "Show a locked or spinning wheel on this segment, like ABS / TC. Hidden while a flag or the pit limiter is shown here."),
            new ShowsChoice(Feature.Assists, "ABS / TC",
                "Show ABS and traction control on this segment, on top of rev lights if it shows those. Hidden while a flag or the pit limiter is shown here."),
            new ShowsChoice(Feature.Spotter, "Spotter",
                "Show cars alongside on this segment, over everything except the impact lights and the pit limiter"),
            new ShowsChoice(Feature.Drs, "DRS / P2P",
                "Show DRS and push-to-pass on this segment. Hidden while a flag or the pit limiter is shown here."),
            new ShowsChoice(Feature.Fuel, "Fuel",
                "Show the low fuel warning on this segment. Hidden while a flag or the pit limiter is shown here."),
            new ShowsChoice(Feature.RevLights, "Rev lights",
                "Show rev lights on this segment while driving. A flag or the pit limiter replaces them while active, if this segment shows those too."),
            new ShowsChoice(Feature.Tracker, "Car tracker",
                "Show the car tracker on this segment while driving. Rev lights take its place if this segment shows those too, so give the two separate segments."),
            new ShowsChoice(Feature.Delta, "Delta",
                "Show the delta to best lap on this segment while driving. Rev lights and the car tracker take its place if this segment shows those too."),
            new ShowsChoice(Feature.Gap, "Gap",
                "Show the gap to the cars ahead and behind on this segment while driving. Rev lights, the car tracker and the delta bar take its place if this segment shows those too."),
            new ShowsChoice(Feature.Sectors, "Sectors",
                "Show the sector colours on this segment while driving. Rev lights, the car tracker, the delta bar and the gap bars take their place if this segment shows those too."),
            new ShowsChoice(Feature.Pedals, "Pedals",
                "Show throttle and brake as two bars on this segment while driving. The displays listed before it take its place if this segment shows those too."),
            new ShowsChoice(Feature.GBall, "G-force ball",
                "Show the sideways G-force as a moving dot on this segment while driving. The displays listed before it take its place if this segment shows those too."),
            new ShowsChoice(Feature.Speed, "Speed glow",
                "Colour this segment by speed while driving. The displays listed before it take its place if this segment shows those too."),
            new ShowsChoice(Feature.Gear, "Gear",
                "Matrix segments only: show the gear, with the rev lights as a bar above it"),
            new ShowsChoice(Feature.Tyres, "Tyres",
                "Matrix segments only: show a tyre in each corner, coloured by wear. The gear takes its place if this segment shows that too."),
            new ShowsChoice(Feature.Damage, "Damage",
                "Matrix segments only: show the car's body, coloured by damage, between the tyres"),
            new ShowsChoice(Feature.Idle, "Idle",
                "Show the idle look on this segment while the game runs and it has nothing else to show, instead of going dark or handing the strip back to WLED")
        };

        // ------------------------------------------------------------------ small building blocks

        /// <summary>A horizontal row: the frame every line of the settings screen is built in.</summary>
        private static StackPanel Row(double top = 0, double bottom = 0, double left = 0)
        {
            StackPanel row = new StackPanel();
            row.Orientation = Orientation.Horizontal;
            row.Margin = new Thickness(left, top, 0, bottom);
            return row;
        }

        /// <summary>A button. The caller attaches what it does.</summary>
        /// <param name="spaced">Leave a gap before it, for a button that follows another control.</param>
        private static SHButtonSecondary Button(string label, string toolTip, bool spaced = false)
        {
            SHButtonSecondary button = new SHButtonSecondary();
            button.Content = label;
            if (toolTip != null) button.ToolTip = toolTip;
            if (spaced) button.Margin = new Thickness(ButtonGap, 0, 0, 0);
            // Without this a button with a margin of its own is stretched to the row's
            // height and stands taller than its neighbours.
            button.VerticalAlignment = VerticalAlignment.Center;
            return button;
        }

        /// <summary>A Test button that previews one feature on the strips.</summary>
        private SHButtonSecondary TestButton(TestKind kind, string toolTip)
        {
            SHButtonSecondary button = Button("Test", toolTip);
            button.Click += delegate { RunTest(kind, TrackFlag.None); };
            return button;
        }

        private static TextBlock Label(string text, double leftMargin)
        {
            TextBlock t = new TextBlock();
            t.Text = text;
            t.VerticalAlignment = VerticalAlignment.Center;
            t.Margin = new Thickness(leftMargin, 0, 10, 0);
            return t;
        }

        private static TextBlock Note(string text)
        {
            TextBlock note = new TextBlock();
            note.Text = text;
            note.TextWrapping = TextWrapping.Wrap;
            note.Opacity = 0.7;
            note.Margin = new Thickness(0, 8, 0, 0);
            return note;
        }

        private UIElement NumberRow(string label, int value, int min, int max, Action<int> apply)
        {
            StackPanel row = Row(2, 2);

            TextBox box = new TextBox();
            box.Width = 70;
            box.Text = value.ToString();
            box.LostFocus += delegate
            {
                int v;
                if (!int.TryParse(box.Text.Trim(), out v)) v = value;
                v = Numbers.Clamp(v, min, max);
                value = v;
                box.Text = v.ToString();
                apply(v);
                _plugin.SettingsChanged();
            };
            row.Children.Add(box);
            row.Children.Add(Label(label, 10));
            return row;
        }

        /// <summary>A small labelled number box used inside device rows.</summary>
        private TextBox SmallNumber(Panel row, string label, string tooltip, Func<int> get, int min, int max, Action<int> apply)
        {
            TextBlock caption = Label(label, 0);
            caption.Margin = new Thickness(0, 0, 6, 0);
            caption.Opacity = 0.7;
            row.Children.Add(caption);

            TextBox box = new TextBox();
            box.Width = 55;
            box.Margin = new Thickness(0, 0, 14, 0);
            box.Text = get().ToString();
            box.ToolTip = tooltip;
            box.LostFocus += delegate
            {
                int v;
                if (!int.TryParse(box.Text.Trim(), out v)) v = get();
                apply(Numbers.Clamp(v, min, max));
                // Other fields may have been clamped as a result (segment vs LED count).
                lock (_plugin.SettingsLock) { Settings.Normalize(); }
                _plugin.SettingsChanged();
                if (NumbersChanged != null) NumbersChanged();
            };
            row.Children.Add(box);
            // Show the stored value again whenever something else changed it (clamping, Read from device).
            NumbersChanged += delegate { box.Text = get().ToString(); };
            return box;
        }

        /// <summary>Raised after a device number changes so its row can show clamped values.</summary>
        private event Action NumbersChanged;

        private CheckBox Toggle(string label, string tooltip, bool value, Action<bool> apply)
        {
            CheckBox box = new CheckBox();
            box.Content = label;
            box.ToolTip = tooltip;
            box.IsChecked = value;
            box.Margin = new Thickness(0, 0, 16, 0);
            box.VerticalAlignment = VerticalAlignment.Center;
            RoutedEventHandler toggle = delegate
            {
                apply(box.IsChecked == true);
                _plugin.SettingsChanged();
            };
            box.Checked += toggle;
            box.Unchecked += toggle;
            return box;
        }

        /// <summary>
        /// One colour: a picker to choose it by eye, and a #RRGGBB box to type or paste
        /// an exact value. The two always show the same colour.
        /// </summary>
        private void ColorEditor(Panel row, string tooltip, Func<string> get, Action<string> set)
        {
            TextBox box = new TextBox();
            box.Width = 72;
            box.Margin = new Thickness(0, 0, 12, 0);
            box.Text = get();
            box.ToolTip = tooltip;

            // Picking a colour takes effect at once, so it can be watched on the strip
            // while a test runs. It is saved when the picker closes, not on every step of
            // a drag in its Advanced tab.
            Action<string> showInPicker;
            UIElement picker = ColorPicker.TryCreate(get(), tooltip,
                delegate(string picked)
                {
                    if (picked == get()) return;
                    set(picked);
                    box.Text = picked;
                },
                delegate { _plugin.SettingsChanged(); },
                out showInPicker);

            if (picker == null)
            {
                // No picker available (see ColorPicker.cs): a plain swatch shows the colour.
                Border swatch = new Border();
                swatch.Width = 22;
                swatch.Height = 22;
                swatch.BorderThickness = new Thickness(1);
                swatch.BorderBrush = Brushes.Gray;
                swatch.Margin = new Thickness(0, 0, 6, 0);
                swatch.Background = new SolidColorBrush(ColorPicker.Parse(get()));
                showInPicker = delegate(string hex) { swatch.Background = new SolidColorBrush(ColorPicker.Parse(hex)); };
                picker = swatch;
            }

            box.LostFocus += delegate
            {
                byte r, g, b;
                if (WledSettings.TryParseColor(box.Text, out r, out g, out b))
                {
                    set(ColorPicker.ToHex(Color.FromRgb(r, g, b)));
                    _plugin.SettingsChanged();
                }
                // Typed nonsense: put back what is stored.
                box.Text = get();
                showInPicker(get());
            };

            row.Children.Add(picker);
            row.Children.Add(box);
        }

        /// <summary>A colour to edit, with its name in front.</summary>
        private void ColorField(Panel row, string label, string toolTip, Func<string> get, Action<string> set)
        {
            row.Children.Add(Label(label, 0));
            ColorEditor(row, toolTip, get, set);
        }

        /// <summary>One row with enable, two colours, effect and a test button.</summary>
        private UIElement StateRow(FlagSettings fs, string label, Action test, UIElement extra = null)
        {
            StackPanel row = Row(2, 2);

            CheckBox on = new CheckBox();
            on.Content = label;
            on.Width = LabelColumnWidth;
            on.VerticalAlignment = VerticalAlignment.Center;
            on.IsChecked = fs.Enabled;
            RoutedEventHandler toggle = delegate
            {
                fs.Enabled = on.IsChecked == true;
                _plugin.SettingsChanged();
            };
            on.Checked += toggle;
            on.Unchecked += toggle;
            row.Children.Add(on);

            ColorEditor(row, "Main colour as #RRGGBB",
                delegate { return fs.Color; }, delegate(string v) { fs.Color = v; });
            ColorEditor(row, "Second colour as #RRGGBB: the other side of flash, pulse, chase, alternate and checkered, and the second half of strobe. Not used by solid.",
                delegate { return fs.Color2; }, delegate(string v) { fs.Color2 = v; });

            ComboBox effect = new ComboBox();
            effect.Width = 120;
            effect.Margin = new Thickness(0, 0, 12, 0);
            effect.ToolTip = "Solid: main colour only. Flash: whole strip switches between the two colours. Pulse: smooth fade between them. "
                + "Chase: blocks travelling along the strip. Alternate: two halves that swap. Checkered: small blocks that swap. "
                + "Strobe: the two halves take turns double-flashing, like an emergency vehicle.";
            foreach (FlagEffect e in WledSettings.AllEffects) effect.Items.Add(e);
            effect.SelectedItem = fs.Effect;
            effect.SelectionChanged += delegate
            {
                if (effect.SelectedItem == null) return;
                fs.Effect = (FlagEffect)effect.SelectedItem;
                _plugin.SettingsChanged();
            };
            row.Children.Add(effect);

            if (extra != null) row.Children.Add(extra);

            SHButtonSecondary testButton = Button("Test", null);
            testButton.Click += delegate { test(); };
            row.Children.Add(testButton);
            return row;
        }

        private UIElement AreaPicker(AssistSettings assist)
        {
            ComboBox area = new ComboBox();
            area.Width = 100;
            area.Margin = new Thickness(0, 0, 12, 0);
            area.ToolTip = "Which part of the strip this covers. Start is the device's first LED (or the far end when the device is reversed).";
            foreach (AssistArea a in new[] { AssistArea.Start, AssistArea.End, AssistArea.BothEnds, AssistArea.Full }) area.Items.Add(a);
            area.SelectedItem = assist.Area;
            area.SelectionChanged += delegate
            {
                if (area.SelectedItem == null) return;
                assist.Area = (AssistArea)area.SelectedItem;
                _plugin.SettingsChanged();
            };
            return area;
        }
    }
}

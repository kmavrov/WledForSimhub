// Settings screen: profiles, devices and their segments.
//
// The device list is rebuilt from scratch whenever its structure changes (a device or
// segment added or removed, a profile switched). Edits to a single value only update
// that value.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SimHub.Plugins.Styles;

namespace WledForSimHub
{
    public partial class SettingsControl
    {
        // ------------------------------------------------------------------ profiles

        private UIElement BuildProfiles()
        {
            RebuildProfiles();
            return _profilePanel;
        }

        private void RebuildProfiles()
        {
            _profilePanel.Children.Clear();
            ProfileSettings active;
            List<string> names = new List<string>();
            lock (_plugin.SettingsLock)
            {
                active = Settings.FindProfile(Settings.ActiveProfile);
                foreach (ProfileSettings p in Settings.Profiles) names.Add(p.Name);
            }
            if (active == null) return;

            // ---- which profile
            StackPanel pick = Row();
            _profilePanel.Children.Add(pick);
            pick.Children.Add(Label("Active profile", 0));
            ComboBox list = new ComboBox();
            list.Width = 200;
            list.Margin = new Thickness(0, 0, 12, 0);
            foreach (string n in names) list.Items.Add(n);
            list.SelectedItem = active.Name;
            list.SelectionChanged += delegate
            {
                string chosen = list.SelectedItem as string;
                // The plugin announces the change, which redraws this section.
                if (chosen != null) _plugin.SwitchProfile(chosen);
            };
            pick.Children.Add(list);

            SHButtonSecondary add = Button("New", "Add a profile that starts as a copy of this one");
            add.Click += delegate
            {
                lock (_plugin.SettingsLock) { Settings.AddProfile("", ""); }
                AfterProfileEdit();
            };
            pick.Children.Add(add);

            SHButtonSecondary addCurrent = Button("New for this game and car", "Add a copy of this profile that is used for the game and car you are in right now", true);
            addCurrent.Click += delegate
            {
                string game = _plugin.CurrentGame, car = _plugin.CurrentCar;
                if (game.Length == 0)
                {
                    _status.Text = "No game is known yet: start one, or use New and fill in the game by hand.";
                    return;
                }
                lock (_plugin.SettingsLock) { Settings.AddProfile(game, car); }
                AfterProfileEdit();
            };
            pick.Children.Add(addCurrent);

            if (names.Count > 1)
            {
                SHButtonSecondary delete = Button("Delete", "Delete this profile and its segment layouts", true);
                delete.Click += delegate
                {
                    lock (_plugin.SettingsLock) { Settings.DeleteProfile(active.Name); }
                    AfterProfileEdit();
                };
                pick.Children.Add(delete);
            }

            // ---- what it is for
            StackPanel match = Row(6);
            _profilePanel.Children.Add(match);

            match.Children.Add(Label("Name", 0));
            TextBox name = new TextBox();
            name.Width = 150;
            name.Margin = new Thickness(0, 0, 14, 0);
            name.Text = active.Name;
            name.LostFocus += delegate
            {
                if (name.Text.Trim() == active.Name) return;
                lock (_plugin.SettingsLock)
                {
                    active.Name = Settings.UniqueProfileName(name.Text, active);
                    Settings.ActiveProfile = active.Name;
                }
                AfterProfileEdit();
            };
            match.Children.Add(name);

            match.Children.Add(Label("Game", 0));
            TextBox game2 = new TextBox();
            game2.Width = 150;
            game2.Margin = new Thickness(0, 0, 14, 0);
            game2.Text = active.Game;
            game2.ToolTip = "Game this profile is for, exactly as shown after \"Now:\". Empty = no particular game.";
            game2.LostFocus += delegate
            {
                active.Game = game2.Text.Trim();
                _plugin.SettingsChanged();
            };
            match.Children.Add(game2);

            match.Children.Add(Label("Car contains", 0));
            TextBox car2 = new TextBox();
            car2.Width = 150;
            car2.Margin = new Thickness(0, 0, 14, 0);
            car2.Text = active.Car;
            car2.ToolTip = "Text the car name must contain. Empty = any car of the game.";
            car2.LostFocus += delegate
            {
                active.Car = car2.Text.Trim();
                _plugin.SettingsChanged();
            };
            match.Children.Add(car2);

            // ---- automatic switching
            StackPanel auto = Row(6);
            _profilePanel.Children.Add(auto);
            auto.Children.Add(Toggle("Switch automatically", "When the game or car changes, switch to the profile that names it", Settings.AutoSwitchProfiles,
                delegate(bool v) { Settings.AutoSwitchProfiles = v; }));
            _nowDriving.VerticalAlignment = VerticalAlignment.Center;
            _nowDriving.Opacity = 0.7;
            if (_nowDriving.Parent is Panel) ((Panel)_nowDriving.Parent).Children.Remove(_nowDriving);
            auto.Children.Add(_nowDriving);
            ShowNowDriving();

            _profilePanel.Children.Add(Note("A profile remembers how every device is split into segments and what each segment shows. Colours, effects and limits are shared by all profiles. "
                + "When the game or car changes, the plugin picks the profile that names that game and car, else one that names the game, else the first profile with no game. "
                + "A profile you pick by hand stays until the game or car changes again. Edits to the segments below always go into the active profile."));
        }

        private void ShowNowDriving()
        {
            string game = _plugin.CurrentGame, car = _plugin.CurrentCar;
            _nowDriving.Text = "Now: " + (game.Length > 0 ? game : "no game") + (car.Length > 0 ? " / " + car : "");
        }

        /// <summary>Redraws everything that depends on which profile is active.</summary>
        private void AfterProfileEdit()
        {
            _plugin.SettingsChanged();
            RebuildProfiles();
            RebuildDevices();
        }

        // ------------------------------------------------------------------ devices

        private UIElement BuildDevices()
        {
            StackPanel panel = new StackPanel();

            panel.Children.Add(_devicePanel);

            StackPanel buttons = Row(8);

            SHButtonPrimary discover = new SHButtonPrimary();
            discover.Content = "Discover devices";
            discover.Click += async delegate
            {
                discover.IsEnabled = false;
                _status.Text = "Searching the network for WLED devices...";
                try
                {
                    List<WledInfo> found = await Task.Run(() => WledDiscovery.Discover(2500));
                    int added = 0;
                    lock (_plugin.SettingsLock)
                    {
                        foreach (WledInfo info in found)
                        {
                            if (Settings.Devices.Exists(d => string.Equals(d.Host.Trim(), info.Host, StringComparison.OrdinalIgnoreCase)))
                                continue;
                            WledDeviceSettings device = new WledDeviceSettings();
                            device.Name = info.Name;
                            device.Host = info.Host;
                            device.LedCount = info.LedCount;
                            device.Port = info.UdpPort;
                            // Never start lighting up a strip the user did not pick.
                            device.Enabled = false;
                            Settings.Devices.Add(device);
                            added++;
                        }
                        Settings.Normalize();
                    }
                    _status.Text = "Found " + found.Count + " device(s), " + added + " new. Tick \"On\" for the ones that should show flags.";
                    _plugin.SettingsChanged();
                    RebuildDevices();
                }
                catch (Exception ex)
                {
                    _status.Text = "Discovery failed: " + ex.Message;
                }
                discover.IsEnabled = true;
            };
            buttons.Children.Add(discover);

            SHButtonSecondary add = Button("Add manually", null, true);
            add.Click += delegate
            {
                lock (_plugin.SettingsLock)
                {
                    Settings.Devices.Add(new WledDeviceSettings());
                    Settings.Normalize();
                }
                _plugin.SettingsChanged();
                RebuildDevices();
            };
            buttons.Children.Add(add);
            panel.Children.Add(buttons);

            _status.Margin = new Thickness(0, 8, 0, 0);
            _status.TextWrapping = TextWrapping.Wrap;
            panel.Children.Add(_status);

            RebuildDevices();
            return panel;
        }

        private void RebuildDevices()
        {
            _devicePanel.Children.Clear();
            NumbersChanged = null; // the old rows are gone
            WledDeviceSettings[] devices;
            lock (_plugin.SettingsLock)
            {
                devices = Settings.Devices.ToArray();
            }
            foreach (WledDeviceSettings device in devices)
            {
                _devicePanel.Children.Add(DeviceRow(device));
            }
            if (devices.Length == 0)
            {
                TextBlock empty = new TextBlock();
                empty.Text = "No devices yet.";
                empty.Opacity = 0.7;
                empty.Margin = new Thickness(0, 4, 0, 0);
                _devicePanel.Children.Add(empty);
            }
        }

        private UIElement DeviceRow(WledDeviceSettings device)
        {
            StackPanel card = new StackPanel();
            card.Margin = new Thickness(0, 4, 0, 8);

            // ---- line 1: identity
            StackPanel row = Row();
            card.Children.Add(row);

            CheckBox on = new CheckBox();
            on.Content = "On";
            on.Width = 60;
            on.VerticalAlignment = VerticalAlignment.Center;
            on.IsChecked = device.Enabled;
            on.ToolTip = "Use this device";
            RoutedEventHandler toggle = delegate
            {
                device.Enabled = on.IsChecked == true;
                _plugin.SettingsChanged();
            };
            on.Checked += toggle;
            on.Unchecked += toggle;
            row.Children.Add(on);

            TextBox name = new TextBox();
            name.Width = 160;
            name.Margin = new Thickness(0, 0, 10, 0);
            name.Text = device.Name;
            name.ToolTip = "Name (only used in this list)";
            name.LostFocus += delegate
            {
                device.Name = name.Text.Trim();
                _plugin.SettingsChanged();
            };
            row.Children.Add(name);

            TextBox host = new TextBox();
            host.Width = 160;
            host.Margin = new Thickness(0, 0, 10, 0);
            host.Text = device.Host;
            host.ToolTip = "Host name or IP address";
            host.LostFocus += delegate
            {
                device.Host = host.Text.Trim();
                _plugin.SettingsChanged();
            };
            row.Children.Add(host);

            // ---- line 2: strip options
            StackPanel options = Row(4, 0, 60);
            card.Children.Add(options);

            SmallNumber(options, "LEDs", "Total number of LEDs on the strip", delegate { return device.LedCount; }, 1, 4096,
                delegate(int v) { device.LedCount = v; });
            SmallNumber(options, "Brightness %", "Brightness of this device, on top of the master brightness", delegate { return device.BrightnessPercent; }, 1, 100,
                delegate(int v) { device.BrightnessPercent = v; });

            SHButtonSecondary addSegment = Button("Add segment", "Split the strip: adds a segment after the last one. If the last one runs to the end of the strip it is cut in half to make room.");
            addSegment.Click += delegate
            {
                lock (_plugin.SettingsLock)
                {
                    device.AddSegment();
                    Settings.Normalize();
                }
                _plugin.SettingsChanged();
                RebuildDevices();
            };
            options.Children.Add(addSegment);

            // ---- segments: each one behaves like a device of its own
            SegmentSettings[] segments;
            lock (_plugin.SettingsLock)
            {
                device.EnsureSegments();
                segments = device.Segments.ToArray();
            }
            foreach (SegmentSettings segment in segments)
            {
                card.Children.Add(SegmentRows(device, segment, segments.Length > 1));
            }

            // ---- buttons (line 1)
            SHButtonSecondary detect = Button("Read from device", "Fetch the name and LED count from the device");
            detect.Click += async delegate
            {
                string address = host.Text.Trim();
                if (address.Length == 0)
                {
                    _status.Text = "Enter the host name or IP address first.";
                    return;
                }
                detect.IsEnabled = false;
                try
                {
                    WledInfo info = await Task.Run(() => WledDiscovery.FetchInfo(address));
                    lock (_plugin.SettingsLock)
                    {
                        device.Host = address;
                        device.Name = info.Name;
                        device.LedCount = info.LedCount;
                        device.Port = info.UdpPort;
                        Settings.Normalize();
                    }
                    name.Text = info.Name;
                    if (NumbersChanged != null) NumbersChanged();
                    _status.Text = info.Name + ": " + info.LedCount + " LEDs.";
                    _plugin.SettingsChanged();
                }
                catch (Exception ex)
                {
                    _status.Text = "Could not reach " + address + ": " + ex.Message;
                }
                detect.IsEnabled = true;
            };
            row.Children.Add(detect);

            SHButtonSecondary identify = Button("Identify", "Run a white chase over the whole strip for a few seconds, even if the device is not switched on, to see which strip it is", true);
            identify.Click += delegate
            {
                device.Host = host.Text.Trim();
                _plugin.Identify(device, null, IdentifyDurationMs);
            };
            row.Children.Add(identify);

            SHButtonSecondary remove = Button("Remove", null, true);
            remove.Click += delegate
            {
                lock (_plugin.SettingsLock)
                {
                    Settings.Devices.Remove(device);
                }
                _plugin.SettingsChanged();
                RebuildDevices();
            };
            row.Children.Add(remove);
            return card;
        }

        // ------------------------------------------------------------------ segments

        /// <summary>Two lines for one segment: its range, then what it shows.</summary>
        private UIElement SegmentRows(WledDeviceSettings device, SegmentSettings segment, bool removable)
        {
            StackPanel block = new StackPanel();
            block.Margin = new Thickness(60, 8, 0, 0);

            StackPanel range = Row();
            block.Children.Add(range);

            TextBox name = new TextBox();
            name.Width = 110;
            name.Margin = new Thickness(0, 0, 14, 0);
            name.Text = segment.Name;
            name.ToolTip = "Segment name (only used in this list)";
            name.LostFocus += delegate
            {
                segment.Name = name.Text.Trim();
                _plugin.SettingsChanged();
            };
            range.Children.Add(name);

            SmallNumber(range, "First LED", "First LED of this segment, counting from 0", delegate { return segment.Start; }, 0, 4095,
                delegate(int v) { segment.Start = v; });
            SmallNumber(range, "Count", "How many LEDs this segment has, 0 = to the end of the strip. LEDs that belong to no segment stay dark while the plugin has the strip.", delegate { return segment.Length; }, 0, 4096,
                delegate(int v) { segment.Length = v; });
            SmallNumber(range, "Brightness %", "Brightness of this segment, on top of the master and device brightness", delegate { return segment.BrightnessPercent; }, 1, 100,
                delegate(int v) { segment.BrightnessPercent = v; });
            range.Children.Add(Toggle("Reverse", "Draw this segment from its far end towards its first LED", segment.Reverse,
                delegate(bool v) { segment.Reverse = v; }));

            SHButtonSecondary identify = Button("Identify", "Run a white chase on this segment only for a few seconds. The chase runs in the segment's drawing direction. "
                + "A matrix shows a green top row, a red left column and a white top left corner instead");
            identify.Click += delegate { _plugin.Identify(device, segment, IdentifyDurationMs); };
            range.Children.Add(identify);

            if (removable)
            {
                SHButtonSecondary remove = Button("Remove segment", null, true);
                remove.Click += delegate
                {
                    lock (_plugin.SettingsLock)
                    {
                        device.Segments.Remove(segment);
                        Settings.Normalize();
                    }
                    _plugin.SettingsChanged();
                    RebuildDevices();
                };
                range.Children.Add(remove);
            }

            block.Children.Add(MatrixRow(segment));

            StackPanel shows = Row(4);
            block.Children.Add(shows);
            TextBlock showsLabel = Label("Shows", 0);
            showsLabel.Opacity = 0.7;
            shows.Children.Add(showsLabel);
            foreach (ShowsChoice choice in ShowsChoices)
            {
                Feature feature = choice.Feature; // a copy for the delegate below to capture
                shows.Children.Add(Toggle(choice.Label, choice.ToolTip, segment.Shows(feature),
                    delegate(bool ticked) { segment.SetShows(feature, ticked); }));
            }
            return block;
        }

        /// <summary>The line that turns a segment into a matrix and says how the panel is wired.</summary>
        private UIElement MatrixRow(SegmentSettings segment)
        {
            StackPanel row = Row(4);
            TextBlock label = Label("Matrix", 0);
            label.Opacity = 0.7;
            row.Children.Add(label);
            SmallNumber(row, "Columns", "Width of the LED matrix. Leave columns and rows at 0 for a strip. "
                + "The segment needs at least columns x rows LEDs, or it is treated as a strip",
                delegate { return segment.MatrixWidth; }, 0, Matrix.MaxSide, delegate(int v) { segment.MatrixWidth = v; });
            SmallNumber(row, "Rows", "Height of the LED matrix. Leave columns and rows at 0 for a strip",
                delegate { return segment.MatrixHeight; }, 0, Matrix.MaxSide, delegate(int v) { segment.MatrixHeight = v; });
            foreach (WiringChoice choice in WiringChoices)
            {
                WiringChoice wiring = choice; // a copy for the delegate below to capture
                row.Children.Add(Toggle(wiring.Label, wiring.ToolTip, wiring.Get(segment), delegate(bool v) { wiring.Set(segment, v); }));
            }
            return row;
        }

        /// <summary>One wiring option of a matrix, as shown in its row.</summary>
        private sealed class WiringChoice
        {
            public readonly string Label;
            public readonly string ToolTip;
            public readonly Func<SegmentSettings, bool> Get;
            public readonly Action<SegmentSettings, bool> Set;

            public WiringChoice(string label, string toolTip, Func<SegmentSettings, bool> get, Action<SegmentSettings, bool> set)
            {
                Label = label;
                ToolTip = toolTip;
                Get = get;
                Set = set;
            }
        }

        private const string WiringNote = " Leave the wiring options unticked when the panel is set up in WLED's own 2D configuration. "
            + "Identify shows whether they are right: green on top, red on the left";

        private static readonly WiringChoice[] WiringChoices =
        {
            new WiringChoice("From right", "The panel's first LED is on its right side." + WiringNote,
                delegate(SegmentSettings s) { return s.MatrixFromRight; }, delegate(SegmentSettings s, bool v) { s.MatrixFromRight = v; }),
            new WiringChoice("From bottom", "The panel's first LED is at its bottom." + WiringNote,
                delegate(SegmentSettings s) { return s.MatrixFromBottom; }, delegate(SegmentSettings s, bool v) { s.MatrixFromBottom = v; }),
            new WiringChoice("In columns", "The LEDs run up and down the panel instead of across it." + WiringNote,
                delegate(SegmentSettings s) { return s.MatrixColumns; }, delegate(SegmentSettings s, bool v) { s.MatrixColumns = v; }),
            new WiringChoice("Zig-zag", "Every second row (or column) runs the other way." + WiringNote,
                delegate(SegmentSettings s) { return s.MatrixZigZag; }, delegate(SegmentSettings s, bool v) { s.MatrixZigZag = v; })
        };
    }
}

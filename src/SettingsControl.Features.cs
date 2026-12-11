// Settings screen: one section per feature, in the order the README describes them.
//
// Most sections are a row or two from the shared building blocks (StateRow for a look
// with two colours and an effect, NumberRow, ColorEditor, Toggle) and a note.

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
        // ------------------------------------------------------------------ flags

        private UIElement BuildFlags()
        {
            StackPanel panel = new StackPanel();
            foreach (TrackFlag flag in WledSettings.AllFlags)
            {
                FlagSettings fs = Settings.Find(flag);
                if (fs != null) panel.Children.Add(FlagRow(fs));
            }
            TextBlock note = new TextBlock();
            note.Text = "When several flags are active the most important one wins: black, checkered, yellow, blue, orange, white, green. "
                + "Each flag has a main colour, a second colour and an effect. Test lights every device that is switched on for a few seconds.";
            note.TextWrapping = TextWrapping.Wrap;
            note.Opacity = 0.7;
            note.Margin = new Thickness(0, 8, 0, 0);
            panel.Children.Add(note);
            return panel;
        }

        private UIElement FlagRow(FlagSettings fs)
        {
            return StateRow(fs, fs.Flag.ToString(), delegate { RunTest(TestKind.Flag, fs.Flag); });
        }

        // ------------------------------------------------------------------ pit limiter

        private UIElement BuildPitLimiter()
        {
            StackPanel panel = new StackPanel();
            panel.Children.Add(StateRow(Settings.PitLimiter, "Pit limiter", delegate { RunTest(TestKind.PitLimiter, TrackFlag.None); }));
            panel.Children.Add(Note("Shown while the pit limiter is on, on segments with \"Pit limiter\" ticked. It replaces flags and rev lights on those devices."));
            return panel;
        }

        // ------------------------------------------------------------------ impact lights

        private UIElement BuildImpact()
        {
            ImpactSettings impact = Settings.Impact;
            StackPanel panel = new StackPanel();
            panel.Children.Add(StateRow(impact, "Impact", delegate { RunTest(TestKind.Impact, TrackFlag.None); }));
            panel.Children.Add(NumberRow("Flash at this G-force or more, in tenths of a G (100 = 10 G)", impact.ThresholdTenths, 5, 500,
                delegate(int v) { impact.ThresholdTenths = v; }));
            panel.Children.Add(NumberRow("Keep flashing for this many seconds after the hit", impact.HoldSeconds, 1, 60,
                delegate(int v) { impact.HoldSeconds = v; }));
            panel.Children.Add(Note("Flashes segments with \"Impact\" ticked when the car's G-force reaches the limit, which is what a crash or a hard hit does. "
                + "It takes over from everything else on those segments. The default is blue on both halves, like an ambulance: make the second colour red for a police car. "
                + "The G-force counts braking and cornering too, and leaves out the vertical part, so set the limit above what the car reaches on its own: "
                + "about 2 G for a GT car, up to 5 or 6 for a fast single-seater. Not every game reports accelerations; for those SimHub's figure from the change in speed is used."));
            return panel;
        }

        // ------------------------------------------------------------------ race start lights

        private UIElement BuildStartLights()
        {
            StartLightSettings start = Settings.StartLights;
            StackPanel panel = new StackPanel();

            StackPanel row = Row(2, 2);
            CheckBox on = Toggle("Start lights", "Show the race start sequence", start.Enabled, delegate(bool v) { start.Enabled = v; });
            on.Width = LabelColumnWidth;
            on.Margin = new Thickness(0);
            row.Children.Add(on);
            ColorField(row, "Lights", "Colour of a start light that is on, #RRGGBB", delegate { return start.Color; }, delegate(string v) { start.Color = v; });
            ColorField(row, "Go", "Colour of the whole segment when the race starts, #RRGGBB", delegate { return start.GoColor; }, delegate(string v) { start.GoColor = v; });
            row.Children.Add(TestButton(TestKind.StartLights, "Five lights come on one by one, then go"));
            panel.Children.Add(row);

            panel.Children.Add(NumberRow("Show the go colour for this many seconds (0 = not at all)", start.GoSeconds, 0, 30,
                delegate(int v) { start.GoSeconds = v; }));
            panel.Children.Add(Note("Mirrors the game's start lights on segments with \"Start lights\" ticked: the segment is divided into one block per light, and the blocks come on as the lights do. "
                + "When the lights go out the whole segment shows the go colour for a moment. During the start it takes over from flags, rev lights and the rest; only the impact lights and the pit limiter come first. "
                + "The number of lights is the game's; five are assumed when it does not say. Not every game reports its start lights."));
            return panel;
        }

        // ------------------------------------------------------------------ lap result flash

        private UIElement BuildLapResult()
        {
            StackPanel panel = new StackPanel();
            panel.Children.Add(StateRow(Settings.LapSessionBest, "Session best", delegate { RunTest(TestKind.LapSessionBest, TrackFlag.None); }));
            panel.Children.Add(StateRow(Settings.LapAllTimeBest, "All-time best", delegate { RunTest(TestKind.LapAllTimeBest, TrackFlag.None); }));
            panel.Children.Add(NumberRow("Show it for this many seconds", Settings.LapFlashSeconds, 1, 30,
                delegate(int v) { Settings.LapFlashSeconds = v; }));
            panel.Children.Add(Note("Flashes segments with \"Lap result\" ticked as you cross the line, when the lap was your best of the session, "
                + "or your best ever with this car on this track, which wins when both are true. A lap that is neither shows nothing. "
                + "For those seconds it takes over from flags and what is below them. The first timed lap of a session is always a session best."));
            return panel;
        }

        // ------------------------------------------------------------------ rev lights

        private UIElement BuildRevLights()
        {
            RevLightSettings rev = Settings.RevLights;
            StackPanel panel = new StackPanel();

            panel.Children.Add(NumberRow("First LED lights at this % of the redline", rev.StartPercent, 0, 98,
                delegate(int v)
                {
                    rev.StartPercent = v;
                    if (rev.ShiftPercent <= v) rev.ShiftPercent = v + 1;
                }));
            panel.Children.Add(NumberRow("Bar is full, and the shift flash starts, at this % of the redline", rev.ShiftPercent, 1, 100,
                delegate(int v) { rev.ShiftPercent = Math.Max(v, rev.StartPercent + 1); }));

            StackPanel colors = Row(6, 2);
            ColorField(colors, "Bar colours", "First half of the bar, #RRGGBB", delegate { return rev.ColorLow; }, delegate(string v) { rev.ColorLow = v; });
            ColorEditor(colors, "Next 30% of the bar, #RRGGBB", delegate { return rev.ColorMid; }, delegate(string v) { rev.ColorMid = v; });
            ColorEditor(colors, "Last 20% of the bar, #RRGGBB", delegate { return rev.ColorHigh; }, delegate(string v) { rev.ColorHigh = v; });
            panel.Children.Add(colors);

            StackPanel shift = Row(2, 2);
            CheckBox shiftFlash = Toggle("Shift flash", "Flash the whole bar in the shift colour once the shift point is reached", rev.ShiftFlash,
                delegate(bool v) { rev.ShiftFlash = v; });
            shiftFlash.Width = 110;
            shiftFlash.Margin = new Thickness(0);
            shift.Children.Add(shiftFlash);
            ColorEditor(shift, "Shift flash colour, #RRGGBB", delegate { return rev.ShiftColor; }, delegate(string v) { rev.ShiftColor = v; });
            shift.Children.Add(Toggle("Fill from both ends", "Grow the bar from both ends towards the middle instead of from one end", rev.Mirrored,
                delegate(bool v) { rev.Mirrored = v; }));
            shift.Children.Add(TestButton(TestKind.RevLights, "Sweep the bar up to the shift point"));
            panel.Children.Add(shift);

            panel.Children.Add(Note("Shown while driving on segments with \"Rev lights\" ticked; the strip stays dark below the first LED's RPM. "
                + "The redline comes from SimHub's car settings (per gear when the car has it), otherwise from the game's maximum RPM. "
                + "The bar runs from the device's first LED; use Reverse on the device to flip it."));
            return panel;
        }

        // ------------------------------------------------------------------ ABS / traction control

        private UIElement BuildAssists()
        {
            StackPanel panel = new StackPanel();
            panel.Children.Add(StateRow(Settings.Abs, "ABS", delegate { RunTest(TestKind.Abs, TrackFlag.None); }, AreaPicker(Settings.Abs)));
            panel.Children.Add(StateRow(Settings.Tc, "Traction control", delegate { RunTest(TestKind.Tc, TrackFlag.None); }, AreaPicker(Settings.Tc)));
            panel.Children.Add(NumberRow("Tempo (ms) of the ABS / TC effects", Settings.AssistIntervalMs, 30, 2000,
                delegate(int v) { Settings.AssistIntervalMs = v; }));
            panel.Children.Add(NumberRow("Size of the Start / End areas, % of the strip", Settings.AssistSizePercent, 1, 100,
                delegate(int v) { Settings.AssistSizePercent = v; }));
            panel.Children.Add(Note("Shown while ABS or traction control is intervening, on segments with \"ABS / TC\" ticked. "
                + "They are drawn over their area on top of the rev lights, and are hidden while a flag or the pit limiter is shown on that device. "
                + "Not every game reports them."));
            return panel;
        }

        // ------------------------------------------------------------------ spotter

        private UIElement BuildSpotter()
        {
            StackPanel panel = new StackPanel();
            panel.Children.Add(StateRow(Settings.SpotterLeft, "Car left", delegate { RunTest(TestKind.SpotterLeft, TrackFlag.None); }, AreaPicker(Settings.SpotterLeft)));
            panel.Children.Add(StateRow(Settings.SpotterRight, "Car right", delegate { RunTest(TestKind.SpotterRight, TrackFlag.None); }, AreaPicker(Settings.SpotterRight)));
            panel.Children.Add(NumberRow("Size of the Start / End areas, % of the strip", Settings.SpotterSizePercent, 1, 100,
                delegate(int v) { Settings.SpotterSizePercent = v; }));
            StackPanel grow = Row(4, 2);
            grow.Children.Add(Toggle("Grow as the car gets closer", "Instead of a fixed size, the light starts at a fifth of its size and grows to full size as the car alongside closes in", Settings.SpotterGrow,
                delegate(bool v) { Settings.SpotterGrow = v; }));
            panel.Children.Add(grow);
            panel.Children.Add(NumberRow("Full size at this distance or closer (the game's unit, normally metres)", Settings.SpotterNearDistance, 0, 99,
                delegate(int v)
                {
                    Settings.SpotterNearDistance = v;
                    if (Settings.SpotterFarDistance <= v) Settings.SpotterFarDistance = v + 1;
                }));
            panel.Children.Add(NumberRow("Smallest size at this distance or further", Settings.SpotterFarDistance, 1, 100,
                delegate(int v) { Settings.SpotterFarDistance = Math.Max(v, Settings.SpotterNearDistance + 1); }));
            panel.Children.Add(Note("Lights one end of the strip while a car is alongside, on segments with \"Spotter\" ticked. "
                + "By default left is the start of the strip and right is the end: swap the areas, or tick Reverse on the device, if your strip runs the other way. "
                + "It is drawn over flags, rev lights and the car tracker, but not over the impact lights or the pit limiter. Animated effects use the ABS / TC tempo. Not every game reports cars alongside."));
            return panel;
        }

        // ------------------------------------------------------------------ DRS / push-to-pass

        private UIElement BuildDrs()
        {
            StackPanel panel = new StackPanel();
            panel.Children.Add(StateRow(Settings.DrsAvailable, "DRS available", delegate { RunTest(TestKind.DrsAvailable, TrackFlag.None); }, AreaPicker(Settings.DrsAvailable)));
            panel.Children.Add(StateRow(Settings.DrsActive, "DRS open", delegate { RunTest(TestKind.DrsActive, TrackFlag.None); }, AreaPicker(Settings.DrsActive)));
            panel.Children.Add(StateRow(Settings.PushToPass, "Push-to-pass", delegate { RunTest(TestKind.PushToPass, TrackFlag.None); }, AreaPicker(Settings.PushToPass)));
            panel.Children.Add(Note("Shown on segments with \"DRS / P2P\" ticked, over their area on top of rev lights, the car tracker and the other bars (the area size is the ABS / TC one). "
                + "While DRS is open its look replaces the \"available\" one. Only games and cars that have DRS or push-to-pass report them."));
            return panel;
        }

        // ------------------------------------------------------------------ fuel warning

        private UIElement BuildFuel()
        {
            StackPanel panel = new StackPanel();
            panel.Children.Add(StateRow(Settings.Fuel, "Low fuel", delegate { RunTest(TestKind.Fuel, TrackFlag.None); }, AreaPicker(Settings.Fuel)));
            panel.Children.Add(NumberRow("Warn when this many laps of fuel or fewer are left (0 = use SimHub's own fuel alert for the car)", Settings.FuelWarningLaps, 0, 100,
                delegate(int v) { Settings.FuelWarningLaps = v; }));
            panel.Children.Add(Note("Shown on segments with \"Fuel\" ticked for as long as fuel is low. It covers its area on top of rev lights, the car tracker or idle, "
                + "so with the default Full area it is best on a small segment of its own; pick Start or End to share a segment (their size is the ABS / TC area size). "
                + "The laps left are SimHub's estimate, which needs a lap or two of driving before it appears."));
            return panel;
        }

        // ------------------------------------------------------------------ car tracker

        private UIElement BuildTracker()
        {
            TrackerSettings tracker = Settings.Tracker;
            StackPanel panel = new StackPanel();

            StackPanel colors = Row(2, 2);
            ColorField(colors, "You", "Your car, #RRGGBB", delegate { return tracker.PlayerColor; }, delegate(string v) { tracker.PlayerColor = v; });
            ColorField(colors, "Cars ahead", "Cars classified ahead of you, #RRGGBB", delegate { return tracker.AheadColor; }, delegate(string v) { tracker.AheadColor = v; });
            ColorField(colors, "Cars behind", "Cars classified behind you, #RRGGBB", delegate { return tracker.BehindColor; }, delegate(string v) { tracker.BehindColor = v; });
            ColorField(colors, "Start/finish", "Start/finish line marker, #RRGGBB", delegate { return tracker.StartFinishColor; }, delegate(string v) { tracker.StartFinishColor = v; });
            panel.Children.Add(colors);

            StackPanel marks = Row(2, 2);
            CheckBox markLapped = Toggle("Mark lapped cars", "Give cars on a different lap from you their own colours instead of the ahead / behind ones", tracker.MarkLapped,
                delegate(bool v) { tracker.MarkLapped = v; });
            markLapped.Margin = new Thickness(0, 0, 10, 0);
            marks.Children.Add(markLapped);
            ColorField(marks, "Lapping you", "A car a lap or more ahead of you, #RRGGBB", delegate { return tracker.LappingColor; }, delegate(string v) { tracker.LappingColor = v; });
            ColorField(marks, "Backmarker", "A car a lap or more behind you, #RRGGBB", delegate { return tracker.BackmarkerColor; }, delegate(string v) { tracker.BackmarkerColor = v; });
            CheckBox markClasses = Toggle("Mark other classes", "Give cars of another class their own colour, whatever their position", tracker.MarkOtherClasses,
                delegate(bool v) { tracker.MarkOtherClasses = v; });
            markClasses.Margin = new Thickness(0, 0, 10, 0);
            marks.Children.Add(markClasses);
            ColorEditor(marks, "Cars of another class, #RRGGBB", delegate { return tracker.OtherClassColor; }, delegate(string v) { tracker.OtherClassColor = v; });
            panel.Children.Add(marks);

            panel.Children.Add(NumberRow("LEDs used for your car", tracker.PlayerSize, 1, 25,
                delegate(int v) { tracker.PlayerSize = v; }));
            panel.Children.Add(NumberRow("Start/finish line position along the strip, % (not used when centred)", tracker.StartFinishPercent, 0, 99,
                delegate(int v) { tracker.StartFinishPercent = v; }));

            panel.Children.Add(NumberRow("Cars to show ahead of you on the road, nearest first (0 = all)", tracker.MaxCarsAhead, 0, 200,
                delegate(int v) { tracker.MaxCarsAhead = v; }));
            panel.Children.Add(NumberRow("Cars to show behind you on the road, nearest first (0 = all)", tracker.MaxCarsBehind, 0, 200,
                delegate(int v) { tracker.MaxCarsBehind = v; }));
            panel.Children.Add(NumberRow("Hide cars more than this many seconds away from you (0 = no limit)", tracker.MaxGapSeconds, 0, 3600,
                delegate(int v) { tracker.MaxGapSeconds = v; }));

            StackPanel toggles = Row(4, 2);
            toggles.Children.Add(Toggle("Show other cars", "Draw a dot for every other car", tracker.ShowOpponents,
                delegate(bool v) { tracker.ShowOpponents = v; }));
            toggles.Children.Add(Toggle("Hide cars in the pits", "Leave out cars that are in the pit lane or their pit box", tracker.HidePitCars,
                delegate(bool v) { tracker.HidePitCars = v; }));
            toggles.Children.Add(Toggle("Keep me centred", "Keep your car in the middle of the strip and move the lap past it. Better for a straight strip; leave off for a strip laid out as a loop.", tracker.Centered,
                delegate(bool v) { tracker.Centered = v; }));
            toggles.Children.Add(Toggle("Start/finish marker", "Light one LED at the start/finish line", tracker.ShowStartFinish,
                delegate(bool v) { tracker.ShowStartFinish = v; }));
            toggles.Children.Add(TestButton(TestKind.Tracker, "Drive one lap through a few slower cars"));
            panel.Children.Add(toggles);

            panel.Children.Add(Note("The strip is the lap unrolled: one dot per car at its position around the track, on segments with \"Car tracker\" ticked. "
                + "The colours follow the race classification (ahead or behind you in the standings), while the \"cars to show\" limits count the nearest cars on the road. "
                + "The test pretends a lap takes 90 seconds, so the time limit can be tried. "
                + "Flags and the pit limiter replace it while active; a device that also shows rev lights shows those instead. Not every game reports other cars."));
            return panel;
        }

        // ------------------------------------------------------------------ delta to best lap

        private UIElement BuildDelta()
        {
            DeltaSettings delta = Settings.Delta;
            StackPanel panel = new StackPanel();

            StackPanel colors = Row(2, 2);
            ColorField(colors, "Gaining", "Faster than the reference lap, #RRGGBB", delegate { return delta.GainColor; }, delegate(string v) { delta.GainColor = v; });
            ColorField(colors, "Losing", "Slower than the reference lap, #RRGGBB", delegate { return delta.LossColor; }, delegate(string v) { delta.LossColor = v; });
            ColorField(colors, "Middle marker", "The LED in the middle of the segment, #RRGGBB (#000000 hides it)", delegate { return delta.CenterColor; }, delegate(string v) { delta.CenterColor = v; });
            colors.Children.Add(Toggle("Compare with all-time best", "Use the all-time best lap as the reference instead of the best lap of this session", delta.UseAllTimeBest,
                delegate(bool v) { delta.UseAllTimeBest = v; }));
            colors.Children.Add(TestButton(TestKind.Delta, "Swing from a full gain to a full loss and back"));
            panel.Children.Add(colors);

            panel.Children.Add(NumberRow("The bar is full at this many tenths of a second (10 = one second)", delta.FullScaleTenths, 1, 600,
                delegate(int v) { delta.FullScaleTenths = v; }));
            panel.Children.Add(Note("Shown while driving on segments with \"Delta\" ticked: the bar grows from the middle towards the end of the segment while you gain time on your best lap, "
                + "and towards the start while you lose it. Tick Reverse on the segment to swap the sides. There is nothing to show until a reference lap exists."));
            return panel;
        }

        // ------------------------------------------------------------------ gap bars

        private UIElement BuildGap()
        {
            GapSettings gap = Settings.Gap;
            StackPanel panel = new StackPanel();

            StackPanel colors = Row(2, 2);
            ColorField(colors, "Car ahead", "Bar for the car ahead of you in the standings, #RRGGBB", delegate { return gap.AheadColor; }, delegate(string v) { gap.AheadColor = v; });
            ColorField(colors, "Car behind", "Bar for the car behind you in the standings, #RRGGBB", delegate { return gap.BehindColor; }, delegate(string v) { gap.BehindColor = v; });
            ColorField(colors, "You", "The LED in the middle of the segment, #RRGGBB", delegate { return gap.CenterColor; }, delegate(string v) { gap.CenterColor = v; });
            colors.Children.Add(TestButton(TestKind.Gap, "You catch the car ahead while the car behind drops away"));
            panel.Children.Add(colors);

            panel.Children.Add(NumberRow("A bar starts to appear below this gap, in tenths of a second (30 = three seconds)", gap.FullScaleTenths, 1, 6000,
                delegate(int v) { gap.FullScaleTenths = v; }));
            panel.Children.Add(Note("Shown while driving on segments with \"Gap\" ticked. You are the LED in the middle. The bar towards the end of the segment is the car one place ahead of you: it grows as you catch it and fills its half when you are on its bumper. "
                + "The bar towards the start is the car one place behind, growing as it catches you. Tick Reverse on the segment to swap the sides. Not every game reports gaps."));
            return panel;
        }

        // ------------------------------------------------------------------ sector colours

        private UIElement BuildSectors()
        {
            SectorSettings sectors = Settings.Sectors;
            StackPanel panel = new StackPanel();

            StackPanel colors = Row(2, 2);
            ColorField(colors, "Your best", "Your best time in that sector, #RRGGBB", delegate { return sectors.BestColor; }, delegate(string v) { sectors.BestColor = v; });
            ColorField(colors, "Faster", "Faster than the same sector of your best lap, #RRGGBB", delegate { return sectors.FasterColor; }, delegate(string v) { sectors.FasterColor = v; });
            ColorField(colors, "Slower", "Slower than the same sector of your best lap, #RRGGBB", delegate { return sectors.SlowerColor; }, delegate(string v) { sectors.SlowerColor = v; });
            colors.Children.Add(TestButton(TestKind.Sectors, "Three sectors come in one after another, one of each kind"));
            panel.Children.Add(colors);

            panel.Children.Add(NumberRow("At the start of a lap, keep showing the lap just finished for this many seconds", sectors.HoldSeconds, 0, 60,
                delegate(int v) { sectors.HoldSeconds = v; }));
            panel.Children.Add(Note("Shown while driving on segments with \"Sectors\" ticked: the segment is divided into three blocks, and each lights up when its sector is completed. "
                + "A sector is compared with your best time in it and with the same sector of your best lap. Not every game reports sector times."));
            return panel;
        }

        // ------------------------------------------------------------------ pedal bars

        private UIElement BuildPedals()
        {
            PedalSettings pedals = Settings.Pedals;
            StackPanel panel = new StackPanel();

            StackPanel colors = Row(2, 2);
            ColorField(colors, "Throttle", "Throttle bar, #RRGGBB", delegate { return pedals.ThrottleColor; }, delegate(string v) { pedals.ThrottleColor = v; });
            ColorField(colors, "Brake", "Brake bar, #RRGGBB", delegate { return pedals.BrakeColor; }, delegate(string v) { pedals.BrakeColor = v; });
            ColorField(colors, "Middle marker", "The LED in the middle of the segment, #RRGGBB (#000000 hides it)", delegate { return pedals.CenterColor; }, delegate(string v) { pedals.CenterColor = v; });
            colors.Children.Add(TestButton(TestKind.Pedals, "Accelerate, then brake"));
            panel.Children.Add(colors);

            panel.Children.Add(Note("Shown while driving on segments with \"Pedals\" ticked: the throttle bar grows from the middle towards the end of the segment, "
                + "the brake bar from the middle towards the start. Tick Reverse on the segment to swap the sides."));
            return panel;
        }

        // ------------------------------------------------------------------ wheel lock / wheelspin

        private UIElement BuildWheelSlip()
        {
            StackPanel panel = new StackPanel();
            panel.Children.Add(StateRow(Settings.WheelLock, "Wheel lock", delegate { RunTest(TestKind.WheelLock, TrackFlag.None); }, AreaPicker(Settings.WheelLock)));
            panel.Children.Add(StateRow(Settings.WheelSpin, "Wheelspin", delegate { RunTest(TestKind.WheelSpin, TrackFlag.None); }, AreaPicker(Settings.WheelSpin)));
            panel.Children.Add(NumberRow("A wheel is locked or spinning when it differs from the others by this %", Settings.WheelSlipPercent, 5, 90,
                delegate(int v) { Settings.WheelSlipPercent = v; }));
            panel.Children.Add(Note("Shown on segments with \"Lock / spin\" ticked, over their area like ABS / TC, with the same tempo and area size. "
                + "A lock is a wheel turning clearly slower than the fastest one while you brake; wheelspin is a wheel turning clearly faster than the slowest one under power. "
                + "Raise the percentage if tight corners set it off. A car spinning all its driven wheels equally on four-wheel drive is not seen. Not every game reports wheel speeds."));
            return panel;
        }

        // ------------------------------------------------------------------ G-force ball

        private UIElement BuildBall()
        {
            BallSettings ball = Settings.GBall;
            StackPanel panel = new StackPanel();

            StackPanel colors = Row(2, 2);
            ColorField(colors, "Dot", "Colour of the dot, #RRGGBB", delegate { return ball.Color; }, delegate(string v) { ball.Color = v; });
            colors.Children.Add(TestButton(TestKind.GBall, "Swing to one side and the other"));
            panel.Children.Add(colors);

            panel.Children.Add(NumberRow("LEDs used for the dot", ball.SizeLeds, 1, 25,
                delegate(int v) { ball.SizeLeds = v; }));
            panel.Children.Add(NumberRow("The dot reaches the end of the segment at this many tenths of a G (30 = 3 G)", ball.FullScaleTenths, 5, 100,
                delegate(int v) { ball.FullScaleTenths = v; }));
            panel.Children.Add(Note("Shown while driving on segments with \"G-force ball\" ticked: a dot rests in the middle and moves towards one end as the sideways G-force grows. "
                + "Which way is left depends on the game: tick Reverse on the segment if it moves the wrong way. Not every game reports accelerations."));
            return panel;
        }

        // ------------------------------------------------------------------ speed glow

        private UIElement BuildSpeed()
        {
            SpeedSettings speed = Settings.Speed;
            StackPanel panel = new StackPanel();

            StackPanel colors = Row(2, 2);
            ColorField(colors, "Standing still", "Colour at no speed, #RRGGBB", delegate { return speed.SlowColor; }, delegate(string v) { speed.SlowColor = v; });
            ColorField(colors, "Top speed", "Colour at the top speed and above, #RRGGBB", delegate { return speed.FastColor; }, delegate(string v) { speed.FastColor = v; });
            colors.Children.Add(TestButton(TestKind.Speed, "From standstill to the top speed"));
            panel.Children.Add(colors);

            panel.Children.Add(NumberRow("Top speed, km/h", speed.TopSpeedKmh, 50, 500,
                delegate(int v) { speed.TopSpeedKmh = v; }));
            panel.Children.Add(Note("Shown while driving on segments with \"Speed glow\" ticked: the whole segment takes a colour between the two, by how fast you are going. "
                + "It is the last display before idle, so it suits a segment that shows nothing else."));
            return panel;
        }

        // ------------------------------------------------------------------ matrix displays

        private UIElement BuildGear()
        {
            GearSettings gear = Settings.Gear;
            StackPanel panel = new StackPanel();

            StackPanel colors = Row(2, 2);
            ColorField(colors, "Gear", "Colour of the gear, #RRGGBB", delegate { return gear.Color; }, delegate(string v) { gear.Color = v; });
            ColorField(colors, "At the shift point", "Colour of the gear when it is time to shift, #RRGGBB",
                delegate { return gear.ShiftColor; }, delegate(string v) { gear.ShiftColor = v; });
            colors.Children.Add(Toggle("Rev bar", "Show the rev lights as a bar along the top of the panel, in the colours of the rev lights section",
                gear.ShowRevBar, delegate(bool v) { gear.ShowRevBar = v; }));
            colors.Children.Add(TestButton(TestKind.Gear, "Up through six gears, revving to the shift point in each"));
            panel.Children.Add(colors);

            panel.Children.Add(Note("Shown while driving on matrix segments with \"Gear\" ticked: the gear as large as the panel allows. "
                + "The start and shift points and the shift flash are those of the rev lights section."));
            return panel;
        }

        private UIElement BuildCar()
        {
            TyreSettings tyres = Settings.Tyres;
            DamageSettings damage = Settings.Damage;
            StackPanel panel = new StackPanel();

            StackPanel tyreColors = Row(2, 2);
            ColorField(tyreColors, "New tyre", "Colour of a tyre with all its tread, #RRGGBB", delegate { return tyres.GoodColor; }, delegate(string v) { tyres.GoodColor = v; });
            ColorField(tyreColors, "Worn tyre", "Colour of a worn tyre, #RRGGBB", delegate { return tyres.WornColor; }, delegate(string v) { tyres.WornColor = v; });
            tyreColors.Children.Add(TestButton(TestKind.Tyres, "The four tyres wear at different speeds"));
            panel.Children.Add(tyreColors);
            panel.Children.Add(NumberRow("Tread left (%) at which a tyre is fully in the worn colour", tyres.WornPercent, 0, 99,
                delegate(int v) { tyres.WornPercent = v; }));

            StackPanel damageColors = Row(2, 2);
            ColorField(damageColors, "No damage", "Colour of the car's body without damage, #RRGGBB", delegate { return damage.OkColor; }, delegate(string v) { damage.OkColor = v; });
            ColorField(damageColors, "Wrecked", "Colour of the car's body at full damage, #RRGGBB", delegate { return damage.DamagedColor; }, delegate(string v) { damage.DamagedColor = v; });
            damageColors.Children.Add(TestButton(TestKind.Damage, "From no damage to a wreck"));
            panel.Children.Add(damageColors);

            panel.Children.Add(Note("Shown while driving on matrix segments with \"Tyres\" or \"Damage\" ticked: the car from above, a tyre in each corner "
                + "and the body between them. Damage follows the worst-hit part of the car; what counts as damage differs from game to game."));
            return panel;
        }

        // ------------------------------------------------------------------ idle

        private UIElement BuildIdle()
        {
            StackPanel panel = new StackPanel();
            panel.Children.Add(StateRow(Settings.Idle, "Idle", delegate { RunTest(TestKind.Idle, TrackFlag.None); }));
            panel.Children.Add(Note("The resting look of a segment with \"Idle\" ticked: shown whenever the game is running, paused or not, and the segment has nothing else to show. "
                + "ABS / TC and the spotter still draw on top of it. A strip with an idle segment stays with the plugin for as long as the game runs, so its other segments are never left waiting on WLED's own effect."));
            return panel;
        }
    }
}

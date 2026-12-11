// The Renderer from the outside: telemetry and previews go in, frames come out.
//
// These tests drive Tick() with made-up times and a fake sender, so they cover what
// the drawing tests cannot: which layer wins on a segment, how segments share a strip,
// and when the plugin takes a strip and when it hands it back.

using System;
using WledForSimHub;

namespace WledForSimHub.Tests
{
    public static class RendererTests
    {
        /// <summary>A moment well after start, so that the empty first telemetry counts as stale.</summary>
        private const int T0 = 10000;

        private static readonly string[] Legend =
        {
            "FFB400=y", "00FF00=g", "0000FF=b", "FFFFFF=w", "FF0000=r", "FF00FF=m", "FF6400=a", "00C8FF=t", "181818=i", "B000FF=p", "FF00A0=k"
        };

        /// <summary>A renderer with one strip of one segment, and the game's side of things.</summary>
        private sealed class Rig
        {
            public readonly WledSettings Settings = new WledSettings();
            public readonly FakeSender Sent = new FakeSender();
            public readonly Renderer Renderer;
            public readonly WledDeviceSettings Device = new WledDeviceSettings();
            public readonly SegmentSettings Segment;

            public Rig(int leds)
            {
                Device.Host = "192.0.2.1";
                Device.LedCount = leds;
                Settings.Devices = new System.Collections.Generic.List<WledDeviceSettings>();
                Settings.Devices.Add(Device);
                Settings.Normalize();
                Segment = Device.Segments[0];
                Renderer = new Renderer(Settings, new object(), Sent);
            }

            /// <summary>Telemetry of a running game at the given time, with nothing going on.</summary>
            public Telemetry Game(int tick)
            {
                Telemetry t = new Telemetry();
                t.Tick = tick;
                t.GameRunning = true;
                t.GameName = "Game";
                return t;
            }

            public Telemetry WithFlags(int tick, params TrackFlag[] flags)
            {
                Telemetry t = Game(tick);
                foreach (TrackFlag flag in flags) t.FlagMask |= 1 << (int)flag;
                return t;
            }

            /// <summary>Feeds telemetry and ticks at the same moment.</summary>
            public void Tick(int now, Telemetry telemetry)
            {
                telemetry.Tick = now;
                Renderer.Telemetry = telemetry;
                Renderer.Tick(now);
            }

            public string Last
            {
                get { return Picture.Of(Sent.Last, Legend); }
            }
        }

        public static void Run()
        {
            TakingAndReleasing();
            MasterSwitchAndTests();
            GreenTimeLimit();
            FlagPriority();
            LayerOrder();
            SegmentsOnOneStrip();
            SendingOnlyWhatChanged();
            Identify();
            MatrixSegments();
            MatrixDisplays();
            Logging();
            ShortBursts();
            ImpactLights();
            RaceStart();
            LapResults();
            DrivingDisplays();
            AskingForExpensiveData();
        }

        private static void TakingAndReleasing()
        {
            Check.Group("Renderer: taking a strip and handing it back");
            Rig rig = new Rig(10);
            rig.Renderer.Tick(T0);
            Check.That("nothing to show: nothing is sent", rig.Sent.Frames.Count == 0 && rig.Sent.Releases.Count == 0);

            rig.Tick(T0, rig.WithFlags(0, TrackFlag.Yellow));
            Check.Equal("a yellow flag lights the strip", "yyyyyyyyyy", rig.Last);
            Check.That("the property reports it", rig.Renderer.ShownFlag == TrackFlag.Yellow);

            rig.Tick(T0 + 350, rig.WithFlags(0, TrackFlag.Yellow));
            Check.Equal("it flashes: dark one tempo later", "..........", rig.Last);
            Check.That("the strip is still ours during the dark phase", rig.Sent.Releases.Count == 0);

            rig.Tick(T0 + 400, rig.Game(0));
            Check.That("the flag clears: the strip is handed back", rig.Sent.Releases.Count == 1 && rig.Renderer.ShownFlag == TrackFlag.None);

            rig.Sent.Clear();
            rig.Tick(T0 + 1000, rig.WithFlags(0, TrackFlag.Yellow));
            rig.Renderer.Tick(T0 + 3001);
            Check.That("telemetry older than two seconds: handed back", rig.Sent.Releases.Count == 1);

            rig.Sent.Clear();
            rig.Tick(T0 + 4000, rig.WithFlags(0, TrackFlag.Yellow));
            rig.Settings.Devices.Remove(rig.Device);
            rig.Renderer.Tick(T0 + 4010);
            Check.That("a device removed while lit is handed back", rig.Sent.Releases.Count == 1);

            rig = new Rig(10);
            rig.Tick(T0, rig.WithFlags(0, TrackFlag.Yellow));
            rig.Renderer.ReleaseAll();
            Check.That("stopping the plugin hands everything back", rig.Sent.Releases.Count == 1);
        }

        private static void MasterSwitchAndTests()
        {
            Check.Group("Renderer: the master switch and the Test buttons");
            Rig rig = new Rig(10);
            rig.Settings.Enabled = false;
            rig.Tick(T0, rig.WithFlags(0, TrackFlag.Yellow));
            Check.That("switched off: game flags are not shown", rig.Sent.Frames.Count == 0);

            rig.Renderer.Preview.Start(TestKind.Flag, TrackFlag.Blue, 4000, T0);
            rig.Renderer.Tick(T0);
            Check.Equal("a test still works, with the switch off and no fresh telemetry", "bbbbbbbbbb", rig.Last);
            rig.Renderer.Tick(T0 + 4000);
            Check.That("the test ends by itself", rig.Sent.Releases.Count == 1);

            rig.Segment.ShowFlags = false;
            rig.Sent.Clear();
            rig.Renderer.Preview.Start(TestKind.Flag, TrackFlag.Blue, 4000, T0 + 5000);
            rig.Renderer.Tick(T0 + 5000);
            Check.That("a test only appears on segments that show the feature", rig.Sent.Frames.Count == 0);
            Check.That("which is what FeatureOf tells the settings screen", Preview.FeatureOf(TestKind.Flag) == Feature.Flags
                && Preview.FeatureOf(TestKind.Tc) == Feature.Assists && Preview.FeatureOf(TestKind.DrsActive) == Feature.Drs);
        }

        private static void GreenTimeLimit()
        {
            Check.Group("Renderer: green is only shown for a while");
            Rig rig = new Rig(10);
            rig.Tick(T0, rig.WithFlags(0, TrackFlag.Green));
            Check.Equal("green appears", "gggggggggg", rig.Last);
            rig.Tick(T0 + 4999, rig.WithFlags(0, TrackFlag.Green));
            Check.That("still there just before five seconds", rig.Sent.Releases.Count == 0);
            rig.Tick(T0 + 5000, rig.WithFlags(0, TrackFlag.Green));
            Check.That("released at five seconds although the game still reports it", rig.Sent.Releases.Count == 1);

            rig = new Rig(10);
            rig.Settings.GreenDurationSec = 0;
            rig.Tick(T0, rig.WithFlags(0, TrackFlag.Green));
            rig.Tick(T0 + 60000, rig.WithFlags(0, TrackFlag.Green));
            Check.That("a limit of 0 keeps it for as long as the game reports it", rig.Sent.Releases.Count == 0);
        }

        private static void FlagPriority()
        {
            Check.Group("Renderer: which flag wins");
            Rig rig = new Rig(10);
            rig.Tick(T0, rig.WithFlags(0, TrackFlag.Yellow, TrackFlag.Black, TrackFlag.Green));
            Check.Equal("black beats yellow and green (black is shown as white)", "wwwwwwwwww", rig.Last);
            Check.That("and is what the property reports", rig.Renderer.ShownFlag == TrackFlag.Black);

            rig = new Rig(10);
            rig.Settings.Find(TrackFlag.Black).Enabled = false;
            rig.Tick(T0, rig.WithFlags(0, TrackFlag.Yellow, TrackFlag.Black, TrackFlag.Green));
            Check.Equal("a flag that is switched off is skipped", "yyyyyyyyyy", rig.Last);
        }

        /// <summary>A segment with everything ticked, and telemetry with rev lights at 85%.</summary>
        private static Rig EverythingOnOneSegment(out Telemetry telemetry)
        {
            Rig rig = new Rig(20);
            SegmentSettings s = rig.Segment;
            s.ShowFlags = s.ShowPitLimiter = s.ShowAssists = s.ShowSpotter = s.ShowDrs = s.ShowFuel = true;
            s.ShowRevLights = s.ShowTracker = s.ShowDelta = s.ShowGap = s.ShowIdle = true;
            telemetry = rig.Game(0);
            telemetry.RevValid = true;
            telemetry.RevRatio = 0.85;
            return rig;
        }

        private static void LayerOrder()
        {
            Check.Group("Renderer: layers on one segment (y flag/amber, g rev, a ABS, r spotter, m pit limiter, i idle)");
            Telemetry t;

            Rig rig = EverythingOnOneSegment(out t);
            t.RevValid = false;
            rig.Tick(T0, t);
            Check.Equal("only the game running: idle", "iiiiiiiiiiiiiiiiiiii", rig.Last);

            rig = EverythingOnOneSegment(out t);
            rig.Tick(T0, t);
            Check.Equal("rev lights take the place of idle", "ggggggggggy.........", rig.Last);

            rig = EverythingOnOneSegment(out t);
            t.Abs = true;
            rig.Tick(T0, t);
            Check.Equal("ABS is drawn over the rev bar", "aaaaagggggy.........", rig.Last);

            rig = EverythingOnOneSegment(out t);
            t.Abs = true;
            t.FlagMask = 1 << (int)TrackFlag.Yellow;
            rig.Tick(T0, t);
            Check.Equal("a flag takes the whole segment and hides ABS", "yyyyyyyyyyyyyyyyyyyy", rig.Last);

            rig = EverythingOnOneSegment(out t);
            t.FlagMask = 1 << (int)TrackFlag.Yellow;
            t.SpotterLeft = true;
            rig.Tick(T0, t);
            Check.Equal("the spotter is drawn even over a flag", "rrrrrryyyyyyyyyyyyyy", rig.Last);

            rig = EverythingOnOneSegment(out t);
            t.FlagMask = 1 << (int)TrackFlag.Yellow;
            t.SpotterLeft = true;
            t.PitLimiter = true;
            rig.Tick(T0, t);
            Check.Equal("the pit limiter beats everything, spotter included", "mmmmmmmmmm..........", rig.Last);

            rig = EverythingOnOneSegment(out t);
            rig.Segment.ShowRevLights = false;
            t.DeltaValid = true;
            t.DeltaSeconds = -1;
            t.GapsValid = true;
            t.GapAheadSeconds = 0;
            rig.Tick(T0, t);
            Check.Equal("among the bases, the delta bar comes before the gap bars", "..........?ggggggggg", rig.Last);
        }

        private static void SegmentsOnOneStrip()
        {
            Check.Group("Renderer: two segments on one strip");
            Rig rig = new Rig(20);
            rig.Segment.Start = 0;
            rig.Segment.Length = 5;                      // LEDs 0-4: flags

            SegmentSettings revs = new SegmentSettings(); // LEDs 10-14: rev lights, reversed, half brightness
            revs.Start = 10;
            revs.Length = 5;
            revs.Reverse = true;
            revs.BrightnessPercent = 50;
            revs.ShowFlags = false;
            revs.ShowRevLights = true;
            rig.Device.Segments.Add(revs);

            Telemetry t = rig.WithFlags(0, TrackFlag.Yellow);
            t.RevValid = true;
            t.RevRatio = 0.85;
            rig.Tick(T0, t);
            Check.Equal("each segment draws in its own range; the gaps stay dark",
                "yyyyy.......YGG.....", Picture.Of(rig.Sent.Last, "FFB400=y", "7F5A00=Y", "007F00=G"));

            rig = new Rig(20);
            rig.Segment.Length = 5;
            rig.Settings.BrightnessPercent = 50;
            rig.Device.BrightnessPercent = 50;
            rig.Tick(T0, rig.WithFlags(0, TrackFlag.White));
            Check.Equal("master and device brightness multiply", "3F3F3F", Picture.Hex(rig.Sent.Last, 0));
            Check.That("a frame always covers the whole strip", rig.Sent.Last.Length == 20 * 3);
        }

        private static void SendingOnlyWhatChanged()
        {
            Check.Group("Renderer: sending only what changed");
            Rig rig = new Rig(10);
            rig.Tick(T0, rig.WithFlags(0, TrackFlag.White)); // white is a solid colour
            Check.That("the first frame goes out at once", rig.Sent.Frames.Count == 1);
            rig.Tick(T0 + 100, rig.WithFlags(0, TrackFlag.White));
            rig.Tick(T0 + 499, rig.WithFlags(0, TrackFlag.White));
            Check.That("an unchanged picture is not sent again", rig.Sent.Frames.Count == 1);
            rig.Tick(T0 + 500, rig.WithFlags(0, TrackFlag.White));
            Check.That("except every half second, to keep WLED in realtime mode", rig.Sent.Frames.Count == 2);

            rig.Settings.Find(TrackFlag.White).Color = "#FF0000";
            rig.Tick(T0 + 510, rig.WithFlags(0, TrackFlag.White));
            Check.That("a change within 30 ms of the last frame waits", rig.Sent.Frames.Count == 2);
            rig.Tick(T0 + 530, rig.WithFlags(0, TrackFlag.White));
            Check.That("and goes out once 30 ms have passed", rig.Sent.Frames.Count == 3 && rig.Last == "rrrrrrrrrr");
        }

        /// <summary>One of three start lights is on: a line picture that has a left and a right.</summary>
        private static Telemetry OneLightOfThree(Rig rig)
        {
            Telemetry t = rig.Game(0);
            t.StartPhase = StartPhase.Lights;
            t.StartLit = 1;
            t.StartTotal = 3;
            return t;
        }

        private static void MatrixSegments()
        {
            Check.Group("Renderer: a segment that is a matrix (3 columns, 2 rows, on 8 LEDs)");
            Rig rig = new Rig(8);
            rig.Segment.MatrixWidth = 3;
            rig.Segment.MatrixHeight = 2;
            rig.Segment.ShowStartLights = true;
            rig.Tick(T0, rig.WithFlags(0, TrackFlag.Green));
            Check.Equal("a flag fills the grid and leaves the LEDs after it dark", "gggggg..", rig.Last);

            rig.Tick(T0 + 100, OneLightOfThree(rig));
            Check.Equal("a picture drawn for a strip becomes columns", "r..r....", rig.Last);

            rig.Segment.Reverse = true;
            rig.Tick(T0 + 200, OneLightOfThree(rig));
            Check.Equal("Reverse mirrors the columns", "..r..r..", rig.Last);

            rig.Segment.Reverse = false;
            rig.Segment.MatrixZigZag = true;
            rig.Tick(T0 + 300, OneLightOfThree(rig));
            Check.Equal("the wiring options decide which LED a cell is", "r....r..", rig.Last);

            rig.Renderer.Preview.Identify(rig.Device, rig.Segment, 4000, T0 + 400);
            rig.Renderer.Tick(T0 + 400);
            Check.Equal("Identify shows a green top, a red left and a white corner, through the wiring", "wgg..r..", rig.Last);

            rig = new Rig(8);
            rig.Segment.MatrixWidth = 3;
            rig.Segment.MatrixHeight = 3;
            rig.Tick(T0, rig.WithFlags(0, TrackFlag.Green));
            Check.Equal("a grid that does not fit in the segment is treated as a strip", "gggggggg", rig.Last);

            rig = new Rig(8);
            rig.Segment.MatrixWidth = 3;
            rig.Tick(T0, rig.WithFlags(0, TrackFlag.Green));
            Check.Equal("columns without rows is a strip", "gggggggg", rig.Last);
        }

        /// <summary>The rows of a matrix picture, top to bottom, separated by '/'.</summary>
        private static string Rows(string picture, int width, int height)
        {
            string[] rows = new string[height];
            for (int y = 0; y < height; y++) rows[y] = picture.Substring(y * width, width);
            return string.Join("/", rows);
        }

        private static void MatrixDisplays()
        {
            Check.Group("Renderer: what only a matrix shows (5 columns, 8 rows; w white, y yellow, r red, b blue, g green)");
            Rig rig = new Rig(40);
            SegmentSettings segment = rig.Segment;
            segment.MatrixWidth = 5;
            segment.MatrixHeight = 8;
            segment.ShowGear = true;
            segment.ShowTyres = true;
            segment.ShowSpotter = true;
            rig.Settings.SpotterLeft.Color = "#FF0000";

            Telemetry t = rig.Game(0);
            t.Driving = true;
            t.Gear = "1";
            t.TyresRemaining = new[] { 100.0, 100.0, 100.0, 100.0 };
            rig.Tick(T0, t);
            Check.Equal("the gear, under an empty rev bar, before the tyres", "...../..w../.ww../..w../..w../..w../..w../.www.", Rows(rig.Last, 5, 8));

            t.FlagMask = 1 << (int)TrackFlag.Green;
            rig.Tick(T0 + 100, t);
            Check.Equal("a flag hides the gear", "ggggg", rig.Last.Substring(0, 5));

            t.SpotterLeft = true;
            t.SpotterLeftDistance = 6;
            rig.Tick(T0 + 200, t);
            Check.Equal("a car alongside shows the view from above, over the flag: it ahead on the left, you in the middle",
                "r..../r..../r.w../r.w../..w../..w../...../.....", Rows(rig.Last, 5, 8));

            rig = new Rig(40);
            rig.Segment.MatrixWidth = 5;
            rig.Segment.MatrixHeight = 8;
            rig.Segment.ShowTyres = true;
            rig.Segment.ShowFlags = false;
            t = rig.Game(0);
            t.Driving = true;
            t.Gear = "1";
            t.TyresRemaining = new[] { 100.0, 40.0, 40.0, 100.0 };
            rig.Tick(T0, t);
            Check.Equal("tyres where the gear is not ticked: new ones green, worn ones red, no body without Damage",
                "g...r/g...r/...../...../...../...../r...g/r...g", Rows(rig.Last, 5, 8));

            rig.Renderer.Preview.Start(TestKind.Gear, TrackFlag.None, 6000, T0 + 200);
            rig.Renderer.Tick(T0 + 200);
            Check.That("a Gear test shows nothing where Gear is not ticked", rig.Last.IndexOf('w') < 0);
        }

        private static void Logging()
        {
            Check.Group("Renderer: the debug log");
            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "wled-for-simhub-tests-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                Rig rig = new Rig(6);
                rig.Renderer.Log = new DebugLog(folder);
                rig.Tick(T0, rig.WithFlags(0, TrackFlag.Green));
                Check.That("switched off, the renderer notes nothing", rig.Renderer.Log.Tail(10) == "");

                rig.Renderer.Log.Enabled = true;
                rig.Tick(T0 + 100, rig.WithFlags(0, TrackFlag.Green));
                rig.Tick(T0 + 200, rig.WithFlags(0, TrackFlag.Green));
                rig.Tick(T0 + 300, rig.WithFlags(0, TrackFlag.Green));
                string log = rig.Renderer.Log.Tail(50);
                Check.That("switched on, it notes what the game reports and what is on show",
                    log.Contains("game 'Game'") && log.Contains("showing flag=Green"));
                Check.That("once, not on every tick", log.Split('\n').Length == 2);

                rig.Tick(T0 + 400, rig.Game(0));
                log = rig.Renderer.Log.Tail(50);
                Check.That("a change is noted, and so is the strip going back to WLED",
                    log.Contains("showing flag=None") && log.Contains("device 1: handed back to WLED"));
                Check.That("the device's address is not in it", !log.Contains("192.0.2.1"));
            }
            finally
            {
                if (System.IO.Directory.Exists(folder)) System.IO.Directory.Delete(folder, true);
            }
        }

        private static void Identify()
        {
            Check.Group("Renderer: Identify");
            Rig rig = new Rig(12);
            rig.Device.Enabled = false;
            rig.Renderer.Preview.Identify(rig.Device, null, 4000, T0);
            rig.Renderer.Tick(T0);
            Check.That("works on a device that is switched off", rig.Sent.Frames.Count == 1 && rig.Last.Contains("w") && rig.Last.Contains("."));
            rig.Renderer.Tick(T0 + 4000);
            Check.That("ends by itself and hands the strip back", rig.Sent.Releases.Count == 1);

            rig = new Rig(12);
            rig.Segment.Length = 6;
            SegmentSettings second = new SegmentSettings();
            second.Start = 6;
            second.ShowFlags = false;
            rig.Device.Segments.Add(second);
            rig.Renderer.Preview.Identify(rig.Device, second, 4000, T0);
            rig.Renderer.Tick(T0);
            Check.That("on one segment, only that segment lights up", rig.Last.StartsWith("......") && rig.Last.Substring(6).Contains("w"));
        }

        private static void ShortBursts()
        {
            Check.Group("Renderer: a one-frame burst of ABS stays visible");
            Rig rig = new Rig(20);
            rig.Segment.ShowAssists = true;
            Telemetry t = rig.Game(0);
            t.Abs = true;
            rig.Tick(T0, t);
            Check.Equal("ABS lights its area", "aaaaa...............", rig.Last);

            rig.Tick(T0 + 100, rig.Game(0));
            Check.That("100 ms after it stopped the strip is still held", rig.Sent.Releases.Count == 0);
            rig.Tick(T0 + SceneBuilder.BurstHoldMs, rig.Game(0));
            Check.That("after the hold time it is handed back", rig.Sent.Releases.Count == 1);
        }

        private static void ImpactLights()
        {
            Check.Group("Renderer: impact lights (b blue, m pit limiter)");
            Rig rig = new Rig(10);
            rig.Segment.ShowImpact = true;
            rig.Segment.ShowPitLimiter = true;
            Telemetry t = rig.Game(0);
            t.GForce = 9.9;
            rig.Tick(T0, t);
            Check.That("9.9 G with the limit at 10: nothing", rig.Sent.Frames.Count == 0);

            t = rig.Game(0);
            t.GForce = 10.0;
            t.PitLimiter = true;
            rig.Tick(T0 + 1000, t);
            Check.Equal("10 G: the first half flashes blue, over the pit limiter too", "bbbbb.....", rig.Last);
            rig.Tick(T0 + 1350, rig.Game(0));
            Check.Equal("the hit is over, the lights carry on: the second half", ".....bbbbb", rig.Last);
            rig.Tick(T0 + 3900, rig.Game(0));
            Check.That("still ours just before the three seconds are up", rig.Sent.Releases.Count == 0);
            rig.Tick(T0 + 4000, rig.Game(0));
            Check.That("handed back three seconds after the hit", rig.Sent.Releases.Count == 1);

            rig = new Rig(10);
            rig.Segment.ShowImpact = true;
            rig.Settings.Impact.ThresholdTenths = 40;
            rig.Settings.Impact.Color = "#FF0000";
            t = rig.Game(0);
            t.GForce = 3;
            rig.Tick(T0, t);
            Check.That("the limit can be changed: 3 G with the limit at 4 shows nothing", rig.Sent.Frames.Count == 0);
            t = rig.Game(0);
            t.GForce = 4;
            rig.Tick(T0 + 20, t);
            Check.Equal("and the colour changed", "rrrrr.....", rig.Last);

            rig = new Rig(10);
            rig.Segment.ShowImpact = true;
            rig.Settings.Impact.Enabled = false;
            t = rig.Game(0);
            t.GForce = 20;
            rig.Tick(T0, t);
            Check.That("switched off: nothing, however hard the hit", rig.Sent.Frames.Count == 0);
            rig.Renderer.Preview.Start(TestKind.Impact, TrackFlag.None, 1000, T0 + 100);
            rig.Renderer.Tick(T0 + 100);
            Check.Equal("the Test button still shows it", "bbbbb.....", rig.Last);
            rig.Renderer.Tick(T0 + 1100);
            Check.That("and a test ends without the hold time", rig.Sent.Releases.Count == 1);

            rig = new Rig(10);
            rig.Segment.ShowImpact = true;
            Telemetry hit = rig.Game(0);
            hit.Tick = T0;
            hit.GForce = 12;
            Telemetry after = rig.Game(0);
            after.Tick = T0;
            rig.Renderer.Tick(T0 - 10);
            rig.Renderer.Telemetry = hit;
            rig.Renderer.Telemetry = after;
            rig.Renderer.Tick(T0);
            Check.Equal("a hit that came and went between two draws is not lost", "bbbbb.....", rig.Last);
        }

        private static void RaceStart()
        {
            Check.Group("Renderer: race start lights (r red, g green, y flag)");
            Rig rig = new Rig(10);
            rig.Segment.ShowStartLights = true;
            Telemetry t = rig.Game(0);
            t.StartPhase = StartPhase.Lights;
            t.StartLit = 2;
            t.StartTotal = 5;
            t.FlagMask = 1 << (int)TrackFlag.Yellow;
            rig.Tick(T0, t);
            Check.Equal("two of five lights, shown instead of the flag", "rrrr......", rig.Last);

            t = rig.Game(0);
            t.StartPhase = StartPhase.Lights;
            t.StartLit = 5;
            t.StartTotal = 5;
            rig.Tick(T0 + 1000, t);
            Check.Equal("all five", "rrrrrrrrrr", rig.Last);

            t = rig.Game(0);
            t.StartPhase = StartPhase.Go;
            rig.Tick(T0 + 2000, t);
            Check.Equal("lights out: the go colour", "gggggggggg", rig.Last);
            t = rig.Game(0);
            t.StartPhase = StartPhase.Go;
            rig.Tick(T0 + 4000, t);
            Check.That("two seconds later it is over, though the game still says go", rig.Sent.Releases.Count == 1);

            rig.Tick(T0 + 5000, rig.Game(0));
            t = rig.Game(0);
            t.StartPhase = StartPhase.Go;
            rig.Sent.Clear();
            rig.Tick(T0 + 6000, t);
            Check.That("go reported again later, after a pause say: not shown again", rig.Sent.Frames.Count == 0);

            rig = new Rig(10);
            rig.Segment.ShowStartLights = true;
            t = rig.Game(0);
            t.StartPhase = StartPhase.Go;
            rig.Tick(T0, t);
            Check.That("go without having seen the lights (joined mid-race): nothing", rig.Sent.Frames.Count == 0);

            rig = new Rig(10);
            rig.Segment.ShowStartLights = true;
            rig.Settings.StartLights.Enabled = false;
            t = rig.Game(0);
            t.StartPhase = StartPhase.Lights;
            t.StartLit = 3;
            t.StartTotal = 5;
            rig.Tick(T0, t);
            Check.That("switched off: nothing", rig.Sent.Frames.Count == 0);
            rig.Renderer.Preview.Start(TestKind.StartLights, TrackFlag.None, 4000, T0 + 100);
            rig.Renderer.Tick(T0 + 100);
            Check.Equal("the Test button: the first light", "rr........", rig.Last);
            rig.Renderer.Tick(T0 + 100 + 1700);
            Check.Equal("the Test button: all five", "rrrrrrrrrr", rig.Last);
            rig.Renderer.Tick(T0 + 100 + 3000);
            Check.Equal("the Test button: go", "gggggggggg", rig.Last);
        }

        /// <summary>Telemetry of a car on track with the given lap count and times.</summary>
        private static Telemetry Lap(Rig rig, int completed, double last, double best, double allTime)
        {
            Telemetry t = rig.Game(0);
            t.Driving = true;
            t.CompletedLaps = completed;
            t.LastLapSeconds = last;
            t.BestLapSeconds = best;
            t.AllTimeBestSeconds = allTime;
            return t;
        }

        private static void LapResults()
        {
            Check.Group("Renderer: lap result flash (g session best, p all-time best)");
            Rig rig = new Rig(10);
            rig.Segment.ShowLapResult = true;
            rig.Tick(T0, Lap(rig, 3, 90, 90, 85));
            Check.That("joining with three laps done: nothing", rig.Sent.Frames.Count == 0);

            rig.Tick(T0 + 100, Lap(rig, 4, 88, 88, 85));
            Check.Equal("lap four is the best of the session: green", "gggggggggg", rig.Last);
            rig.Tick(T0 + 3100, Lap(rig, 4, 88, 88, 85));
            Check.That("three seconds later it is over", rig.Sent.Releases.Count == 1);

            rig.Tick(T0 + 5000, Lap(rig, 5, 84, 84, 85));
            Check.Equal("lap five beats the all-time best, which the game has not updated yet: purple", "pppppppppp", rig.Last);

            rig.Sent.Clear();
            rig.Tick(T0 + 9000, Lap(rig, 6, 95, 84, 84));
            Check.That("a slower lap: nothing", rig.Sent.Frames.Count == 0 && rig.Sent.Releases.Count == 1);

            rig = new Rig(10);
            rig.Segment.ShowLapResult = true;
            rig.Settings.LapSessionBest.Enabled = false;
            rig.Tick(T0, Lap(rig, 1, 90, 90, 0));
            rig.Tick(T0 + 100, Lap(rig, 2, 88, 88, 0));
            Check.That("session best switched off: nothing", rig.Sent.Frames.Count == 0);
            rig.Renderer.Preview.Start(TestKind.LapAllTimeBest, TrackFlag.None, 4000, T0 + 200);
            rig.Renderer.Tick(T0 + 200);
            Check.Equal("the Test button shows the all-time best look", "pppppppppp", rig.Last);
        }

        private static void DrivingDisplays()
        {
            Check.Group("Renderer: sectors, pedals and wheel lock (p best, g faster or throttle, k wheel lock)");
            Rig rig = new Rig(9);
            rig.Segment.ShowFlags = false;
            rig.Segment.ShowSectors = true;
            Telemetry t = rig.Game(0);
            t.Driving = true;
            t.CurrentLapSeconds = 40;
            t.Sectors = new[] { 30.0, double.NaN, double.NaN };
            t.LastLapSectors = new[] { 31.0, 29.0, 35.0 };
            t.SectorBests = new[] { 30.0, 28.0, 35.0 };
            t.BestLapSectors = new[] { 31.0, 30.0, 34.0 };
            rig.Tick(T0, t);
            Check.Equal("mid-lap: the first sector, a best, is lit", "pp.......", rig.Last);

            t = rig.Game(0);
            t.Driving = true;
            t.CurrentLapSeconds = 2;
            t.Sectors = new[] { double.NaN, double.NaN, double.NaN };
            t.LastLapSectors = new[] { 30.0, 29.0, 35.0 };
            t.SectorBests = new[] { 30.0, 28.0, 35.0 };
            t.BestLapSectors = new[] { 31.0, 30.0, 34.0 };
            rig.Tick(T0 + 1000, t);
            Check.Equal("just over the line: the lap just finished stays on show", "pp.gg.ppp", rig.Last);

            t.CurrentLapSeconds = 6;
            rig.Tick(T0 + 5000, t);
            Check.That("five seconds into the new lap, with no sector done yet: nothing", rig.Sent.Releases.Count == 1);

            rig = new Rig(11);
            rig.Segment.ShowFlags = false;
            rig.Segment.ShowPedals = true;
            rig.Segment.ShowSpeed = true;
            t = rig.Game(0);
            t.Driving = true;
            t.Throttle = 1;
            t.SpeedKmh = 300;
            rig.Tick(T0, t);
            Check.Equal("pedal bars come before the speed glow on a shared segment", ".....?ggggg", rig.Last);
            rig.Tick(T0 + 100, rig.Game(0));
            Check.That("paused or in the menus: nothing", rig.Sent.Releases.Count == 1);

            rig = new Rig(20);
            rig.Segment.ShowWheelSlip = true;
            t = rig.Game(0);
            t.Driving = true;
            t.WheelLock = true;
            rig.Tick(T0, t);
            Check.Equal("a locked wheel lights its area, like ABS", "kkkkk...............", rig.Last);
        }

        private static void AskingForExpensiveData()
        {
            Check.Group("Renderer: only asks for car positions and gaps when they are shown");
            Rig rig = new Rig(10);
            rig.Renderer.Tick(T0);
            Check.That("not asked for by default", !rig.Renderer.WantsTrack && !rig.Renderer.WantsGaps);
            rig.Segment.ShowTracker = true;
            rig.Segment.ShowGap = true;
            rig.Renderer.Tick(T0 + 20);
            Check.That("asked for once a segment shows them", rig.Renderer.WantsTrack && rig.Renderer.WantsGaps);
            rig.Device.Enabled = false;
            rig.Renderer.Tick(T0 + 40);
            Check.That("not asked for when the device is switched off", !rig.Renderer.WantsTrack && !rig.Renderer.WantsGaps);
        }
    }
}

// The drawing code: effects, bars, overlays and the car tracker.
//
// Each test draws into memory and compares the result with a picture written as
// text, one character per LED ('.' is dark). The legends map colours to characters.

using System;
using WledForSimHub;

namespace WledForSimHub.Tests
{
    public static class EffectsTests
    {
        private static readonly byte[] White = { 255, 255, 255 };
        private static readonly byte[] Blue = { 0, 0, 200 };

        public static void Run()
        {
            BasicEffects();
            RevLights();
            StartLights();
            Sectors();
            Pedals();
            Ball();
            SpeedGlow();
            Overlays();
            Tracker();
            TrackerLimits();
            TrackerMarks();
            DeltaBar();
            GapBars();
            SpotterGrowth();
            PlacingSegments();
        }

        private static string Effect(FlagEffect effect, int elapsedMs)
        {
            byte[] frame = new byte[24 * 3];
            Effects.Render(effect, elapsedMs, 350, 24, White, Blue, frame);
            return Picture.Of(frame, "FFFFFF=A", "0000C8=B");
        }

        private static void StartLights()
        {
            Check.Group("Effects: race start lights (20 LEDs, five lights)");
            byte[] red = { 255, 0, 0 };
            byte[] frame = new byte[20 * 3];
            Effects.RenderStartLights(1, 5, red, 20, frame);
            Check.Equal("one light: the first block, with a gap after it", "RRR.................", Picture.Of(frame, "FF0000=R"));
            Effects.RenderStartLights(3, 5, red, 20, frame);
            Check.Equal("three lights", "RRR.RRR.RRR.........", Picture.Of(frame, "FF0000=R"));
            Effects.RenderStartLights(5, 5, red, 20, frame);
            Check.Equal("all five: the last block runs to the end", "RRR.RRR.RRR.RRR.RRRR", Picture.Of(frame, "FF0000=R"));
            Effects.RenderStartLights(9, 5, red, 20, frame);
            Check.Equal("more lit than there are: all five", "RRR.RRR.RRR.RRR.RRRR", Picture.Of(frame, "FF0000=R"));
            frame = new byte[5 * 3];
            Effects.RenderStartLights(2, 5, red, 5, frame);
            Check.Equal("one LED per light: no room for gaps", "RR...", Picture.Of(frame, "FF0000=R"));
            Effects.RenderStartLights(2, 0, red, 5, frame);
            Check.Equal("no lights at all: dark", ".....", Picture.Of(frame, "FF0000=R"));
        }

        private static void Sectors()
        {
            Check.Group("Effects: sector colours (9 LEDs; P your best, G faster, Y slower)");
            SectorSettings sectors = new SectorSettings();
            string[] legend = { "B000FF=P", "00FF00=G", "FFB400=Y" };
            byte[] frame = new byte[9 * 3];
            Effects.RenderSectors(sectors, new[] { SectorResult.Faster, SectorResult.Best, SectorResult.None }, 9, frame);
            Check.Equal("two sectors done, the third still dark", "GG.PP....", Picture.Of(frame, legend));
            Effects.RenderSectors(sectors, new[] { SectorResult.Slower, SectorResult.Slower, SectorResult.Best }, 9, frame);
            Check.Equal("a whole lap", "YY.YY.PPP", Picture.Of(frame, legend));
        }

        private static void Pedals()
        {
            Check.Group("Effects: pedal bars (11 LEDs; G throttle, R brake, c the middle)");
            PedalSettings pedals = new PedalSettings();
            string[] legend = { "00FF00=G", "FF0000=R", "202020=c" };
            byte[] frame = new byte[11 * 3];
            Effects.RenderPedals(pedals, 0, 0, 11, frame);
            Check.Equal("both released: only the middle marker", ".....c.....", Picture.Of(frame, legend));
            Effects.RenderPedals(pedals, 1, 0, 11, frame);
            Check.Equal("full throttle fills the half towards the end", ".....cGGGGG", Picture.Of(frame, legend));
            Effects.RenderPedals(pedals, 0, 0.4, 11, frame);
            Check.Equal("40% brake grows towards the start", "...RRc.....", Picture.Of(frame, legend));
            Effects.RenderPedals(pedals, 0.2, 1, 11, frame);
            Check.Equal("both at once", "RRRRRcG....", Picture.Of(frame, legend));
        }

        private static void Ball()
        {
            Check.Group("Effects: G-force ball (11 LEDs, 3 LEDs wide, end of the segment at 3 G)");
            BallSettings ball = new BallSettings();
            byte[] frame = new byte[11 * 3];
            Effects.RenderBall(ball, 0, 11, frame);
            Check.Equal("no sideways force: in the middle", "....WWW....", Picture.Of(frame, "FFFFFF=W"));
            Effects.RenderBall(ball, 1.5, 11, frame);
            Check.Equal("1.5 G: halfway to the end", "......WWW..", Picture.Of(frame, "FFFFFF=W"));
            Effects.RenderBall(ball, 3, 11, frame);
            Check.Equal("3 G: at the end", "........WWW", Picture.Of(frame, "FFFFFF=W"));
            Effects.RenderBall(ball, -9, 11, frame);
            Check.Equal("far beyond full scale the other way: stays on the strip", "WWW........", Picture.Of(frame, "FFFFFF=W"));
        }

        private static void SpeedGlow()
        {
            Check.Group("Effects: speed glow (blue at standstill, red at 300 km/h)");
            SpeedSettings speed = new SpeedSettings();
            byte[] frame = new byte[2 * 3];
            Effects.RenderSpeed(speed, 0, 2, frame);
            Check.Equal("standing still", "0000FF", Picture.Hex(frame, 0));
            Effects.RenderSpeed(speed, 150, 2, frame);
            Check.Equal("half the top speed: halfway between the colours", "800080", Picture.Hex(frame, 1));
            Effects.RenderSpeed(speed, 400, 2, frame);
            Check.Equal("above the top speed: the fast colour", "FF0000", Picture.Hex(frame, 0));
        }

        private static void BasicEffects()
        {
            Check.Group("Effects (main colour A, second colour B, tempo 350 ms)");
            Check.Equal("solid", "AAAAAAAAAAAAAAAAAAAAAAAA", Effect(FlagEffect.Solid, 525));
            Check.Equal("flash starts on the main colour", "AAAAAAAAAAAAAAAAAAAAAAAA", Effect(FlagEffect.Flash, 0));
            Check.Equal("flash switches after one tempo", "BBBBBBBBBBBBBBBBBBBBBBBB", Effect(FlagEffect.Flash, 350));
            Check.Equal("flash is back after two", "AAAAAAAAAAAAAAAAAAAAAAAA", Effect(FlagEffect.Flash, 700));
            Check.Equal("alternate: two halves", "AAAAAAAAAAAABBBBBBBBBBBB", Effect(FlagEffect.Alternate, 0));
            Check.Equal("alternate: halves swap", "BBBBBBBBBBBBAAAAAAAAAAAA", Effect(FlagEffect.Alternate, 350));
            Check.Equal("strobe: the first half flashes in the main colour", "AAAAAAAAAAAA............", Effect(FlagEffect.Strobe, 0));
            Check.Equal("strobe: dark between its two flashes", "........................", Effect(FlagEffect.Strobe, 100));
            Check.Equal("strobe: the second flash", "AAAAAAAAAAAA............", Effect(FlagEffect.Strobe, 180));
            Check.Equal("strobe: then the second half, in the second colour", "............BBBBBBBBBBBB", Effect(FlagEffect.Strobe, 350));
            Check.Equal("strobe: and back to the first half", "AAAAAAAAAAAA............", Effect(FlagEffect.Strobe, 700));
            Check.Equal("checkered: blocks", "AAAABBBBAAAABBBBAAAABBBB", Effect(FlagEffect.Checkered, 0));
            Check.Equal("checkered: blocks swap", "BBBBAAAABBBBAAAABBBBAAAA", Effect(FlagEffect.Checkered, 350));
            Check.Equal("chase at the start", "AAAABBBBAAAABBBBAAAABBBB", Effect(FlagEffect.Chase, 0));
            Check.Equal("chase has moved two LEDs after 100 ms", "BBAAAABBBBAAAABBBBAAAABB", Effect(FlagEffect.Chase, 100));

            byte[] pulse = new byte[24 * 3];
            Effects.Render(FlagEffect.Pulse, 100, 350, 24, White, Blue, pulse);
            Check.Equal("pulse is part-way between the colours after 100 ms", "CFCFF5", Picture.Hex(pulse, 0));
            Effects.Render(FlagEffect.Pulse, 350, 350, 24, White, Blue, pulse);
            Check.Equal("pulse reaches the second colour after one tempo", "0000C8", Picture.Hex(pulse, 0));
        }

        private static string Rev(RevLightSettings rev, double ratio, int nowMs)
        {
            byte[] frame = new byte[20 * 3];
            Effects.RenderRev(rev, ratio, nowMs, 20, frame);
            return Picture.Of(frame, "00FF00=g", "FFB400=y", "FF0000=R", "0000FF=S");
        }

        private static void RevLights()
        {
            Check.Group("Rev lights (start 70%, shift 97% of the redline)");
            RevLightSettings rev = new RevLightSettings();
            Check.Equal("dark below the start", "....................", Rev(rev, 0.70, 0));
            Check.Equal("75%", "gggg................", Rev(rev, 0.75, 0));
            Check.Equal("92%: green then amber", "ggggggggggyyyyyy....", Rev(rev, 0.92, 0));
            Check.Equal("96.5%: full bar with the red zone", "ggggggggggyyyyyyRRRR", Rev(rev, 0.965, 0));
            Check.Equal("97%: shift flash on", "SSSSSSSSSSSSSSSSSSSS", Rev(rev, 0.97, 0));
            Check.Equal("97%: shift flash off 90 ms later", "....................", Rev(rev, 0.97, 90));
            rev.ShiftFlash = false;
            Check.Equal("without the shift flash the bar stays full", "ggggggggggyyyyyyRRRR", Rev(rev, 1.05, 0));
            rev.Mirrored = true;
            Check.Equal("filled from both ends", "gggggy........yggggg", Rev(rev, 0.85, 0));
        }

        private static string OverRevBar(AssistSettings assist, int elapsedMs)
        {
            byte[] frame = new byte[20 * 3];
            Effects.RenderRev(new RevLightSettings(), 0.92, 0, 20, frame);
            Effects.Overlay(assist, 25, elapsedMs, 80, 20, frame);
            return Picture.Of(frame, "00FF00=g", "FFB400=y", "FF6400=A");
        }

        private static void Overlays()
        {
            Check.Group("Overlays (an ABS flash over a rev bar, area size 25%)");
            AssistSettings abs = new AssistSettings();
            abs.Color = "#FF6400";
            abs.Effect = FlagEffect.Flash;

            abs.Area = AssistArea.Start;
            Check.Equal("start", "AAAAAgggggyyyyyy....", OverRevBar(abs, 0));
            Check.Equal("start, off phase blanks that part of the bar", ".....gggggyyyyyy....", OverRevBar(abs, 80));
            abs.Area = AssistArea.End;
            Check.Equal("end", "ggggggggggyyyyyAAAAA", OverRevBar(abs, 0));
            abs.Area = AssistArea.BothEnds;
            Check.Equal("both ends", "AAAAAgggggyyyyyAAAAA", OverRevBar(abs, 0));
            abs.Area = AssistArea.Full;
            Check.Equal("full", "AAAAAAAAAAAAAAAAAAAA", OverRevBar(abs, 0));

            abs.Area = AssistArea.BothEnds;
            byte[] tiny = new byte[3];
            Effects.Overlay(abs, 100, 0, 80, 1, tiny);
            Check.That("a one-LED segment does not go out of range", Picture.Hex(tiny, 0) == "FF6400");
        }

        private static string Track(TrackerSettings tracker, TrackSnapshot snapshot)
        {
            byte[] frame = new byte[40 * 3];
            Effects.RenderTracker(tracker, snapshot, 40, frame);
            return Picture.Of(frame, "FFFFFF=P", "FF2000=A", "0050FF=B", "FF00FF=L", "404040=k", "806000=c", "303030=|");
        }

        private static void Tracker()
        {
            Check.Group("Car tracker (P you, A ahead, B behind, | start/finish)");
            TrackSnapshot snapshot = new TrackSnapshot();
            snapshot.Cars = new[] { 0.10, 0.50, 0.52, 0.90, 0.999 };
            snapshot.Ahead = new[] { true, false, true, false, true };
            snapshot.InPit = new[] { false, false, false, true, false };

            TrackerSettings tracker = new TrackerSettings();
            snapshot.Player = 0.25;
            Check.Equal("a quarter of the way round; the car in the pits is hidden", "|...A....PPP........A..................A", Track(tracker, snapshot));
            snapshot.Player = 0.98;
            Check.Equal("the player wraps across start/finish", "P...A...............A.................PP", Track(tracker, snapshot));

            snapshot.Player = 0.25;
            tracker.HidePitCars = false;
            Check.Equal("pit cars shown", "|...A....PPP........A...............B..A", Track(tracker, snapshot));
            tracker.StartFinishPercent = 50;
            Check.Equal("start/finish moved to the middle", "A..............B...A|...A....PPP........", Track(tracker, snapshot));

            tracker.StartFinishPercent = 0;
            tracker.Centered = true;
            Check.Equal("centred: the player stays in the middle", ".....B...A|...A....PPP........A.........", Track(tracker, snapshot));
            tracker.ShowOpponents = false;
            Check.Equal("without the other cars", "..........|........PPP..................", Track(tracker, snapshot));

            snapshot.Cars = null;
            Check.That("no car data at all is not an error", Track(new TrackerSettings(), snapshot).Contains("PPP"));
        }

        private static void TrackerLimits()
        {
            Check.Group("Car tracker: how many cars, and how far away");
            // You are half-way round. Four cars ahead on the road, four behind, 5 to 45 seconds away.
            TrackSnapshot snapshot = new TrackSnapshot();
            snapshot.Player = 0.5;
            snapshot.Cars = new[] { 0.55, 0.65, 0.80, 0.95, 0.45, 0.35, 0.20, 0.05 };
            snapshot.Ahead = new[] { true, true, false, false, false, false, true, true };
            snapshot.InPit = new bool[8];
            snapshot.GapSeconds = new[] { 5.0, 15, 30, 45, -5, -15, -30, -45 };

            TrackerSettings tracker = new TrackerSettings();
            tracker.ShowStartFinish = false;
            tracker.MaxGapSeconds = 0;
            Check.Equal("no limits", "..A.....A.....B...BPPPA...A.....B.....B.", Track(tracker, snapshot));
            tracker.MaxCarsAhead = 2;
            tracker.MaxCarsBehind = 1;
            Check.Equal("nearest two ahead and one behind, on the road", "..................BPPPA...A.............", Track(tracker, snapshot));

            tracker.MaxCarsAhead = 0;
            tracker.MaxCarsBehind = 0;
            tracker.MaxGapSeconds = 20;
            Check.Equal("only cars within 20 seconds", "..............B...BPPPA...A.............", Track(tracker, snapshot));
            snapshot.GapSeconds[1] = double.NaN;
            tracker.MaxGapSeconds = 10;
            Check.Equal("a car with an unknown gap is still shown", "..................BPPPA...A.............", Track(tracker, snapshot));
            snapshot.GapSeconds = null;
            Check.Equal("a game that reports no gaps shows every car", "..A.....A.....B...BPPPA...A.....B.....B.", Track(tracker, snapshot));

            snapshot.InPit[0] = true;
            tracker.MaxGapSeconds = 0;
            tracker.MaxCarsAhead = 1;
            Check.Equal("a hidden pit car does not use up a place", "..A.....A.....B...BPPP....A.............", Track(tracker, snapshot));
        }

        private static void TrackerMarks()
        {
            Check.Group("Car tracker: lapped cars and classes (L lapping you, k backmarker, c other class)");
            TrackSnapshot snapshot = new TrackSnapshot();
            snapshot.Player = 0.5;
            snapshot.Cars = new[] { 0.10, 0.20, 0.30, 0.40, 0.70, 0.80 };
            snapshot.Ahead = new[] { true, false, true, false, false, true };
            snapshot.OtherLap = new[] { false, false, true, true, false, false };
            snapshot.OtherClass = new[] { false, false, false, false, true, true };
            snapshot.InPit = new bool[6];

            TrackerSettings tracker = new TrackerSettings();
            tracker.ShowStartFinish = false;
            tracker.MaxGapSeconds = 0;
            Check.Equal("all markings", "....A...B...L...k..PPP......c...c.......", Track(tracker, snapshot));
            tracker.MarkLapped = false;
            Check.Equal("lapped markings off", "....A...B...A...B..PPP......c...c.......", Track(tracker, snapshot));
            tracker.MarkOtherClasses = false;
            Check.Equal("class markings off too", "....A...B...A...B..PPP......B...A.......", Track(tracker, snapshot));

            // A backmarker and a car lapping you on the same LED.
            snapshot.Cars = new[] { 0.10, 0.10 };
            snapshot.Ahead = new[] { false, true };
            snapshot.OtherLap = new[] { true, true };
            snapshot.OtherClass = new bool[2];
            snapshot.InPit = new bool[2];
            tracker.MarkLapped = true;
            Check.Equal("the more important car wins a shared LED", "....L..............PPP..................", Track(tracker, snapshot));
        }

        private static string Delta(double seconds)
        {
            byte[] frame = new byte[21 * 3];
            Effects.RenderDelta(new DeltaSettings(), seconds, 21, frame);
            return Picture.Of(frame, "00FF00=G", "FF0000=R", "202020=|");
        }

        private static void DeltaBar()
        {
            Check.Group("Delta to best lap (full at one second)");
            Check.Equal("level", "..........|..........", Delta(0));
            Check.Equal("half a second faster", "..........|GGGGG.....", Delta(-0.5));
            Check.Equal("a second faster", "..........|GGGGGGGGGG", Delta(-1));
            Check.Equal("five seconds faster is still just full", "..........|GGGGGGGGGG", Delta(-5));
            Check.Equal("a quarter of a second slower", "........RR|..........", Delta(0.25));
            Check.Equal("a second slower", "RRRRRRRRRR|..........", Delta(1));
        }

        private static string Gap(double ahead, double behind)
        {
            byte[] frame = new byte[21 * 3];
            Effects.RenderGap(new GapSettings(), ahead, behind, 21, frame);
            return Picture.Of(frame, "00FF00=A", "FF0000=B", "404040=|");
        }

        private static void GapBars()
        {
            Check.Group("Gap bars (a bar appears below three seconds)");
            Check.Equal("both cars far away", "..........|..........", Gap(5, 5));
            Check.Equal("exactly three seconds: still nothing", "..........|..........", Gap(3, 3));
            Check.Equal("car ahead at 1.5 s", "..........|AAAAA.....", Gap(1.5, 3));
            Check.Equal("on the bumper of the car ahead, car behind at 2.4 s", "........BB|AAAAAAAAAA", Gap(0, 2.4));
            Check.Equal("nobody ahead, car behind at 0.6 s", "..BBBBBBBB|..........", Gap(double.NaN, 0.6));
        }

        private static void SpotterGrowth()
        {
            Check.Group("Spotter growth (full size 30%, between 6 and 1 away)");
            Check.That("smallest when far", Effects.SpotterSize(30, 10, 1, 6) == 6 && Effects.SpotterSize(30, 6, 1, 6) == 6);
            Check.That("half-way", Effects.SpotterSize(30, 3.5, 1, 6) == 18);
            Check.That("full when near", Effects.SpotterSize(30, 1, 1, 6) == 30 && Effects.SpotterSize(30, 0, 1, 6) == 30);
            Check.That("the sign of the distance does not matter", Effects.SpotterSize(30, -3.5, 1, 6) == 18);
            Check.That("no usable distance gives the full size", Effects.SpotterSize(30, double.NaN, 1, 6) == 30);
            Check.That("never below one percent", Effects.SpotterSize(1, 50, 1, 6) == 1);
        }

        private static void PlacingSegments()
        {
            Check.Group("Placing segments on a strip");
            byte[] strip = new byte[10 * 3];
            byte[] ramp = { 10, 0, 0, 20, 0, 0, 30, 0, 0 };
            Effects.Place(ramp, 1, 3, false, 10000, strip);
            Effects.Place(ramp, 6, 3, true, 5000, strip);
            string reds = "";
            for (int i = 0; i < 10; i++) reds += strip[i * 3] + " ";
            Check.Equal("forward at full brightness, then reversed at half", "0 10 20 30 0 0 15 10 5 0 ", reds);
        }
    }
}

// The Test and Identify buttons of the settings screen.
//
// A preview does not go through SimHub at all: the settings screen records a request
// here, and the render thread picks it up on its next tick and draws made-up data
// instead of (or on top of) the game's. That is why previews work with no game
// running, and why they cannot disturb a session beyond the few seconds they last.

using System;

namespace WledForSimHub
{
    /// <summary>What a Test button asks the render thread to show.</summary>
    public enum TestKind
    {
        None = 0,
        Flag = 1,
        PitLimiter = 2,
        RevLights = 3,
        Abs = 4,
        Tc = 5,
        Tracker = 6,
        SpotterLeft = 7,
        SpotterRight = 8,
        Idle = 9,
        Fuel = 10,
        Delta = 11,
        Gap = 12,
        DrsAvailable = 13,
        DrsActive = 14,
        PushToPass = 15,
        Impact = 16,
        StartLights = 17,
        LapSessionBest = 18,
        LapAllTimeBest = 19,
        Sectors = 20,
        Pedals = 21,
        WheelLock = 22,
        WheelSpin = 23,
        GBall = 24,
        Speed = 25,
        Gear = 26,
        Tyres = 27,
        Damage = 28
    }

    /// <summary>
    /// The preview currently asked for, if any. Written by the UI thread, read by the
    /// render thread; every field is volatile and a request is only a handful of
    /// independent values, so no lock is needed.
    /// </summary>
    public sealed class Preview
    {
        private volatile int _kind;
        private volatile int _flag;
        private volatile int _startTick;
        private volatile int _untilTick;

        private volatile WledDeviceSettings _identifyDevice;
        private volatile SegmentSettings _identifySegment;
        private volatile int _identifyUntilTick;

        /// <summary>Starts a test that lasts <paramref name="durationMs"/> from <paramref name="now"/>.</summary>
        /// <param name="flag">Which flag, when <paramref name="kind"/> is TestKind.Flag.</param>
        public void Start(TestKind kind, TrackFlag flag, int durationMs, int now)
        {
            _flag = (int)flag;
            _startTick = now;
            _untilTick = now + durationMs;
            _kind = (int)kind; // last, so a reader never sees the new kind with old times
        }

        /// <param name="segment">Segment to animate, or null for the whole strip.</param>
        public void Identify(WledDeviceSettings device, SegmentSettings segment, int durationMs, int now)
        {
            _identifyUntilTick = now + durationMs;
            _identifySegment = segment;
            _identifyDevice = device;
        }

        /// <summary>The test running at <paramref name="now"/>, or None.</summary>
        public TestKind KindAt(int now)
        {
            return now - _untilTick < 0 ? (TestKind)_kind : TestKind.None;
        }

        public TrackFlag Flag
        {
            get { return (TrackFlag)_flag; }
        }

        public int ElapsedMs(int now)
        {
            return now - _startTick;
        }

        public int DurationMs
        {
            get { return _untilTick - _startTick; }
        }

        /// <summary>How far through the test we are, 0 to 1.</summary>
        public double Progress(int now)
        {
            return Numbers.Clamp01(ElapsedMs(now) / (double)Math.Max(1, DurationMs));
        }

        /// <summary>The device being identified at <paramref name="now"/>, or null.</summary>
        public WledDeviceSettings IdentifiedDevice(int now)
        {
            WledDeviceSettings device = _identifyDevice;
            if (device != null && now - _identifyUntilTick >= 0)
            {
                _identifyDevice = null;
                return null;
            }
            return device;
        }

        /// <summary>The one segment being identified, or null for the whole strip.</summary>
        public SegmentSettings IdentifiedSegment
        {
            get { return _identifySegment; }
        }

        /// <summary>Which Shows tick a segment needs for a test to appear on it.</summary>
        public static Feature FeatureOf(TestKind kind)
        {
            switch (kind)
            {
                case TestKind.PitLimiter: return Feature.PitLimiter;
                case TestKind.RevLights: return Feature.RevLights;
                case TestKind.Abs:
                case TestKind.Tc: return Feature.Assists;
                case TestKind.Tracker: return Feature.Tracker;
                case TestKind.SpotterLeft:
                case TestKind.SpotterRight: return Feature.Spotter;
                case TestKind.Idle: return Feature.Idle;
                case TestKind.Impact: return Feature.Impact;
                case TestKind.StartLights: return Feature.StartLights;
                case TestKind.LapSessionBest:
                case TestKind.LapAllTimeBest: return Feature.LapResult;
                case TestKind.Sectors: return Feature.Sectors;
                case TestKind.Pedals: return Feature.Pedals;
                case TestKind.WheelLock:
                case TestKind.WheelSpin: return Feature.WheelSlip;
                case TestKind.GBall: return Feature.GBall;
                case TestKind.Speed: return Feature.Speed;
                case TestKind.Gear: return Feature.Gear;
                case TestKind.Tyres: return Feature.Tyres;
                case TestKind.Damage: return Feature.Damage;
                case TestKind.Fuel: return Feature.Fuel;
                case TestKind.Delta: return Feature.Delta;
                case TestKind.Gap: return Feature.Gap;
                case TestKind.DrsAvailable:
                case TestKind.DrsActive:
                case TestKind.PushToPass: return Feature.Drs;
                default: return Feature.Flags;
            }
        }

        // ------------------------------------------------------------------ made-up data

        /// <summary>
        /// Start lights: five lights come on one by one over the first half of the test,
        /// stay on for a moment, then go out for "go".
        /// </summary>
        public static StartPhase StartLights(int elapsedMs, int durationMs, out int lit, out int total)
        {
            total = Telemetry.DefaultStartLights;
            int stepMs = Math.Max(1, durationMs / 10);
            int step = elapsedMs / stepMs;
            lit = Math.Min(total, step + 1);
            // Steps 0 to 4 light the lights, steps 5 and 6 hold them, the rest is "go".
            return step < 7 ? StartPhase.Lights : StartPhase.Go;
        }

        /// <summary>Sector colours: the three sectors come in one after another, one of each kind.</summary>
        public static SectorResult[] Sectors(double progress)
        {
            return new[]
            {
                SectorResult.Faster,
                progress >= 1.0 / 3 ? SectorResult.Best : SectorResult.None,
                progress >= 2.0 / 3 ? SectorResult.Slower : SectorResult.None
            };
        }

        /// <summary>Pedal bars: accelerate through the first half of the test, then brake.</summary>
        public static void Pedals(double progress, out double throttle, out double brake)
        {
            throttle = progress < 0.5 ? progress * 2 : 0;
            brake = progress < 0.5 ? 0 : 2 - progress * 2;
        }

        /// <summary>G-force ball: swing to one side and the other, twice.</summary>
        public static double LateralG(BallSettings ball, double progress)
        {
            return Math.Sin(progress * 4 * Math.PI) * ball.FullScaleTenths / 10.0;
        }

        private const int TestGears = 6;

        /// <summary>Gear indicator: up through six gears, revving to the shift point in each.</summary>
        public static string Gear(RevLightSettings rev, double progress, out double revRatio)
        {
            double gears = Math.Min(progress, 0.999) * TestGears;
            int gear = (int)gears;
            double start = rev.StartPercent / 100.0, shift = rev.ShiftPercent / 100.0 + 0.02;
            revRatio = start + (shift - start) * (gears - gear) * 1.2;
            return (gear + 1).ToString();
        }

        /// <summary>Tyre wear: the four tyres wear at different speeds, the rear right not at all.</summary>
        public static double[] Tyres(double progress)
        {
            return new[] { 100 - 80 * progress, 100 - 50 * progress, 100 - 25 * progress, 100 };
        }

        /// <summary>Speed glow: from standstill to the top speed.</summary>
        public static double SpeedKmh(SpeedSettings speed, double progress)
        {
            return progress * speed.TopSpeedKmh;
        }

        /// <summary>Rev lights: sweep from just below the first LED up to the shift point, then hold it.</summary>
        public static double RevRatio(RevLightSettings rev, int elapsedMs, int durationMs)
        {
            double start = rev.StartPercent / 100.0 - 0.03;
            double shift = rev.ShiftPercent / 100.0;
            double sweepMs = Math.Max(1, durationMs * 0.7);
            return elapsedMs >= sweepMs ? shift + 0.01 : start + (shift - start) * (elapsedMs / sweepMs);
        }

        /// <summary>Delta bar: swing from a full gain to a full loss and back, every four seconds.</summary>
        public static double DeltaSeconds(DeltaSettings delta, int elapsedMs)
        {
            double swing = Math.Sin(elapsedMs / 4000.0 * 2 * Math.PI + Math.PI / 2);
            return -swing * delta.FullScaleTenths / 10.0;
        }

        /// <summary>Spotter with "grow" on: the car closes in from the far distance to the near one.</summary>
        public static double SpotterDistance(int near, int far, int elapsedMs, int durationMs)
        {
            double closing = Numbers.Clamp01(elapsedMs / (double)Math.Max(1, durationMs * 3 / 4));
            return far - (far - near) * closing;
        }

        /// <summary>Car tracker: the player drives one lap through six slower cars, one of each kind.</summary>
        public static TrackSnapshot Track(int elapsedMs, int durationMs)
        {
            const int cars = 6;
            // Pretend the lap takes this long, so the tracker's time limit can be seen working.
            const double lapSeconds = 90;

            double lap = elapsedMs / (double)Math.Max(1, durationMs);
            TrackSnapshot snapshot = new TrackSnapshot();
            snapshot.Player = lap - Math.Floor(lap);
            snapshot.Cars = new double[cars];
            snapshot.Ahead = new bool[cars];
            snapshot.InPit = new bool[cars];
            snapshot.GapSeconds = new double[cars];
            snapshot.OtherLap = new bool[cars];
            snapshot.OtherClass = new bool[cars];

            // In order: ahead, behind, lapping you, backmarker, other class, behind.
            snapshot.OtherLap[2] = true;
            snapshot.OtherLap[3] = true;
            snapshot.OtherClass[4] = true;
            for (int i = 0; i < cars; i++)
            {
                // Spread round the lap, moving at 60% of the player's speed.
                double position = (i + 0.5) / cars + lap * 0.6;
                snapshot.Cars[i] = position - Math.Floor(position);
                snapshot.Ahead[i] = i % 2 == 0;

                double distance = snapshot.Cars[i] - snapshot.Player;
                distance -= Math.Floor(distance);
                snapshot.GapSeconds[i] = (distance < 0.5 ? distance : 1 - distance) * lapSeconds;
            }
            return snapshot;
        }
    }
}

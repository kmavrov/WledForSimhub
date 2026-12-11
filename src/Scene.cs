// The scene: everything that could be drawn right now, before deciding which
// segment shows what.
//
// Once per tick the SceneBuilder turns the latest telemetry (or a preview) into a
// Scene. The Renderer then draws each segment from that one Scene, so every strip
// and segment shows the same moment and animations stay in step.

using System;

namespace WledForSimHub
{
    /// <summary>
    /// What is going on at one tick. Times are in milliseconds since the thing started,
    /// which is what the effects animate from.
    /// </summary>
    public sealed class Scene
    {
        /// <summary>A steadily increasing, non-negative clock for things with no start of their own.</summary>
        public int ClockMs;
        /// <summary>Tempo of the effects on flags and other lasting states.</summary>
        public int TempoMs;
        /// <summary>The faster tempo used by ABS, traction control and the spotter.</summary>
        public int AssistTempoMs;
        /// <summary>Size of an ABS / TC / fuel / DRS area, as a percentage of the segment.</summary>
        public int AssistSizePercent;

        /// <summary>The flag to show, already past the priority order and the green time limit.</summary>
        public TrackFlag Flag;
        public FlagSettings FlagLook;
        public int FlagElapsedMs;

        public bool PitLimiter;
        public int PitLimiterElapsedMs;

        /// <summary>The race start is on show: lights coming on, or the "go" colour.</summary>
        public bool Start;
        /// <summary>The race is started: draw the "go" colour instead of the lights.</summary>
        public bool StartGo;
        public int StartLit;
        public int StartTotal;

        /// <summary>A lap just finished was a best: which kind, and since when it is on show.</summary>
        public LapResult LapResult;
        public int LapResultElapsedMs;

        /// <summary>One entry per sector, or null when no sector has anything to show.</summary>
        public SectorResult[] Sectors;

        public bool Pedals;
        public double Throttle;
        public double Brake;

        public bool WheelLock;
        public int WheelLockElapsedMs;
        public bool WheelSpin;
        public int WheelSpinElapsedMs;

        public bool Ball;
        public double LateralG;

        public bool Speed;
        public double SpeedKmh;

        /// <summary>The gear to show on a matrix (a digit, R or N), or null.</summary>
        public string Gear;
        /// <summary>RPM over redline for the gear indicator's own rev bar; 0 when unknown.</summary>
        public double GearRevRatio;
        /// <summary>Tread left on each tyre in percent, or null when there is nothing to show.</summary>
        public double[] TyresRemaining;
        /// <summary>Damage from 0 to 1, or negative when there is nothing to show.</summary>
        public double Damage = -1;
        /// <summary>Where the car alongside is on the spotter view, -1 (behind) to 1 (ahead).</summary>
        public double SpotterLeftForward;
        public double SpotterRightForward;

        /// <summary>The impact lights are on: a hard hit happened and its hold time is still running.</summary>
        public bool Impact;
        public int ImpactElapsedMs;

        public bool Rev;
        /// <summary>RPM divided by the redline RPM.</summary>
        public double RevRatio;

        public bool Abs;
        public int AbsElapsedMs;
        public bool Tc;
        public int TcElapsedMs;

        public bool SpotterLeft;
        public int SpotterLeftElapsedMs;
        public int SpotterLeftSizePercent;
        public bool SpotterRight;
        public int SpotterRightElapsedMs;
        public int SpotterRightSizePercent;

        public bool DrsAvailable;
        public bool DrsOpen;
        public bool PushToPass;
        public bool FuelLow;

        /// <summary>Null when there is nothing to track.</summary>
        public TrackSnapshot Track;

        public bool Delta;
        /// <summary>Negative = faster than the reference lap.</summary>
        public double DeltaSeconds;

        public bool Gaps;
        /// <summary>NaN when there is no car ahead / behind.</summary>
        public double GapAheadSeconds;
        public double GapBehindSeconds;

        /// <summary>The game is running, so idle segments show their resting look.</summary>
        public bool Idle;
    }

    /// <summary>
    /// Builds a Scene each tick. It is the one place that remembers things from tick to
    /// tick: when the current flag appeared, when the pit limiter came on, and the short
    /// signals that are stretched so they can be seen.
    /// </summary>
    public sealed class SceneBuilder
    {
        /// <summary>Telemetry older than this is ignored: the game stopped or SimHub lost it.</summary>
        private const int StaleTelemetryMs = 2000;
        /// <summary>ABS / TC can be active for a single telemetry frame: keep showing it this long so it is visible.</summary>
        public const int BurstHoldMs = 150;

        private readonly WledSettings _settings;
        private readonly object _settingsLock;
        private readonly Preview _preview;

        // The flag we would show if green had no time limit, and since when.
        private TrackFlag _flagCandidate = TrackFlag.None;
        private int _flagCandidateSince;

        private bool _pitLimiterWasOn;
        private int _pitLimiterSince;

        private readonly HeldSignal _impact = new HeldSignal();

        // "Go" is only shown when the lights were seen coming on first, and then only for a while.
        private bool _startArmed;
        private bool _startWasGo;
        private int _startGoSince;
        private bool _startGoRunning;
        private readonly HeldSignal _wheelLock = new HeldSignal();
        private readonly HeldSignal _wheelSpin = new HeldSignal();

        /// <summary>Laps finished when we last looked, or -1 when not driving.</summary>
        private int _lapsSeen = -1;
        private LapResult _lapResult = LapResult.None;
        private int _lapResultSince;

        /// <summary>Two lap times this close are the same lap time.</summary>
        private const double SameTimeSeconds = 0.0005;

        private readonly HeldSignal _abs = new HeldSignal();
        private readonly HeldSignal _tc = new HeldSignal();
        private readonly HeldSignal _spotterLeft = new HeldSignal();
        private readonly HeldSignal _spotterRight = new HeldSignal();

        public SceneBuilder(WledSettings settings, object settingsLock, Preview preview)
        {
            _settings = settings;
            _settingsLock = settingsLock;
            _preview = preview;
        }

        public Scene Build(int now, Telemetry telemetry)
        {
            TestKind test = _preview.KindAt(now);
            bool fresh = now - telemetry.Tick <= StaleTelemetryMs;
            // "live" gates everything that comes from the game. Tests ignore it, so they
            // work with the master switch off and with no game running.
            bool live = _settings.Enabled && fresh;

            Scene scene = new Scene();
            scene.ClockMs = now & 0x7FFFFFFF;
            scene.TempoMs = Math.Max(50, _settings.FlashIntervalMs);
            scene.AssistTempoMs = Math.Max(30, _settings.AssistIntervalMs);
            scene.AssistSizePercent = _settings.AssistSizePercent;

            BuildFlag(scene, now, test, live, telemetry);
            BuildPitLimiter(scene, now, test, live, telemetry);
            BuildImpact(scene, now, test, live, telemetry);
            BuildStartLights(scene, now, test, live, telemetry);
            BuildLapResult(scene, now, test, live, telemetry);
            BuildAssists(scene, now, test, live, telemetry);
            BuildSpotter(scene, now, test, live, telemetry);
            BuildLastingStates(scene, test, live, telemetry);
            BuildDisplays(scene, now, test, live, telemetry);
            return scene;
        }

        private void BuildFlag(Scene scene, int now, TestKind test, bool live, Telemetry telemetry)
        {
            bool testing = test == TestKind.Flag;
            TrackFlag wanted = testing ? _preview.Flag : (live ? PickFlag(telemetry) : TrackFlag.None);
            if (wanted != _flagCandidate)
            {
                _flagCandidate = wanted;
                _flagCandidateSince = now;
            }
            scene.FlagElapsedMs = now - _flagCandidateSince;

            // Many games report green for the whole session, so it is only shown for a while.
            int greenLimitMs = _settings.GreenDurationSec * 1000;
            bool greenExpired = !testing && _flagCandidate == TrackFlag.Green
                && greenLimitMs > 0 && scene.FlagElapsedMs >= greenLimitMs;

            scene.Flag = greenExpired ? TrackFlag.None : _flagCandidate;
            if (scene.Flag != TrackFlag.None)
            {
                lock (_settingsLock) { scene.FlagLook = _settings.Find(scene.Flag); }
            }
        }

        /// <summary>The most important flag that the game reports and the user has not switched off.</summary>
        private TrackFlag PickFlag(Telemetry telemetry)
        {
            if (telemetry.FlagMask == 0) return TrackFlag.None;
            lock (_settingsLock)
            {
                // TrackFlag is numbered in ascending importance.
                for (TrackFlag flag = TrackFlag.Black; flag >= TrackFlag.Green; flag--)
                {
                    if (!telemetry.HasFlag(flag)) continue;
                    FlagSettings look = _settings.Find(flag);
                    if (look != null && look.Enabled) return flag;
                }
            }
            return TrackFlag.None;
        }

        private void BuildPitLimiter(Scene scene, int now, TestKind test, bool live, Telemetry telemetry)
        {
            scene.PitLimiter = test == TestKind.PitLimiter
                || (live && telemetry.PitLimiter && _settings.PitLimiter.Enabled);
            if (scene.PitLimiter && !_pitLimiterWasOn) _pitLimiterSince = now;
            _pitLimiterWasOn = scene.PitLimiter;
            scene.PitLimiterElapsedMs = now - _pitLimiterSince;
        }

        /// <summary>A hit is over in a frame or two, so the lights carry on for the hold time afterwards.</summary>
        private void BuildImpact(Scene scene, int now, TestKind test, bool live, Telemetry telemetry)
        {
            ImpactSettings impact = _settings.Impact;
            bool testing = test == TestKind.Impact;
            bool hit = live && impact.Enabled && telemetry.GForce >= impact.ThresholdTenths / 10.0;
            scene.Impact = _impact.Update(now, testing || hit, testing, impact.HoldSeconds * 1000);
            scene.ImpactElapsedMs = now - _impact.Since;
        }

        private void BuildStartLights(Scene scene, int now, TestKind test, bool live, Telemetry telemetry)
        {
            StartLightSettings start = _settings.StartLights;
            StartPhase phase = StartPhase.None;
            int lit = 0, total = 0;
            if (test == TestKind.StartLights)
            {
                phase = Preview.StartLights(_preview.ElapsedMs(now), _preview.DurationMs, out lit, out total);
            }
            else if (live && start.Enabled)
            {
                phase = telemetry.StartPhase;
                lit = telemetry.StartLit;
                total = telemetry.StartTotal;
            }

            // Games keep reporting "go" long after the start, and report it again after a
            // pause. So it is shown once, for a while, and only right after the lights.
            if (phase == StartPhase.Lights) _startArmed = true;
            bool go = phase == StartPhase.Go;
            if (go && !_startWasGo)
            {
                _startGoRunning = _startArmed;
                _startGoSince = now;
                _startArmed = false;
            }
            _startWasGo = go;

            if (go)
            {
                scene.StartGo = _startGoRunning && now - _startGoSince < start.GoSeconds * 1000;
                scene.Start = scene.StartGo;
            }
            else if (phase == StartPhase.Lights && lit > 0 && total > 0)
            {
                scene.Start = true;
                scene.StartLit = lit;
                scene.StartTotal = total;
            }
        }

        /// <summary>
        /// A lap result is an event, not a state: it is noticed when the lap count goes
        /// up by one while driving, and then shown for a few seconds.
        /// </summary>
        private void BuildLapResult(Scene scene, int now, TestKind test, bool live, Telemetry telemetry)
        {
            if (test == TestKind.LapSessionBest || test == TestKind.LapAllTimeBest)
            {
                scene.LapResult = test == TestKind.LapAllTimeBest ? LapResult.AllTimeBest : LapResult.SessionBest;
                scene.LapResultElapsedMs = _preview.ElapsedMs(now);
                return;
            }

            if (!live || !telemetry.Driving)
            {
                _lapsSeen = -1;
                return;
            }
            if (_lapsSeen >= 0 && telemetry.CompletedLaps == _lapsSeen + 1)
            {
                LapResult result = Judge(telemetry);
                if (result != LapResult.None)
                {
                    _lapResult = result;
                    _lapResultSince = now;
                }
            }
            _lapsSeen = telemetry.CompletedLaps;

            if (_lapResult == LapResult.None) return;
            FlagSettings look = _lapResult == LapResult.AllTimeBest ? _settings.LapAllTimeBest : _settings.LapSessionBest;
            if (look.Enabled && now - _lapResultSince < _settings.LapFlashSeconds * 1000)
            {
                scene.LapResult = _lapResult;
                scene.LapResultElapsedMs = now - _lapResultSince;
            }
            else
            {
                _lapResult = LapResult.None;
            }
        }

        /// <summary>How the lap just finished compares with your best laps.</summary>
        private static LapResult Judge(Telemetry telemetry)
        {
            double last = telemetry.LastLapSeconds;
            if (last <= 0) return LapResult.None;
            // "At least as fast as" covers both orders in which a game updates its bests.
            if (telemetry.AllTimeBestSeconds > 0 && last <= telemetry.AllTimeBestSeconds + SameTimeSeconds) return LapResult.AllTimeBest;
            if (telemetry.BestLapSeconds > 0 && last <= telemetry.BestLapSeconds + SameTimeSeconds) return LapResult.SessionBest;
            return LapResult.None;
        }

        /// <summary>
        /// At the start of a lap the lap just finished stays on show; after that the
        /// sectors of the current lap appear as they are completed.
        /// </summary>
        private SectorResult[] JudgeSectors(Telemetry telemetry)
        {
            if (telemetry.Sectors == null) return null;
            bool lapJustFinished = telemetry.CurrentLapSeconds < _settings.Sectors.HoldSeconds;
            double[] times = lapJustFinished ? telemetry.LastLapSectors : telemetry.Sectors;

            SectorResult[] results = new SectorResult[times.Length];
            bool any = false;
            for (int i = 0; i < times.Length; i++)
            {
                results[i] = JudgeSector(times[i], telemetry.SectorBests[i], telemetry.BestLapSectors[i]);
                any |= results[i] != SectorResult.None;
            }
            return any ? results : null;
        }

        private static SectorResult JudgeSector(double time, double best, double bestLap)
        {
            if (!Numbers.IsFinite(time)) return SectorResult.None;
            if (Numbers.IsFinite(best) && time <= best + SameTimeSeconds) return SectorResult.Best;
            if (Numbers.IsFinite(bestLap) && time <= bestLap + SameTimeSeconds) return SectorResult.Faster;
            return SectorResult.Slower;
        }

        private void BuildAssists(Scene scene, int now, TestKind test, bool live, Telemetry telemetry)
        {
            scene.Abs = _abs.Update(now, test == TestKind.Abs || (live && telemetry.Abs && _settings.Abs.Enabled), test == TestKind.Abs);
            scene.AbsElapsedMs = now - _abs.Since;
            scene.Tc = _tc.Update(now, test == TestKind.Tc || (live && telemetry.Tc && _settings.Tc.Enabled), test == TestKind.Tc);
            scene.TcElapsedMs = now - _tc.Since;

            bool testLock = test == TestKind.WheelLock, testSpin = test == TestKind.WheelSpin;
            scene.WheelLock = _wheelLock.Update(now, testLock || (live && telemetry.WheelLock && _settings.WheelLock.Enabled), testLock);
            scene.WheelLockElapsedMs = now - _wheelLock.Since;
            scene.WheelSpin = _wheelSpin.Update(now, testSpin || (live && telemetry.WheelSpin && _settings.WheelSpin.Enabled), testSpin);
            scene.WheelSpinElapsedMs = now - _wheelSpin.Since;
        }

        private void BuildSpotter(Scene scene, int now, TestKind test, bool live, Telemetry telemetry)
        {
            bool testLeft = test == TestKind.SpotterLeft, testRight = test == TestKind.SpotterRight;
            scene.SpotterLeft = _spotterLeft.Update(now, testLeft || (live && telemetry.SpotterLeft && _settings.SpotterLeft.Enabled), testLeft);
            scene.SpotterLeftElapsedMs = now - _spotterLeft.Since;
            scene.SpotterRight = _spotterRight.Update(now, testRight || (live && telemetry.SpotterRight && _settings.SpotterRight.Enabled), testRight);
            scene.SpotterRightElapsedMs = now - _spotterRight.Since;

            double sweep = _preview.Progress(now) * 2 - 1;
            double range = _settings.SpotterFarDistance;
            scene.SpotterLeftForward = testLeft ? sweep : MatrixEffects.RadarForward(telemetry.SpotterLeftDistance, telemetry.SpotterLeftAngle, range);
            scene.SpotterRightForward = testRight ? sweep : MatrixEffects.RadarForward(telemetry.SpotterRightDistance, telemetry.SpotterRightAngle, range);

            int fullSize = _settings.SpotterSizePercent;
            scene.SpotterLeftSizePercent = fullSize;
            scene.SpotterRightSizePercent = fullSize;
            if (!_settings.SpotterGrow) return;

            int near = _settings.SpotterNearDistance, far = _settings.SpotterFarDistance;
            double previewDistance = Preview.SpotterDistance(near, far, _preview.ElapsedMs(now), _preview.DurationMs);
            scene.SpotterLeftSizePercent = Effects.SpotterSize(fullSize, testLeft ? previewDistance : telemetry.SpotterLeftDistance, near, far);
            scene.SpotterRightSizePercent = Effects.SpotterSize(fullSize, testRight ? previewDistance : telemetry.SpotterRightDistance, near, far);
        }

        /// <summary>States that simply are on or off: DRS, push-to-pass, low fuel, idle.</summary>
        private void BuildLastingStates(Scene scene, TestKind test, bool live, Telemetry telemetry)
        {
            scene.DrsOpen = test == TestKind.DrsActive || (live && telemetry.DrsOpen && _settings.DrsActive.Enabled);
            scene.DrsAvailable = test == TestKind.DrsAvailable || (live && telemetry.DrsAvailable && _settings.DrsAvailable.Enabled);
            scene.PushToPass = test == TestKind.PushToPass || (live && telemetry.PushToPass && _settings.PushToPass.Enabled);
            scene.FuelLow = test == TestKind.Fuel || (live && telemetry.FuelLow && _settings.Fuel.Enabled);
            // Idle only needs a loaded session, so it also shows while the game is paused.
            scene.Idle = test == TestKind.Idle || (live && telemetry.GameRunning && _settings.Idle.Enabled);
        }

        /// <summary>The features that draw a picture of their own: rev lights, car tracker, delta and gap bars.</summary>
        private void BuildDisplays(Scene scene, int now, TestKind test, bool live, Telemetry telemetry)
        {
            int elapsed = _preview.ElapsedMs(now), duration = _preview.DurationMs;

            if (test == TestKind.RevLights)
            {
                scene.Rev = true;
                scene.RevRatio = Preview.RevRatio(_settings.RevLights, elapsed, duration);
            }
            else if (live && telemetry.RevValid)
            {
                scene.Rev = true;
                scene.RevRatio = telemetry.RevRatio;
            }

            if (test == TestKind.Tracker) scene.Track = Preview.Track(elapsed, duration);
            else if (live) scene.Track = telemetry.Track;

            if (test == TestKind.Delta)
            {
                scene.Delta = true;
                scene.DeltaSeconds = Preview.DeltaSeconds(_settings.Delta, elapsed);
            }
            else if (live && telemetry.DeltaValid)
            {
                scene.Delta = true;
                scene.DeltaSeconds = telemetry.DeltaSeconds;
            }

            if (test == TestKind.Gap)
            {
                // You catch the car ahead while the car behind drops away.
                double fullScale = _settings.Gap.FullScaleTenths / 10.0;
                double progress = _preview.Progress(now);
                scene.Gaps = true;
                scene.GapAheadSeconds = fullScale * (1 - progress);
                scene.GapBehindSeconds = fullScale * progress;
            }
            else if (live && telemetry.GapsValid)
            {
                scene.Gaps = true;
                scene.GapAheadSeconds = telemetry.GapAheadSeconds;
                scene.GapBehindSeconds = telemetry.GapBehindSeconds;
            }

            BuildDrivingDisplays(scene, now, test, live && telemetry.Driving, telemetry);
        }

        /// <summary>The displays that follow the car itself: sectors, pedals, G-force ball and speed glow.</summary>
        private void BuildDrivingDisplays(Scene scene, int now, TestKind test, bool driving, Telemetry telemetry)
        {
            double progress = _preview.Progress(now);

            if (test == TestKind.Sectors) scene.Sectors = Preview.Sectors(progress);
            else if (driving) scene.Sectors = JudgeSectors(telemetry);

            if (test == TestKind.Pedals)
            {
                scene.Pedals = true;
                Preview.Pedals(progress, out scene.Throttle, out scene.Brake);
            }
            else if (driving)
            {
                scene.Pedals = true;
                scene.Throttle = telemetry.Throttle;
                scene.Brake = telemetry.Brake;
            }

            if (test == TestKind.GBall)
            {
                scene.Ball = true;
                scene.LateralG = Preview.LateralG(_settings.GBall, progress);
            }
            else if (driving && telemetry.LateralValid)
            {
                scene.Ball = true;
                scene.LateralG = telemetry.LateralG;
            }

            if (test == TestKind.Speed)
            {
                scene.Speed = true;
                scene.SpeedKmh = Preview.SpeedKmh(_settings.Speed, progress);
            }
            else if (driving)
            {
                scene.Speed = true;
                scene.SpeedKmh = telemetry.SpeedKmh;
            }

            if (test == TestKind.Gear)
            {
                scene.Gear = Preview.Gear(_settings.RevLights, progress, out scene.GearRevRatio);
            }
            else if (driving)
            {
                scene.Gear = telemetry.Gear;
                scene.GearRevRatio = telemetry.RevValid ? telemetry.RevRatio : 0;
            }

            if (test == TestKind.Tyres) scene.TyresRemaining = Preview.Tyres(progress);
            else if (driving) scene.TyresRemaining = telemetry.TyresRemaining;

            if (test == TestKind.Damage) scene.Damage = progress;
            else if (driving) scene.Damage = telemetry.Damage;
        }

        /// <summary>
        /// An on/off signal that stays "on" for a while after it stops, so that even a
        /// single-frame burst of ABS, or the instant of a hit, can be seen on the strip.
        /// </summary>
        private sealed class HeldSignal
        {
            /// <summary>When the signal last went from off to on.</summary>
            public int Since;
            private bool _shown;
            private bool _shownByTest;
            private int _lastActiveTick;

            /// <param name="testing">A test of this signal is running; tests end sharply, without the hold.</param>
            public bool Update(int now, bool active, bool testing)
            {
                return Update(now, active, testing, BurstHoldMs);
            }

            /// <param name="holdMs">How long to stay on after the signal stops.</param>
            public bool Update(int now, bool active, bool testing, int holdMs)
            {
                if (active)
                {
                    if (!_shown) Since = now;
                    _lastActiveTick = now;
                    _shown = true;
                    _shownByTest = testing;
                }
                else if (_shown && (_shownByTest || now - _lastActiveTick >= holdMs))
                {
                    _shown = false;
                }
                return _shown;
            }
        }
    }
}

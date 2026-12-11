// Turns a Scene into frames and sends them to the strips.
//
// One call to Tick() does everything for one moment in time:
//
//   telemetry or preview --SceneBuilder--> Scene
//   Scene + segment      --DrawSegment-->  the segment's picture (or nothing)
//   all segments         --Compose-->      one frame for the whole strip
//   frame                --Send-->         WLED, only if it changed
//
// The class knows nothing about SimHub or threads. The plugin calls Tick() from its
// render thread; the tests call it directly with made-up times and telemetry.

using System;
using System.Collections.Generic;

namespace WledForSimHub
{
    public sealed class Renderer
    {
        /// <summary>WLED drops out of realtime mode this long after the last frame.</summary>
        private const byte RealtimeTimeoutSeconds = 2;
        /// <summary>An unchanged frame is re-sent this often so that the timeout above never runs out.</summary>
        private const int KeepAliveMs = 500;
        /// <summary>At most one frame per strip in this time, about 30 frames a second.</summary>
        private const int MinSendIntervalMs = 30;
        /// <summary>Tempo of the white chase that Identify runs.</summary>
        private const int IdentifyTempoMs = 320;

        private static readonly byte[] White = { 255, 255, 255 };
        private static readonly byte[] Black = { 0, 0, 0 };

        private readonly WledSettings _settings;
        private readonly object _settingsLock;
        private readonly IStripSender _sender;
        private readonly SceneBuilder _sceneBuilder;
        private readonly Dictionary<WledDeviceSettings, StripState> _strips = new Dictionary<WledDeviceSettings, StripState>();

        private volatile Telemetry _telemetry = Telemetry.None;
        private volatile bool _telemetryDrawn;
        private volatile bool _wantsTrack;
        private volatile bool _wantsGaps;
        private volatile int _shownFlag;

        /// <summary>Test and Identify requests from the settings screen.</summary>
        public readonly Preview Preview = new Preview();

        /// <param name="settingsLock">Guards the settings' lists (devices, segments, flags), which the settings screen edits while this runs.</param>
        /// <summary>Where to note what changes, when the user asked for a debug log. May stay null.</summary>
        public DebugLog Log;
        private string _loggedGame, _loggedScene;

        public Renderer(WledSettings settings, object settingsLock, IStripSender sender)
        {
            _settings = settings;
            _settingsLock = settingsLock;
            _sender = sender;
            _sceneBuilder = new SceneBuilder(settings, settingsLock, Preview);
        }

        /// <summary>The most recent telemetry. Set from SimHub's data thread, read on the render thread.</summary>
        public Telemetry Telemetry
        {
            get { return _telemetry; }
            set
            {
                Telemetry next = value ?? Telemetry.None;
                // The game reports faster than we draw, and a hit can be a single frame. If
                // the frame being replaced was never drawn, its G-force must not be lost.
                Telemetry unseen = _telemetry;
                if (!_telemetryDrawn && next != Telemetry.None && unseen.GForce > next.GForce) next.GForce = unseen.GForce;
                _telemetryDrawn = false;
                _telemetry = next;
            }
        }

        /// <summary>Some switched-on segment shows the car tracker, so the reader should collect car positions.</summary>
        public bool WantsTrack
        {
            get { return _wantsTrack; }
        }

        /// <summary>Some switched-on segment shows the gap bars, so the reader should collect gaps.</summary>
        public bool WantsGaps
        {
            get { return _wantsGaps; }
        }

        /// <summary>The flag on show right now, for the SimHub property.</summary>
        public TrackFlag ShownFlag
        {
            get { return (TrackFlag)_shownFlag; }
        }

        /// <summary>Draws and sends one moment in time.</summary>
        /// <param name="now">Environment.TickCount, or any millisecond clock in tests.</param>
        public void Tick(int now)
        {
            Scene scene = _sceneBuilder.Build(now, _telemetry);
            _telemetryDrawn = true;
            _shownFlag = (int)scene.Flag;
            if (Log != null && Log.Enabled) LogChanges(scene);

            WledDeviceSettings identified = Preview.IdentifiedDevice(now);
            HashSet<WledDeviceSettings> handled = new HashSet<WledDeviceSettings>();
            bool wantsTrack = false, wantsGaps = false;

            foreach (WledDeviceSettings device in DevicesSnapshot())
            {
                // Identify works on a strip that is switched off: that is how you find out which one it is.
                if (!device.Enabled && device != identified) continue;
                handled.Add(device);

                SegmentSettings[] segments = SegmentsSnapshot(device);
                if (device.Enabled)
                {
                    foreach (SegmentSettings segment in segments)
                    {
                        wantsTrack |= segment.ShowTracker;
                        wantsGaps |= segment.ShowGap;
                    }
                }

                int ledCount = device.GetTotalLeds();
                byte[] frame = device == identified
                    ? ComposeIdentify(device, segments, ledCount, scene)
                    : Compose(device, segments, ledCount, scene);
                Send(device, frame, ledCount, now);
            }

            _wantsTrack = wantsTrack;
            _wantsGaps = wantsGaps;
            ReleaseStripsNotIn(handled);
        }

        /// <summary>Notes what the game reports and what is on show, each only when it differs from the last note.</summary>
        private void LogChanges(Scene scene)
        {
            string game = DebugLog.Describe(_telemetry);
            if (game != _loggedGame) Log.Write(game);
            _loggedGame = game;

            string showing = DebugLog.Describe(scene);
            if (showing != _loggedScene) Log.Write(showing);
            _loggedScene = showing;
        }

        /// <summary>Notes something about one strip, naming it by its place in the device list.</summary>
        private void LogStrip(WledDeviceSettings device, string what)
        {
            if (Log == null || !Log.Enabled) return;
            int index;
            lock (_settingsLock)
            {
                index = _settings.Devices.IndexOf(device);
            }
            Log.Write("device " + (index + 1) + ": " + what);
        }

        /// <summary>Hands every strip back to WLED. Called when the plugin stops.</summary>
        public void ReleaseAll()
        {
            ReleaseStripsNotIn(new HashSet<WledDeviceSettings>());
        }

        // ------------------------------------------------------------------ composing a strip

        /// <summary>
        /// The frame for a whole strip: every segment draws its own picture into its own
        /// range. Null when no segment has anything to show, which hands the strip back
        /// to WLED. LEDs outside every segment, and segments with nothing to show while
        /// another one is lit, stay dark: WLED's realtime mode takes the whole strip.
        /// </summary>
        private byte[] Compose(WledDeviceSettings device, SegmentSettings[] segments, int ledCount, Scene scene)
        {
            byte[] strip = null;
            foreach (SegmentSettings segment in segments)
            {
                int start, length;
                segment.GetRange(ledCount, out start, out length);
                if (segment.IsMatrix(length))
                {
                    byte[] cells = DrawMatrix(segment, scene);
                    if (cells == null) continue;
                    if (strip == null) strip = new byte[ledCount * 3];
                    PlaceCells(device, segment, cells, start, strip);
                    continue;
                }
                byte[] picture = DrawSegment(segment, length, scene);
                if (picture == null) continue;
                if (strip == null) strip = new byte[ledCount * 3];
                Effects.Place(picture, start, length, segment.Reverse, Brightness(device, segment), strip);
            }
            return strip;
        }

        /// <summary>Puts a matrix picture on the strip, each cell at the LED that is wired there.</summary>
        private void PlaceCells(WledDeviceSettings device, SegmentSettings segment, byte[] cells, int start, byte[] strip)
        {
            Effects.Place(Matrix.Wire(cells, segment), start, cells.Length / 3, false, Brightness(device, segment), strip);
        }

        /// <summary>
        /// Identify: a white chase over the whole strip, or over one segment while the
        /// other segments carry on as usual. A matrix shows which way up it is instead.
        /// </summary>
        private byte[] ComposeIdentify(WledDeviceSettings device, SegmentSettings[] segments, int ledCount, Scene scene)
        {
            SegmentSettings target = Preview.IdentifiedSegment;
            byte[] strip = new byte[ledCount * 3];

            bool wholeStrip = target == null || Array.IndexOf(segments, target) < 0;
            if (wholeStrip)
            {
                Effects.Place(IdentifyChase(ledCount, scene), 0, ledCount, false, Brightness(device, null), strip);
                return strip;
            }

            foreach (SegmentSettings segment in segments)
            {
                int start, length;
                segment.GetRange(ledCount, out start, out length);
                if (segment == target && segment.IsMatrix(length))
                {
                    PlaceCells(device, segment, Matrix.Orientation(segment.MatrixWidth, segment.MatrixHeight), start, strip);
                    continue;
                }
                if (segment.IsMatrix(length))
                {
                    byte[] cells = device.Enabled ? DrawMatrix(segment, scene) : null;
                    if (cells != null) PlaceCells(device, segment, cells, start, strip);
                    continue;
                }
                byte[] picture;
                if (segment == target) picture = IdentifyChase(length, scene);
                else picture = device.Enabled ? DrawSegment(segment, length, scene) : null;
                if (picture != null) Effects.Place(picture, start, length, segment.Reverse, Brightness(device, segment), strip);
            }
            return strip;
        }

        private static byte[] IdentifyChase(int length, Scene scene)
        {
            byte[] picture = new byte[length * 3];
            Effects.Render(FlagEffect.Chase, scene.ClockMs, IdentifyTempoMs, length, White, Black, picture);
            return picture;
        }

        /// <summary>Master x device x segment brightness, in ten-thousandths (10000 = full).</summary>
        private int Brightness(WledDeviceSettings device, SegmentSettings segment)
        {
            int scale = Numbers.Clamp(_settings.BrightnessPercent, 1, 100)
                * Numbers.Clamp(device.BrightnessPercent, 1, 100);
            if (segment != null) scale = scale * Numbers.Clamp(segment.BrightnessPercent, 1, 100) / 100;
            return scale;
        }

        // ------------------------------------------------------------------ drawing a segment

        /// <summary>
        /// The picture for one segment, 3 bytes per LED, or null when it has nothing to
        /// show. This method is the layer order, top to bottom of the list winning:
        ///
        ///   1. impact lights        take the whole segment
        ///   2. pit limiter          takes the whole segment
        ///   3. start lights         take the whole segment
        ///   4. lap result flash     takes the whole segment
        ///   5. flag                 takes the whole segment
        ///   6. one base             the first that applies of: rev lights, car tracker,
        ///                           delta bar, gap bars, sector colours, pedal bars,
        ///                           G-force ball, speed glow, idle
        ///   7. overlays on the base fuel, DRS / push-to-pass, wheel lock / spin, ABS / TC
        ///                           (hidden by a flag)
        ///   8. spotter              over the flag, base and overlays
        /// </summary>
        private byte[] DrawSegment(SegmentSettings segment, int length, Scene scene)
        {
            byte[] picture = new byte[length * 3];
            if (DrawTakeover(segment, length, scene, picture)) return picture;

            bool drewSomething;
            if (FlagShown(segment, scene))
            {
                DrawLook(scene.FlagLook, scene.FlagElapsedMs, scene.TempoMs, length, picture);
                drewSomething = true;
            }
            else
            {
                drewSomething = DrawBase(segment, length, scene, picture);
                drewSomething |= DrawOverlays(segment, length, scene, picture);
            }
            drewSomething |= DrawSpotter(segment, length, scene, picture);

            return drewSomething ? picture : null;
        }

        /// <summary>Steps 1 to 4: the looks that take the whole segment and hide even a flag.</summary>
        private bool DrawTakeover(SegmentSettings segment, int length, Scene scene, byte[] picture)
        {
            if (scene.Impact && segment.ShowImpact)
            {
                DrawLook(_settings.Impact, scene.ImpactElapsedMs, scene.TempoMs, length, picture);
                return true;
            }
            if (scene.PitLimiter && segment.ShowPitLimiter)
            {
                DrawLook(_settings.PitLimiter, scene.PitLimiterElapsedMs, scene.TempoMs, length, picture);
                return true;
            }
            if (scene.Start && segment.ShowStartLights)
            {
                if (scene.StartGo) Effects.Render(FlagEffect.Solid, 0, scene.TempoMs, length, Effects.Parse(_settings.StartLights.GoColor), Black, picture);
                else Effects.RenderStartLights(scene.StartLit, scene.StartTotal, Effects.Parse(_settings.StartLights.Color), length, picture);
                return true;
            }
            if (scene.LapResult != LapResult.None && segment.ShowLapResult)
            {
                FlagSettings look = scene.LapResult == LapResult.AllTimeBest ? _settings.LapAllTimeBest : _settings.LapSessionBest;
                DrawLook(look, scene.LapResultElapsedMs, scene.TempoMs, length, picture);
                return true;
            }
            return false;
        }

        private static bool FlagShown(SegmentSettings segment, Scene scene)
        {
            return scene.Flag != TrackFlag.None && segment.ShowFlags;
        }

        // ------------------------------------------------------------------ drawing a matrix

        /// <summary>
        /// The picture for a matrix segment, as cells, or null when it has nothing to
        /// show. The layers are those of a strip, with the matrix's own pictures where
        /// it has them:
        ///
        ///   1. spotter              the view from above, while a car is alongside
        ///   2. the takeovers        impact, pit limiter, start lights, lap result
        ///   3. flag                 a checkered flag as squares, the others as on a strip
        ///   4. a matrix display     the gear, or the car with its tyres and damage
        ///   5. what a strip shows   its base and overlays, as columns
        /// </summary>
        private byte[] DrawMatrix(SegmentSettings segment, Scene scene)
        {
            int width = segment.MatrixWidth, height = segment.MatrixHeight;
            if (segment.ShowSpotter && (scene.SpotterLeft || scene.SpotterRight))
            {
                return MatrixEffects.Radar(scene.SpotterLeft, scene.SpotterLeftForward, Effects.Parse(_settings.SpotterLeft.Color),
                    scene.SpotterRight, scene.SpotterRightForward, Effects.Parse(_settings.SpotterRight.Color), width, height);
            }

            byte[] line = new byte[width * 3];
            if (DrawTakeover(segment, width, scene, line)) return Columns(segment, line);
            if (FlagShown(segment, scene))
            {
                FlagSettings look = scene.FlagLook;
                if (look != null && look.Effect == FlagEffect.Checkered)
                {
                    return MatrixEffects.Checkered(Effects.Parse(look.Color), Effects.Parse(look.Color2), scene.FlagElapsedMs, scene.TempoMs, width, height);
                }
                DrawLook(look, scene.FlagElapsedMs, scene.TempoMs, width, line);
                return Columns(segment, line);
            }

            if (scene.Gear != null && segment.ShowGear)
            {
                return MatrixEffects.Gear(_settings.Gear, _settings.RevLights, scene.Gear, scene.GearRevRatio, scene.ClockMs, width, height);
            }
            double[] tyres = segment.ShowTyres ? scene.TyresRemaining : null;
            double damage = segment.ShowDamage ? scene.Damage : -1;
            if (tyres != null || damage >= 0)
            {
                return MatrixEffects.Car(_settings.Tyres, tyres, _settings.Damage, damage, width, height);
            }

            bool drewSomething = DrawBase(segment, width, scene, line);
            drewSomething |= DrawOverlays(segment, width, scene, line);
            return drewSomething ? Columns(segment, line) : null;
        }

        /// <summary>A picture drawn for a strip, shown on a matrix as columns.</summary>
        private static byte[] Columns(SegmentSettings segment, byte[] line)
        {
            return Matrix.FromLine(line, segment.MatrixWidth, segment.MatrixHeight, segment.Reverse);
        }

        /// <summary>Step 6: the first base that this segment shows and that has something to say.</summary>
        private bool DrawBase(SegmentSettings segment, int length, Scene scene, byte[] picture)
        {
            if (scene.Rev && segment.ShowRevLights)
            {
                Effects.RenderRev(_settings.RevLights, scene.RevRatio, scene.ClockMs, length, picture);
                return true;
            }
            if (scene.Track != null && segment.ShowTracker)
            {
                Effects.RenderTracker(_settings.Tracker, scene.Track, length, picture);
                return true;
            }
            if (scene.Delta && segment.ShowDelta)
            {
                Effects.RenderDelta(_settings.Delta, scene.DeltaSeconds, length, picture);
                return true;
            }
            if (scene.Gaps && segment.ShowGap)
            {
                Effects.RenderGap(_settings.Gap, scene.GapAheadSeconds, scene.GapBehindSeconds, length, picture);
                return true;
            }
            if (scene.Sectors != null && segment.ShowSectors)
            {
                Effects.RenderSectors(_settings.Sectors, scene.Sectors, length, picture);
                return true;
            }
            if (scene.Pedals && segment.ShowPedals)
            {
                Effects.RenderPedals(_settings.Pedals, scene.Throttle, scene.Brake, length, picture);
                return true;
            }
            if (scene.Ball && segment.ShowGBall)
            {
                Effects.RenderBall(_settings.GBall, scene.LateralG, length, picture);
                return true;
            }
            if (scene.Speed && segment.ShowSpeed)
            {
                Effects.RenderSpeed(_settings.Speed, scene.SpeedKmh, length, picture);
                return true;
            }
            if (scene.Idle && segment.ShowIdle)
            {
                DrawLook(_settings.Idle, scene.ClockMs, scene.TempoMs, length, picture);
                return true;
            }
            return false;
        }

        /// <summary>Step 7: the area overlays, later ones drawn over earlier ones.</summary>
        private bool DrawOverlays(SegmentSettings segment, int length, Scene scene, byte[] picture)
        {
            bool drew = false;
            int size = scene.AssistSizePercent;

            // Fuel, DRS and push-to-pass last for a while, so they animate at the flag
            // tempo from the shared clock. ABS and TC are short bursts with their own,
            // faster tempo, counted from when the burst began.
            if (segment.ShowFuel)
            {
                drew |= DrawOverlay(scene.FuelLow, _settings.Fuel, size, scene.ClockMs, scene.TempoMs, length, picture);
            }
            if (segment.ShowDrs)
            {
                // An open DRS replaces the "available" look.
                AssistSettings drs = scene.DrsOpen ? _settings.DrsActive : _settings.DrsAvailable;
                drew |= DrawOverlay(scene.DrsOpen || scene.DrsAvailable, drs, size, scene.ClockMs, scene.TempoMs, length, picture);
                drew |= DrawOverlay(scene.PushToPass, _settings.PushToPass, size, scene.ClockMs, scene.TempoMs, length, picture);
            }
            if (segment.ShowWheelSlip)
            {
                drew |= DrawOverlay(scene.WheelSpin, _settings.WheelSpin, size, scene.WheelSpinElapsedMs, scene.AssistTempoMs, length, picture);
                drew |= DrawOverlay(scene.WheelLock, _settings.WheelLock, size, scene.WheelLockElapsedMs, scene.AssistTempoMs, length, picture);
            }
            if (segment.ShowAssists)
            {
                drew |= DrawOverlay(scene.Tc, _settings.Tc, size, scene.TcElapsedMs, scene.AssistTempoMs, length, picture);
                drew |= DrawOverlay(scene.Abs, _settings.Abs, size, scene.AbsElapsedMs, scene.AssistTempoMs, length, picture);
            }
            return drew;
        }

        /// <summary>Step 8: a car alongside, drawn even over a flag.</summary>
        private bool DrawSpotter(SegmentSettings segment, int length, Scene scene, byte[] picture)
        {
            if (!segment.ShowSpotter) return false;
            bool drew = DrawOverlay(scene.SpotterLeft, _settings.SpotterLeft, scene.SpotterLeftSizePercent, scene.SpotterLeftElapsedMs, scene.AssistTempoMs, length, picture);
            drew |= DrawOverlay(scene.SpotterRight, _settings.SpotterRight, scene.SpotterRightSizePercent, scene.SpotterRightElapsedMs, scene.AssistTempoMs, length, picture);
            return drew;
        }

        /// <summary>Draws one overlay if it is active. Returns whether it drew.</summary>
        private static bool DrawOverlay(bool active, AssistSettings look, int sizePercent, int elapsedMs, int tempoMs, int length, byte[] picture)
        {
            if (!active) return false;
            Effects.Overlay(look, sizePercent, elapsedMs, tempoMs, length, picture);
            return true;
        }

        /// <summary>Fills a segment with a look: two colours and an effect.</summary>
        private static void DrawLook(FlagSettings look, int elapsedMs, int tempoMs, int length, byte[] picture)
        {
            FlagEffect effect = look != null ? look.Effect : FlagEffect.Solid;
            byte[] main = Effects.Parse(look != null ? look.Color : "#FFFFFF");
            byte[] second = Effects.Parse(look != null ? look.Color2 : "#000000");
            Effects.Render(effect, elapsedMs, tempoMs, length, main, second, picture);
        }

        // ------------------------------------------------------------------ sending

        /// <summary>What we last did to one strip.</summary>
        private sealed class StripState
        {
            /// <summary>We are sending frames, so WLED is in realtime mode.</summary>
            public bool Live;
            public byte[] LastFrame;
            /// <summary>The last frame could not be sent, so that the log says so once and not per frame.</summary>
            public bool SendFailing;
            public int LastSendTick;
        }

        /// <summary>
        /// Sends the frame if it differs from what the strip already shows, or to keep
        /// realtime mode alive. A null frame hands the strip back to WLED.
        /// </summary>
        private void Send(WledDeviceSettings device, byte[] frame, int ledCount, int now)
        {
            StripState state;
            if (!_strips.TryGetValue(device, out state))
            {
                state = new StripState();
                _strips[device] = state;
            }

            if (frame == null)
            {
                if (state.Live)
                {
                    _sender.Release(device);
                    state.Live = false;
                    state.LastFrame = null;
                    LogStrip(device, "handed back to WLED");
                }
                return;
            }

            int sinceLastSend = now - state.LastSendTick;
            bool changed = !state.Live || !SameBytes(frame, state.LastFrame);
            bool maySendChange = !state.Live || sinceLastSend >= MinSendIntervalMs;
            if ((changed && maySendChange) || sinceLastSend >= KeepAliveMs)
            {
                bool sent = _sender.SendFrame(device, frame, ledCount, RealtimeTimeoutSeconds);
                if (!state.Live) LogStrip(device, "taken, " + ledCount + " LEDs");
                if (sent == state.SendFailing) LogStrip(device, sent ? "sending works again" : "the frame could not be sent");
                state.SendFailing = !sent;
                state.Live = true;
                state.LastFrame = frame;
                state.LastSendTick = now;
            }
        }

        /// <summary>Releases and forgets strips that were removed or switched off while lit.</summary>
        private void ReleaseStripsNotIn(HashSet<WledDeviceSettings> handled)
        {
            List<WledDeviceSettings> gone = new List<WledDeviceSettings>();
            foreach (KeyValuePair<WledDeviceSettings, StripState> entry in _strips)
            {
                if (handled.Contains(entry.Key)) continue;
                if (entry.Value.Live) _sender.Release(entry.Key);
                gone.Add(entry.Key);
            }
            foreach (WledDeviceSettings device in gone) _strips.Remove(device);
        }

        private static bool SameBytes(byte[] x, byte[] y)
        {
            if (x == null || y == null || x.Length != y.Length) return false;
            for (int i = 0; i < x.Length; i++)
            {
                if (x[i] != y[i]) return false;
            }
            return true;
        }

        // The settings screen adds and removes devices and segments while we draw, so
        // work from a copy of each list taken under the lock.

        private WledDeviceSettings[] DevicesSnapshot()
        {
            lock (_settingsLock)
            {
                return _settings.Devices.ToArray();
            }
        }

        private SegmentSettings[] SegmentsSnapshot(WledDeviceSettings device)
        {
            lock (_settingsLock)
            {
                return device.Segments != null ? device.Segments.ToArray() : new SegmentSettings[0];
            }
        }
    }
}

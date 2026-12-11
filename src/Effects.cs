// All drawing lives here.
//
// Every method fills a "picture": a byte array with 3 bytes (red, green, blue) per LED
// of one segment, where index 0 is the segment's first LED in drawing order. Nothing
// here knows about strips, devices, the network or SimHub, and nothing keeps state:
// the same inputs always give the same picture. That is what keeps several strips in
// step with each other, and what makes this code easy to test (tests/EffectsTests.cs).
//
// The Renderer decides which of these to call for a segment, and Place() at the
// bottom copies a finished picture onto the strip.

using System;

namespace WledForSimHub
{
    public static class Effects
    {
        // ------------------------------------------------------------------ Effects: a look that fills a whole segment or area

        /// <summary>Chase moves this many LEDs per tempo interval.</summary>
        private const int ChaseStepsPerInterval = 8;

        private static int ChaseStepMs(int intervalMs)
        {
            return Math.Max(20, intervalMs / ChaseStepsPerInterval);
        }

        /// <summary>Size of the lit/dark blocks used by chase and checkered on a strip of this length.</summary>
        private static int BlockSize(int count)
        {
            return Numbers.Clamp(count / 6, 1, 8);
        }

        /// <param name="frame">count * 3 bytes, filled with RGB per LED.</param>
        /// <param name="a">Main colour, 3 bytes.</param>
        /// <param name="b">Second colour, 3 bytes.</param>
        public static void Render(FlagEffect effect, int elapsedMs, int intervalMs, int count, byte[] a, byte[] b, byte[] frame)
        {
            int phase = (elapsedMs / intervalMs) & 1;
            switch (effect)
            {
                case FlagEffect.Flash:
                    Fill(frame, 0, count, phase == 0 ? a : b);
                    break;

                case FlagEffect.Pulse:
                {
                    // Smooth fade a -> b -> a, one full cycle every two intervals, starting on a.
                    int period = intervalMs * 2;
                    double x = (elapsedMs % period) / (double)period;
                    double w = 0.5 + 0.5 * Math.Cos(2 * Math.PI * x);
                    Fill(frame, 0, count, Mix(b, a, w));
                    break;
                }

                case FlagEffect.Chase:
                {
                    // Blocks of a on a background of b, travelling along the strip.
                    int block = BlockSize(count);
                    int span = block * 2;
                    int shift = (elapsedMs / ChaseStepMs(intervalMs)) % span;
                    for (int i = 0; i < count; i++)
                    {
                        int pos = ((i - shift) % span + span) % span;
                        Put(frame, i, pos < block ? a : b);
                    }
                    break;
                }

                case FlagEffect.Alternate:
                {
                    // Two halves that swap colours every interval.
                    int half = (count + 1) / 2;
                    Fill(frame, 0, half, phase == 0 ? a : b);
                    Fill(frame, half, count - half, phase == 0 ? b : a);
                    break;
                }

                case FlagEffect.Checkered:
                {
                    // Blocks alternate a/b and swap every interval.
                    int block = BlockSize(count);
                    for (int i = 0; i < count; i++)
                    {
                        Put(frame, i, (((i / block) + phase) & 1) == 0 ? a : b);
                    }
                    break;
                }

                case FlagEffect.Strobe:
                {
                    // Like an emergency vehicle: the first half flashes twice in a, then the
                    // second half flashes twice in b, each within one interval. Dark in between.
                    int half = (count + 1) / 2;
                    bool lit = ((elapsedMs % intervalMs) * 4 / intervalMs) % 2 == 0;
                    Array.Clear(frame, 0, count * 3);
                    if (lit && phase == 0) Fill(frame, 0, half, a);
                    if (lit && phase == 1) Fill(frame, half, count - half, b);
                    break;
                }

                default:
                    Fill(frame, 0, count, a);
                    break;
            }
        }

        // ------------------------------------------------------------------ Features that draw a picture of their own

        /// <summary>
        /// Race start lights: the segment is divided into one block per light, and the
        /// first <paramref name="lit"/> blocks are on. Blocks are separated by a dark LED
        /// when there is room for one.
        /// </summary>
        public static void RenderStartLights(int lit, int total, byte[] color, int count, byte[] frame)
        {
            Array.Clear(frame, 0, count * 3);
            if (total <= 0) return;
            for (int light = 0; light < Math.Min(lit, total); light++) FillBlock(light, total, color, count, frame);
        }

        /// <summary>
        /// Sector colours: one block per sector, lit in the colour of how that sector went.
        /// </summary>
        public static void RenderSectors(SectorSettings sectors, SectorResult[] results, int count, byte[] frame)
        {
            Array.Clear(frame, 0, count * 3);
            for (int sector = 0; sector < results.Length; sector++)
            {
                string color = results[sector] == SectorResult.Best ? sectors.BestColor
                    : results[sector] == SectorResult.Faster ? sectors.FasterColor
                    : results[sector] == SectorResult.Slower ? sectors.SlowerColor : null;
                if (color != null) FillBlock(sector, results.Length, Parse(color), count, frame);
            }
        }

        /// <summary>
        /// Lights one of <paramref name="total"/> equal blocks of the segment. Blocks are
        /// separated by a dark LED when there is room for one.
        /// </summary>
        private static void FillBlock(int index, int total, byte[] color, int count, byte[] frame)
        {
            int from = index * count / total;
            int to = (index + 1) * count / total;
            // Leave the last LED of a block dark as a gap, except on the last block.
            if (to - from >= 3 && index < total - 1) to--;
            Fill(frame, from, to - from, color);
        }

        /// <summary>
        /// Pedal bars: throttle grows from the middle towards the end of the segment,
        /// brake from the middle towards the start.
        /// </summary>
        /// <param name="throttle">0 to 1.</param>
        /// <param name="brake">0 to 1.</param>
        public static void RenderPedals(PedalSettings pedals, double throttle, double brake, int count, byte[] frame)
        {
            BarsFromMiddle(throttle, Parse(pedals.ThrottleColor), brake, Parse(pedals.BrakeColor), Parse(pedals.CenterColor), count, frame);
        }

        /// <summary>
        /// G-force ball: a dot in the middle of the segment that moves towards one end
        /// as the sideways G-force grows, reaching it at the full-scale value.
        /// </summary>
        public static void RenderBall(BallSettings ball, double lateralG, int count, byte[] frame)
        {
            Array.Clear(frame, 0, count * 3);
            int size = Numbers.Clamp(ball.SizeLeds, 1, count);
            double full = Math.Max(0.1, ball.FullScaleTenths / 10.0);
            double offset = Numbers.Clamp(lateralG / full, -1, 1);
            int start = (int)Math.Round((count - size) / 2.0 * (1 + offset));
            Fill(frame, Numbers.Clamp(start, 0, count - size), size, Parse(ball.Color));
        }

        /// <summary>Speed glow: the whole segment in a colour between slow and fast.</summary>
        public static void RenderSpeed(SpeedSettings speed, double speedKmh, int count, byte[] frame)
        {
            double fraction = Numbers.Clamp01(speedKmh / Math.Max(1, speed.TopSpeedKmh));
            Fill(frame, 0, count, Mix(Parse(speed.SlowColor), Parse(speed.FastColor), fraction));
        }

        private const int ShiftFlashMs = 90;

        /// <summary>
        /// Rev lights: a bar that grows with RPM and flashes when it is time to shift.
        /// </summary>
        /// <param name="ratio">Current RPM divided by the redline RPM.</param>
        /// <param name="nowMs">Any steadily increasing clock, drives the shift flash.</param>
        public static void RenderRev(RevLightSettings rev, double ratio, int nowMs, int count, byte[] frame)
        {
            double start = rev.StartPercent / 100.0;
            double shift = ShiftRatio(rev);

            if (ShiftDue(rev, ratio))
            {
                if (((nowMs / ShiftFlashMs) & 1) == 0) Fill(frame, 0, count, Parse(rev.ShiftColor));
                else Array.Clear(frame, 0, count * 3);
                return;
            }

            Array.Clear(frame, 0, count * 3);
            double fraction = Numbers.Clamp01((ratio - start) / (shift - start));
            // Mirrored bars grow from both ends, so each side has half the LEDs.
            int steps = rev.Mirrored ? (count + 1) / 2 : count;
            int lit = (int)Math.Round(fraction * steps);
            byte[] low = Parse(rev.ColorLow), mid = Parse(rev.ColorMid), high = Parse(rev.ColorHigh);
            for (int j = 0; j < lit; j++)
            {
                double position = (j + 0.5) / steps;
                byte[] color = position < 0.5 ? low : (position < 0.8 ? mid : high);
                Put(frame, j, color);
                if (rev.Mirrored) Put(frame, count - 1 - j, color);
            }
        }

        /// <summary>RPM over redline at which the bar is full: always above its start.</summary>
        private static double ShiftRatio(RevLightSettings rev)
        {
            return Math.Max(rev.StartPercent / 100.0 + 0.01, rev.ShiftPercent / 100.0);
        }

        /// <summary>It is time to shift, and the shift flash is switched on.</summary>
        public static bool ShiftDue(RevLightSettings rev, double ratio)
        {
            return rev.ShiftFlash && ratio >= ShiftRatio(rev);
        }

        /// <summary>
        /// Car tracker: the segment is the lap unrolled, with one dot per car.
        /// </summary>
        public static void RenderTracker(TrackerSettings tracker, TrackSnapshot snapshot, int count, byte[] frame)
        {
            Array.Clear(frame, 0, count * 3);
            // Centred: the player stays in the middle and the lap slides past.
            double offset = tracker.Centered ? 0.5 - snapshot.Player : tracker.StartFinishPercent / 100.0;

            if (tracker.ShowStartFinish) Put(frame, TrackIndex(0, offset, count), Parse(tracker.StartFinishColor));

            if (tracker.ShowOpponents && snapshot.Cars != null)
            {
                bool[] visible = VisibleCars(tracker, snapshot);
                byte[] behind = Parse(tracker.BehindColor), ahead = Parse(tracker.AheadColor);
                byte[] lapping = Parse(tracker.LappingColor), backmarker = Parse(tracker.BackmarkerColor);
                byte[] otherClass = Parse(tracker.OtherClassColor);
                // Least important first, so the car that matters most wins a shared LED:
                // other classes, backmarkers, cars behind, cars ahead, cars lapping you.
                for (int pass = 0; pass < 5; pass++)
                {
                    for (int i = 0; i < snapshot.Cars.Length; i++)
                    {
                        if (!visible[i]) continue;
                        bool isAhead = snapshot.Ahead[i];
                        bool isOtherClass = tracker.MarkOtherClasses && snapshot.OtherClass != null && snapshot.OtherClass[i];
                        bool isOtherLap = tracker.MarkLapped && snapshot.OtherLap != null && snapshot.OtherLap[i];
                        int kind = isOtherClass ? 0 : (isOtherLap ? (isAhead ? 4 : 1) : (isAhead ? 3 : 2));
                        if (kind != pass) continue;
                        byte[] color = kind == 0 ? otherClass : (kind == 1 ? backmarker : (kind == 2 ? behind : (kind == 3 ? ahead : lapping)));
                        Put(frame, TrackIndex(snapshot.Cars[i], offset, count), color);
                    }
                }
            }

            // The player goes on top of everything, a few LEDs wide so it stands out.
            byte[] player = Parse(tracker.PlayerColor);
            int size = Numbers.Clamp(tracker.PlayerSize, 1, count);
            int first = TrackIndex(snapshot.Player, offset, count) - (size - 1) / 2;
            for (int k = 0; k < size; k++)
            {
                Put(frame, ((first + k) % count + count) % count, player);
            }
        }

        /// <summary>
        /// Applies the tracker's filters: pit cars, the time gap limit, and the nearest
        /// N cars ahead and behind. Ahead and behind here mean on the road (the shorter
        /// way round the lap), which is what matters for who you will meet next.
        /// </summary>
        public static bool[] VisibleCars(TrackerSettings tracker, TrackSnapshot snapshot)
        {
            int n = snapshot.Cars.Length;
            bool[] visible = new bool[n];
            // Distance round the lap to each car: positive = ahead on the road, up to half a lap.
            double[] distance = new double[n];
            for (int i = 0; i < n; i++)
            {
                double d = snapshot.Cars[i] - snapshot.Player;
                d -= Math.Floor(d);
                distance[i] = d < 0.5 ? d : d - 1;

                visible[i] = true;
                if (tracker.HidePitCars && snapshot.InPit != null && snapshot.InPit[i]) visible[i] = false;
                if (tracker.MaxGapSeconds > 0 && snapshot.GapSeconds != null)
                {
                    double gap = snapshot.GapSeconds[i];
                    // Unknown gaps are shown: better an extra dot than a missing car.
                    if (!double.IsNaN(gap) && Math.Abs(gap) > tracker.MaxGapSeconds) visible[i] = false;
                }
            }
            KeepNearest(visible, distance, tracker.MaxCarsAhead, true);
            KeepNearest(visible, distance, tracker.MaxCarsBehind, false);
            return visible;
        }

        private static void KeepNearest(bool[] visible, double[] distance, int limit, bool ahead)
        {
            if (limit <= 0) return;
            System.Collections.Generic.List<int> side = new System.Collections.Generic.List<int>();
            for (int i = 0; i < visible.Length; i++)
            {
                if (visible[i] && (distance[i] >= 0) == ahead) side.Add(i);
            }
            side.Sort(delegate(int x, int y) { return Math.Abs(distance[x]).CompareTo(Math.Abs(distance[y])); });
            for (int k = limit; k < side.Count; k++) visible[side[k]] = false;
        }

        private static int TrackIndex(double position, double offset, int count)
        {
            double p = position + offset;
            p -= Math.Floor(p);
            int index = (int)(p * count);
            return index >= count ? count - 1 : (index < 0 ? 0 : index);
        }

        /// <summary>
        /// Delta to best lap: a marker in the middle, with a bar growing towards the end
        /// of the segment while gaining time and towards the start while losing it.
        /// </summary>
        /// <param name="deltaSeconds">Negative = faster than the reference lap.</param>
        public static void RenderDelta(DeltaSettings delta, double deltaSeconds, int count, byte[] frame)
        {
            double full = Math.Max(0.1, delta.FullScaleTenths / 10.0);
            double fraction = Math.Abs(deltaSeconds) / full;
            BarsFromMiddle(deltaSeconds < 0 ? fraction : 0, Parse(delta.GainColor),
                deltaSeconds > 0 ? fraction : 0, Parse(delta.LossColor), Parse(delta.CenterColor), count, frame);
        }

        /// <summary>
        /// Gap bars: you are the marker in the middle. The bar towards the end of the
        /// segment is the car ahead, the bar towards the start is the car behind; each
        /// is empty at the full-scale gap and fills its half of the segment as the gap
        /// closes to zero.
        /// </summary>
        /// <param name="aheadSeconds">Gap to the car ahead, negative or NaN when there is none.</param>
        /// <param name="behindSeconds">Gap to the car behind, negative or NaN when there is none.</param>
        public static void RenderGap(GapSettings gap, double aheadSeconds, double behindSeconds, int count, byte[] frame)
        {
            double full = Math.Max(0.1, gap.FullScaleTenths / 10.0);
            BarsFromMiddle(Closeness(aheadSeconds, full), Parse(gap.AheadColor),
                Closeness(behindSeconds, full), Parse(gap.BehindColor), Parse(gap.CenterColor), count, frame);
        }

        /// <summary>How close a car is: 0 at the full-scale gap or when there is no car, 1 at no gap.</summary>
        private static double Closeness(double seconds, double full)
        {
            if (!Numbers.IsFinite(seconds) || seconds < 0) return 0;
            return Numbers.Clamp01(1 - seconds / full);
        }

        /// <summary>
        /// Two bars growing from a marker in the middle of the segment, one towards its
        /// end and one towards its start. Each fraction is 0 (empty) to 1 (its whole half).
        /// </summary>
        private static void BarsFromMiddle(double towardsEnd, byte[] endColor, double towardsStart, byte[] startColor,
            byte[] centreColor, int count, byte[] frame)
        {
            Array.Clear(frame, 0, count * 3);
            int centre = count / 2;
            int endLit = (int)Math.Round(Numbers.Clamp01(towardsEnd) * (count - 1 - centre));
            for (int k = 1; k <= endLit; k++) Put(frame, centre + k, endColor);
            int startLit = (int)Math.Round(Numbers.Clamp01(towardsStart) * centre);
            for (int k = 1; k <= startLit; k++) Put(frame, centre - k, startColor);
            Put(frame, centre, centreColor);
        }

        // ------------------------------------------------------------------ Overlays: an effect over part of a picture that is already drawn

        /// <summary>
        /// Draws an ABS / TC effect over its area of an already drawn frame, leaving the
        /// rest of the frame (rev lights, or darkness) as it is.
        /// </summary>
        public static void Overlay(AssistSettings assist, int sizePercent, int elapsedMs, int intervalMs, int count, byte[] frame)
        {
            byte[] a = Parse(assist.Color);
            byte[] b = Parse(assist.Color2);
            int size = Numbers.Clamp((int)Math.Round(count * sizePercent / 100.0), 1, count);
            switch (assist.Area)
            {
                case AssistArea.Full:
                    OverlayRange(assist.Effect, elapsedMs, intervalMs, 0, count, a, b, frame);
                    break;
                case AssistArea.End:
                    OverlayRange(assist.Effect, elapsedMs, intervalMs, count - size, size, a, b, frame);
                    break;
                case AssistArea.BothEnds:
                    size = Math.Min(size, Math.Max(1, count / 2));
                    OverlayRange(assist.Effect, elapsedMs, intervalMs, 0, size, a, b, frame);
                    OverlayRange(assist.Effect, elapsedMs, intervalMs, count - size, size, a, b, frame);
                    break;
                default:
                    OverlayRange(assist.Effect, elapsedMs, intervalMs, 0, size, a, b, frame);
                    break;
            }
        }

        private static void OverlayRange(FlagEffect effect, int elapsedMs, int intervalMs, int start, int length, byte[] a, byte[] b, byte[] frame)
        {
            byte[] part = new byte[length * 3];
            Render(effect, elapsedMs, intervalMs, length, a, b, part);
            Buffer.BlockCopy(part, 0, frame, start * 3, length * 3);
        }

        /// <summary>
        /// Spotter size for a car at the given distance: the full size at "near" or
        /// closer, shrinking to a fifth of it at "far" or further. A distance that is
        /// not a usable number gives the full size, so a game that reports no distance
        /// behaves like the fixed-size spotter.
        /// </summary>
        public static int SpotterSize(int fullPercent, double distance, int near, int far)
        {
            if (!Numbers.IsFinite(distance)) return fullPercent;
            double d = Math.Abs(distance);
            double closeness = far <= near ? 1 : (far - d) / (far - near);
            closeness = Numbers.Clamp01(closeness);
            return Math.Max(1, (int)Math.Round(fullPercent * (0.2 + 0.8 * closeness)));
        }

        // ------------------------------------------------------------------ Putting a segment on its strip, and small helpers

        /// <summary>
        /// Copies a segment's logical frame (index 0 = the segment's first LED in drawing
        /// order) into the frame for the whole strip, applying direction and brightness.
        /// </summary>
        /// <param name="scale">Brightness in ten-thousandths (10000 = full).</param>
        public static void Place(byte[] logical, int start, int length, bool reverse, int scale, byte[] strip)
        {
            for (int i = 0; i < length; i++)
            {
                int target = (start + (reverse ? length - 1 - i : i)) * 3;
                strip[target] = (byte)(logical[i * 3] * scale / 10000);
                strip[target + 1] = (byte)(logical[i * 3 + 1] * scale / 10000);
                strip[target + 2] = (byte)(logical[i * 3 + 2] * scale / 10000);
            }
        }

        public static byte[] Parse(string hex)
        {
            byte[] c = new byte[3];
            if (!WledSettings.TryParseColor(hex, out c[0], out c[1], out c[2]))
            {
                c[0] = c[1] = c[2] = 255;
            }
            return c;
        }

        /// <summary>A colour between two: <paramref name="from"/> at 0, <paramref name="to"/> at 1.</summary>
        public static byte[] Mix(byte[] from, byte[] to, double fraction)
        {
            return new[]
            {
                (byte)Math.Round(from[0] + (to[0] - from[0]) * fraction),
                (byte)Math.Round(from[1] + (to[1] - from[1]) * fraction),
                (byte)Math.Round(from[2] + (to[2] - from[2]) * fraction)
            };
        }

        private static void Fill(byte[] frame, int start, int count, byte[] color)
        {
            for (int i = start; i < start + count; i++) Put(frame, i, color);
        }

        private static void Put(byte[] frame, int index, byte[] color)
        {
            frame[index * 3] = color[0];
            frame[index * 3 + 1] = color[1];
            frame[index * 3 + 2] = color[2];
        }
    }
}

// The only file that reads SimHub's telemetry types (GameReaderCommon).
//
// It runs on SimHub's data thread, on the critical path: SimHub waits for it before
// passing the frame to the next plugin. So it only copies values, does no network or
// drawing work, and reads the expensive parts (the list of opponents) only when a
// segment is actually showing something that needs them.

using System;
using System.Collections.Generic;
using GameReaderCommon;

namespace WledForSimHub
{
    public static class TelemetryReader
    {
        /// <param name="wantTrack">Some segment shows the car tracker.</param>
        /// <param name="wantGaps">Some segment shows the gap bars.</param>
        public static Telemetry Read(ref GameData data, WledSettings settings, bool wantTrack, bool wantGaps)
        {
            Telemetry t = new Telemetry();
            t.Tick = Environment.TickCount;
            t.GameName = data.GameName ?? "";

            StatusDataBase d = data.NewData;
            if (!data.GameRunning || d == null) return t;

            t.GameRunning = true;
            t.Car = (string.IsNullOrEmpty(d.CarModel) ? d.CarId : d.CarModel) ?? "";
            t.FlagMask = ReadFlags(d);
            t.FuelLow = IsFuelLow(d, settings.FuelWarningLaps);

            // A paused game keeps reporting its last values. Showing a frozen shift
            // flash or ABS burst for the whole pause would be wrong, so stop here.
            if (data.GamePaused) return t;

            t.PitLimiter = d.PitLimiterOn != 0;
            t.Abs = d.ABSActive != 0;
            t.Tc = d.TCActive != 0;
            t.DrsAvailable = d.DRSAvailable != 0;
            t.DrsOpen = d.DRSEnabled != 0;
            t.PushToPass = d.PushToPassActive.HasValue && d.PushToPassActive.Value;

            t.SpotterLeft = d.SpotterCarLeft != 0;
            t.SpotterRight = d.SpotterCarRight != 0;
            t.SpotterLeftDistance = Numbers.FiniteOr(d.SpotterCarLeftDistance, 0);
            t.SpotterRightDistance = Numbers.FiniteOr(d.SpotterCarRightDistance, 0);

            t.GForce = ReadGForce(d);
            ReadStartLights(d, t);

            ReadRevs(d, t);
            ReadDelta(d, settings.Delta.UseAllTimeBest, t);
            if (wantGaps) ReadGaps(d, t);
            if (wantTrack) t.Track = ReadTrack(d);
            return t;
        }

        private static int ReadFlags(StatusDataBase d)
        {
            int mask = 0;
            if (d.Flag_Green != 0) mask |= 1 << (int)TrackFlag.Green;
            if (d.Flag_Yellow != 0) mask |= 1 << (int)TrackFlag.Yellow;
            if (d.Flag_Blue != 0) mask |= 1 << (int)TrackFlag.Blue;
            if (d.Flag_White != 0) mask |= 1 << (int)TrackFlag.White;
            if (d.Flag_Orange != 0) mask |= 1 << (int)TrackFlag.Orange;
            if (d.Flag_Black != 0) mask |= 1 << (int)TrackFlag.Black;
            if (d.Flag_Checkered != 0) mask |= 1 << (int)TrackFlag.Checkered;
            return mask;
        }

        /// <param name="warningLaps">The plugin's limit in laps, or 0 to follow SimHub's own per-car fuel alert.</param>
        private static bool IsFuelLow(StatusDataBase d, int warningLaps)
        {
            if (warningLaps <= 0) return d.CarSettings_FuelAlertActive != 0;
            // Zero or missing means the game gives no estimate yet, not an empty tank.
            double? remaining = d.EstimatedFuelRemaingLaps;
            return remaining.HasValue && remaining.Value > 0 && remaining.Value <= warningLaps;
        }

        /// <summary>More than this is not a start gantry; it guards against a nonsense count.</summary>
        private const int MaxStartLights = 20;

        private static void ReadStartLights(StatusDataBase d, Telemetry t)
        {
            int total = d.StartLightsTotal > 0 ? Math.Min(d.StartLightsTotal, MaxStartLights) : Telemetry.DefaultStartLights;
            switch (d.StartLightsState)
            {
                case StartLightsState.Building:
                    t.StartPhase = StartPhase.Lights;
                    t.StartTotal = total;
                    t.StartLit = Numbers.Clamp(d.StartLightsPosition, 0, total);
                    break;
                case StartLightsState.Set:
                    t.StartPhase = StartPhase.Lights;
                    t.StartTotal = total;
                    t.StartLit = total;
                    break;
                case StartLightsState.Go:
                    t.StartPhase = StartPhase.Go;
                    break;
                // Inactive, Ready and Unavailable: nothing to show.
            }
        }

        private const double MetresPerSecondSquaredPerG = 9.80665;

        /// <summary>
        /// The G-force along the ground: forwards/backwards and sideways together. The
        /// vertical part is left out on purpose, because kerbs and bumps spike it.
        /// </summary>
        private static double ReadGForce(StatusDataBase d)
        {
            // Games that report accelerations give them in m/s2.
            double? surge = d.AccelerationSurge, sway = d.AccelerationSway;
            if (surge.HasValue && sway.HasValue)
            {
                double g = Math.Sqrt(surge.Value * surge.Value + sway.Value * sway.Value) / MetresPerSecondSquaredPerG;
                if (g > 0 && Numbers.IsFinite(g)) return g;
            }
            // Otherwise SimHub's own figure, which it works out from the change in speed.
            return Math.Abs(Numbers.FiniteOr(d.GlobalAccelerationG, 0));
        }

        private static void ReadRevs(StatusDataBase d, Telemetry t)
        {
            // Redline: SimHub's per-gear value when the car has one, then its per-car
            // setting, then whatever the game reports as maximum.
            double redline = d.CarSettings_CurrentGearRedLineRPM;
            if (redline <= 0) redline = d.CarSettings_RedLineRPM;
            if (redline <= 0) redline = d.CarSettings_MaxRPM;
            if (redline <= 0) redline = d.MaxRpm;

            double rpm = d.Rpms;
            if (rpm > 0 && redline > 0)
            {
                t.RevValid = true;
                t.RevRatio = Math.Min(2.0, rpm / redline);
            }
        }

        /// <summary>A delta beyond this is not a lap comparison any more.</summary>
        private const double MaxDeltaSeconds = 600;

        private static void ReadDelta(StatusDataBase d, bool againstAllTimeBest, Telemetry t)
        {
            double? delta = againstAllTimeBest ? d.DeltaToAllTimeBest : d.DeltaToSessionBest;
            if (!Numbers.IsFinite(delta)) return;
            t.DeltaValid = true;
            t.DeltaSeconds = Numbers.Clamp(delta.Value, -MaxDeltaSeconds, MaxDeltaSeconds);
        }

        /// <summary>A gap beyond this is shown as this: an hour is as good as "far away".</summary>
        private const double MaxGapSeconds = 3600;

        /// <summary>The cars one place ahead of and behind the player in the standings.</summary>
        private static void ReadGaps(StatusDataBase d, Telemetry t)
        {
            try
            {
                List<Opponent> opponents = d.Opponents;
                if (opponents == null) return;
                int playerPosition = PlayerPosition(d, opponents);
                if (playerPosition <= 0) return;

                foreach (Opponent o in opponents)
                {
                    if (o == null || o.IsPlayer) continue;
                    bool isAhead = o.Position == playerPosition - 1;
                    bool isBehind = o.Position == playerPosition + 1;
                    if (!isAhead && !isBehind) continue;

                    // The gap in the standings when the game gives it, otherwise the gap on the road.
                    double? gap = o.GaptoPlayer.HasValue ? o.GaptoPlayer : o.RelativeGapToPlayer;
                    if (!Numbers.IsFinite(gap)) continue;
                    double seconds = Math.Min(MaxGapSeconds, Math.Abs(gap.Value));
                    if (isAhead) t.GapAheadSeconds = seconds; else t.GapBehindSeconds = seconds;
                }
                t.GapsValid = true;
            }
            catch (Exception)
            {
                // A game plugin that fills the opponent list oddly must not take SimHub down.
                t.GapsValid = false;
            }
        }

        /// <summary>Position and class of every connected car, for the car tracker.</summary>
        private static TrackSnapshot ReadTrack(StatusDataBase d)
        {
            try
            {
                List<Opponent> opponents = d.Opponents;
                int n = opponents != null ? opponents.Count : 0;
                int playerPosition = n > 0 ? PlayerPosition(d, opponents) : d.Position;
                string playerClass = PlayerClass(d, opponents);

                // Sized for every opponent, trimmed below to the ones that are usable.
                double[] cars = new double[n];
                bool[] ahead = new bool[n];
                bool[] inPit = new bool[n];
                double[] gaps = new double[n];
                bool[] otherLap = new bool[n];
                bool[] otherClass = new bool[n];
                int used = 0;
                for (int i = 0; i < n; i++)
                {
                    Opponent o = opponents[i];
                    if (o == null || o.IsPlayer) continue;
                    if (!o.IsConnected || !o.TrackPositionPercent.HasValue) continue;

                    cars[used] = LapFraction(o.TrackPositionPercent.Value);
                    ahead[used] = o.Position > 0 && playerPosition > 0 && o.Position < playerPosition;
                    inPit[used] = o.IsCarInPitLane || o.IsCarInPit;
                    otherLap[used] = o.LapsToPlayer.HasValue && o.LapsToPlayer.Value != 0;
                    // Only when both classes are known: games without classes leave them empty.
                    otherClass[used] = !string.IsNullOrEmpty(playerClass) && !string.IsNullOrEmpty(o.CarClass)
                        && !string.Equals(playerClass, o.CarClass, StringComparison.OrdinalIgnoreCase);
                    // Gap on the road when the game gives it, otherwise the gap in the standings.
                    gaps[used] = o.RelativeGapToPlayer.HasValue ? o.RelativeGapToPlayer.Value
                        : (o.GaptoPlayer.HasValue ? o.GaptoPlayer.Value : double.NaN);
                    used++;
                }

                TrackSnapshot snapshot = new TrackSnapshot();
                snapshot.Player = LapFraction(d.TrackPositionPercent);
                snapshot.Cars = Trim(cars, used);
                snapshot.Ahead = Trim(ahead, used);
                snapshot.InPit = Trim(inPit, used);
                snapshot.GapSeconds = Trim(gaps, used);
                snapshot.OtherLap = Trim(otherLap, used);
                snapshot.OtherClass = Trim(otherClass, used);
                return snapshot;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>The player's place in the standings, 0 when unknown.</summary>
        private static int PlayerPosition(StatusDataBase d, List<Opponent> opponents)
        {
            if (d.Position > 0) return d.Position;
            foreach (Opponent o in opponents)
            {
                if (o != null && o.IsPlayer) return o.Position;
            }
            return 0;
        }

        private static string PlayerClass(StatusDataBase d, List<Opponent> opponents)
        {
            if (!string.IsNullOrEmpty(d.CarClass) || opponents == null) return d.CarClass;
            foreach (Opponent o in opponents)
            {
                if (o != null && o.IsPlayer) return o.CarClass;
            }
            return null;
        }

        private static T[] Trim<T>(T[] values, int length)
        {
            T[] trimmed = new T[length];
            Array.Copy(values, trimmed, length);
            return trimmed;
        }

        /// <summary>Lap position as 0 to 1, whatever scale the game used.</summary>
        private static double LapFraction(double value)
        {
            if (!Numbers.IsFinite(value)) return 0;
            if (value > 1.5) value /= 100;
            return value - Math.Floor(value);
        }
    }
}

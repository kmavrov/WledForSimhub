// TelemetryReader against SimHub's real telemetry types (GameReaderCommon.dll).
//
// SimHub's types can only be filled in by SimHub itself: their setters are not public
// and the frame class is abstract. So this test makes a frame class of its own and
// sets values through reflection. It shows that the reader picks the right fields and
// copes with missing data; it cannot show what a particular game actually reports.

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using GameReaderCommon;
using WledForSimHub;

namespace WledForSimHub.Tests
{
    public static class TelemetryReaderTests
    {
        /// <summary>A telemetry frame of our own; SimHub only ships abstract or game-specific ones.</summary>
        private sealed class FakeFrame : StatusDataBase
        {
            public override object GetRawDataObject()
            {
                return null;
            }
        }

        public static void Run()
        {
            Check.Group("Telemetry reader (against SimHub's own data types)");
            WledSettings settings = new WledSettings();
            settings.Normalize();

            GameData data = (GameData)FormatterServices.GetUninitializedObject(typeof(GameData));
            SetOnData(ref data, "GameName", "TestGame");
            Telemetry t = TelemetryReader.Read(ref data, settings, true, true);
            Check.That("no game running: nothing active, but the game's name is known",
                !t.GameRunning && t.GameName == "TestGame" && t.FlagMask == 0 && t.Track == null);

            // Third of four cars, a quarter of the way round, with a car alongside on the left.
            StatusDataBase frame = (StatusDataBase)FormatterServices.GetUninitializedObject(typeof(FakeFrame));
            Set(frame, "Flag_Yellow", 1);
            Set(frame, "Flag_Blue", 1);
            Set(frame, "PitLimiterOn", 1);
            Set(frame, "ABSActive", 1);
            Set(frame, "TCActive", 0);
            Set(frame, "DRSAvailable", 1);
            Set(frame, "Rpms", 7000.0);
            Set(frame, "MaxRpm", 8000.0);
            Set(frame, "CarModel", "Porsche 992 GT3 R");
            Set(frame, "CarClass", "GT3");
            Set(frame, "SpotterCarLeft", 1);
            Set(frame, "SpotterCarLeftDistance", 2.5);
            Set(frame, "Position", 3);
            Set(frame, "TrackPositionPercent", 0.25);
            List<Opponent> cars = new List<Opponent>();
            cars.Add(Car(2, 0.30, -1.2, "GT3"));
            cars.Add(Car(4, 0.20, 0.8, "GT3"));
            cars.Add(Car(1, 0.90, -30, "LMP2"));
            cars.Add(null);
            Opponent player = Car(3, 0.25, 0, "GT3");
            player.IsPlayer = true;
            cars.Add(player);
            Set(frame, "Opponents", cars);
            SetOnData(ref data, "GameRunning", true);
            data.NewData = frame;

            t = TelemetryReader.Read(ref data, settings, true, true);
            Check.That("flags", t.GameRunning && t.HasFlag(TrackFlag.Yellow) && t.HasFlag(TrackFlag.Blue) && !t.HasFlag(TrackFlag.Green));
            Check.That("car name", t.Car == "Porsche 992 GT3 R");
            Check.That("pit limiter, ABS and DRS available; not TC, open DRS or push-to-pass",
                t.PitLimiter && t.Abs && t.DrsAvailable && !t.Tc && !t.DrsOpen && !t.PushToPass);
            Check.That("spotter: left, with its distance", t.SpotterLeft && !t.SpotterRight && t.SpotterLeftDistance == 2.5);
            Check.That("rev ratio from RPM and the game's maximum", t.RevValid && Near(t.RevRatio, 0.875));
            Check.That("gaps to the cars one place ahead and behind", t.GapsValid && Near(t.GapAheadSeconds, 1.2) && Near(t.GapBehindSeconds, 0.8));
            Check.That("track: three other cars, the player and the empty entry left out", t.Track != null && t.Track.Cars.Length == 3 && Near(t.Track.Player, 0.25));
            Check.That("track: who is ahead in the standings", t.Track.Ahead[0] && !t.Track.Ahead[1] && t.Track.Ahead[2]);
            Check.That("track: the car of another class is marked", !t.Track.OtherClass[0] && t.Track.OtherClass[2]);
            Check.That("no delta without a reference lap", !t.DeltaValid);
            Check.That("no accelerations from the game: no G-force", t.GForce == 0);
            Check.That("no start in progress", t.StartPhase == StartPhase.None);

            Set(frame, "StartLightsState", StartLightsState.Building);
            Set(frame, "StartLightsPosition", 3);
            Set(frame, "StartLightsTotal", 6);
            t = TelemetryReader.Read(ref data, settings, false, false);
            Check.That("start lights coming on: three of six", t.StartPhase == StartPhase.Lights && t.StartLit == 3 && t.StartTotal == 6);
            Set(frame, "StartLightsState", StartLightsState.Set);
            Set(frame, "StartLightsTotal", 0);
            t = TelemetryReader.Read(ref data, settings, false, false);
            Check.That("all on, and five assumed when the game gives no count", t.StartPhase == StartPhase.Lights && t.StartLit == 5 && t.StartTotal == 5);
            Set(frame, "StartLightsState", StartLightsState.Go);
            t = TelemetryReader.Read(ref data, settings, false, false);
            Check.That("lights out: go", t.StartPhase == StartPhase.Go);
            Set(frame, "StartLightsState", StartLightsState.Inactive);

            Set(frame, "GlobalAccelerationG", -3.5);
            t = TelemetryReader.Read(ref data, settings, false, false);
            Check.That("G-force falls back to SimHub's own figure, whatever its sign", Near(t.GForce, 3.5));
            Set(frame, "AccelerationSurge", (double?)(-4 * 9.80665));
            Set(frame, "AccelerationSway", (double?)(3 * 9.80665));
            Set(frame, "AccelerationHeave", (double?)(50 * 9.80665));
            t = TelemetryReader.Read(ref data, settings, false, false);
            Check.That("G-force from the game: braking and cornering together, the vertical part left out", Math.Abs(t.GForce - 5) < 1e-6);
            Check.That("sideways G-force for the ball", t.LateralValid && Math.Abs(t.LateralG - 3) < 1e-6);

            Set(frame, "Throttle", 80.0);
            Set(frame, "Brake", 0.0);
            Set(frame, "SpeedKmh", 120.0);
            object feedback = FormatterServices.GetUninitializedObject(typeof(StatusDataBase).GetProperty("FeedbackData").PropertyType);
            Set(feedback, "WheelSpeed", new[] { 30.0, 30.0, 40.0, 40.0 });
            Set(frame, "FeedbackData", feedback);
            t = TelemetryReader.Read(ref data, settings, false, false);
            Check.That("pedals as fractions, and the speed", t.Driving && Near(t.Throttle, 0.8) && t.Brake == 0 && t.SpeedKmh == 120);
            Check.That("under power, two wheels a third faster than the others: wheelspin, not a lock", t.WheelSpin && !t.WheelLock);

            t = TelemetryReader.Read(ref data, settings, false, false);
            Check.That("no gear, tyres or damage from a game that reports none", t.Gear == null && t.TyresRemaining == null && t.Damage == 0);
            Set(frame, "Gear", " 4 ");
            Set(frame, "TyreWearFrontLeft", 92.0);
            Set(frame, "TyreWearFrontRight", 250.0);
            Set(frame, "TyreWearRearLeft", double.NaN);
            Set(frame, "TyreWearRearRight", 60.0);
            Set(frame, "CarDamagesMax", 35.0);
            Set(frame, "SpotterCarLeftAngle", 45.0);
            t = TelemetryReader.Read(ref data, settings, false, false);
            Check.That("the gear, without the spaces around it", t.Gear == "4");
            Check.That("tyre tread in percent, kept between 0 and 100",
                t.TyresRemaining[0] == 92 && t.TyresRemaining[1] == 100 && t.TyresRemaining[2] == 0 && t.TyresRemaining[3] == 60);
            Check.That("damage above 1 is taken as percent", Near(t.Damage, 0.35));
            Set(frame, "CarDamagesMax", 0.5);
            t = TelemetryReader.Read(ref data, settings, false, false);
            Check.That("damage up to 1 is taken as it is, and the spotter's angle comes along", Near(t.Damage, 0.5) && t.SpotterLeftAngle == 45);

            Set(frame, "Throttle", 0.0);
            Set(frame, "Brake", 60.0);
            Set(feedback, "WheelSpeed", new[] { 30.0, 10.0, 30.0, 30.0 });
            t = TelemetryReader.Read(ref data, settings, false, false);
            Check.That("under braking, one wheel far slower than the others: a lock, not wheelspin", t.WheelLock && !t.WheelSpin);
            Set(feedback, "WheelSpeed", new[] { 30.0, 28.0, 30.0, 30.0 });
            t = TelemetryReader.Read(ref data, settings, false, false);
            Check.That("a small difference, as in a corner: neither", !t.WheelLock && !t.WheelSpin);

            Set(frame, "CompletedLaps", 7);
            Set(frame, "LastLapTime", TimeSpan.FromSeconds(90.5));
            Set(frame, "Sector1Time", (TimeSpan?)TimeSpan.FromSeconds(30));
            t = TelemetryReader.Read(ref data, settings, false, false);
            Check.That("laps and lap times", t.CompletedLaps == 7 && Near(t.LastLapSeconds, 90.5) && t.BestLapSeconds == 0);
            Check.That("sector times, with the ones not driven yet left empty", Near(t.Sectors[0], 30) && double.IsNaN(t.Sectors[1]) && double.IsNaN(t.SectorBests[0]));

            Telemetry lean = TelemetryReader.Read(ref data, settings, false, false);
            Check.That("car positions and gaps are skipped when no segment shows them", lean.Track == null && !lean.GapsValid && lean.Abs);

            SetOnData(ref data, "GamePaused", true);
            t = TelemetryReader.Read(ref data, settings, true, true);
            Check.That("paused: flags stay, everything momentary goes quiet",
                t.GameRunning && t.HasFlag(TrackFlag.Yellow) && !t.PitLimiter && !t.Abs && !t.RevValid && t.Track == null);

            SetOnData(ref data, "GamePaused", false);
            Set(frame, "Opponents", null);
            Set(frame, "Rpms", 0.0);
            t = TelemetryReader.Read(ref data, settings, true, true);
            Check.That("no opponent list and the engine off is not an error",
                t.GameRunning && !t.RevValid && !t.GapsValid && t.Track != null && t.Track.Cars.Length == 0);
        }

        private static bool Near(double a, double b)
        {
            return Math.Abs(a - b) < 1e-9;
        }

        private static Opponent Car(int position, double lapPosition, double? gapToPlayer, string carClass)
        {
            Opponent car = new Opponent();
            car.Position = position;
            car.TrackPositionPercent = lapPosition;
            car.GaptoPlayer = gapToPlayer;
            car.CarClass = carClass;
            car.IsConnected = true;
            return car;
        }

        /// <summary>Sets a property that only SimHub is meant to set.</summary>
        private static void Set(object target, string name, object value)
        {
            const BindingFlags Declared = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            for (Type type = target.GetType(); type != null; type = type.BaseType)
            {
                PropertyInfo property = type.GetProperty(name, Declared);
                if (property == null) continue;
                MethodInfo setter = property.GetSetMethod(true);
                if (setter != null)
                {
                    setter.Invoke(target, new[] { value });
                    return;
                }
                FieldInfo backing = type.GetField("<" + name + ">k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
                if (backing != null)
                {
                    backing.SetValue(target, value);
                    return;
                }
            }
            throw new InvalidOperationException("SimHub's " + target.GetType().Name + " has no settable '" + name + "'. Did SimHub rename it?");
        }

        /// <summary>The same for GameData, which is changed through a boxed copy in case it is a struct.</summary>
        private static void SetOnData(ref GameData data, string name, object value)
        {
            object boxed = data;
            Set(boxed, name, value);
            data = (GameData)boxed;
        }
    }
}

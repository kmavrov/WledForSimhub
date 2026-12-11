// The root of the plugin's settings: what SimHub loads and saves as one JSON file.
//
// Loading never fails on old or damaged files. Normalize() runs after every load and
// fills in whatever is missing, converts fields that older versions wrote, and forces
// every number into its valid range.

using System;
using System.Collections.Generic;

namespace WledForSimHub
{
    /// <summary>
    /// Serialized by SimHub with JSON.net. Lists are deliberately left null by the
    /// constructor (JSON.net appends to pre-populated lists); Normalize() fills them.
    /// </summary>
    public partial class WledSettings
    {
        // ---- General

        public bool Enabled = true;

        /// <summary>Base tempo of every animated effect.</summary>
        public int FlashIntervalMs = 350;

        /// <summary>How long a green flag is shown, 0 = for as long as the game reports it.</summary>
        public int GreenDurationSec = 5;

        /// <summary>Master brightness, applied to every device.</summary>
        public int BrightnessPercent = 100;

        // ---- Devices, and the profiles that remember their segment layouts

        public List<WledDeviceSettings> Devices;

        /// <summary>
        /// Segment layouts per game or car. The devices' own Segments are always the
        /// live copy of the active profile; the profile's stored copy is refreshed from
        /// them whenever settings are saved.
        /// </summary>
        public List<ProfileSettings> Profiles;

        public string ActiveProfile = "Default";

        /// <summary>Switch to the matching profile when the game or car changes.</summary>
        public bool AutoSwitchProfiles = true;

        /// <summary>Ask the public release list for a newer version each time SimHub starts.</summary>
        public bool CheckForUpdates = true;

        /// <summary>Titles of the sections of the settings screen that are folded away.</summary>
        public List<string> ClosedSections;

        // ---- Looks that take a whole segment

        public List<FlagSettings> Flags;

        /// <summary>Colours and effect shown while the pit limiter is on (Flag stays None).</summary>
        public FlagSettings PitLimiter;

        /// <summary>Resting look of a segment while the game runs and it has nothing else to show (Flag stays None).</summary>
        public FlagSettings Idle;

        /// <summary>Impact lights: shown for a while after a hard hit (Flag stays None).</summary>
        public ImpactSettings Impact;

        /// <summary>Shown for a moment when a lap was your best of the session (Flag stays None).</summary>
        public FlagSettings LapSessionBest;

        /// <summary>Shown instead when the lap was your best ever on this track with this car.</summary>
        public FlagSettings LapAllTimeBest;

        /// <summary>How long a lap result is shown.</summary>
        public int LapFlashSeconds = 3;

        // ---- Features that draw a picture of their own

        public StartLightSettings StartLights;

        public SectorSettings Sectors;

        public PedalSettings Pedals;

        public BallSettings GBall;

        public SpeedSettings Speed;

        // ---- Displays for matrix segments

        public GearSettings Gear;
        public TyreSettings Tyres;
        public DamageSettings Damage;

        public RevLightSettings RevLights;

        public TrackerSettings Tracker;

        public DeltaSettings Delta;

        public GapSettings Gap;

        // ---- Overlays: drawn over part of a segment, on top of the above

        public AssistSettings Abs;

        public AssistSettings Tc;

        /// <summary>Tempo of the ABS / TC effects. Faster than flags because the bursts are short.</summary>
        public int AssistIntervalMs = 80;

        /// <summary>
        /// Size of the Start and End areas of ABS, TC, DRS, push-to-pass and fuel, as a
        /// percentage of the segment. BothEnds uses it for each end; Full ignores it.
        /// </summary>
        public int AssistSizePercent = 25;

        /// <summary>Car alongside on the left. Drawn over part of the strip, like ABS / TC.</summary>
        public AssistSettings SpotterLeft;

        /// <summary>Car alongside on the right.</summary>
        public AssistSettings SpotterRight;

        /// <summary>Share of the segment a spotter overlay covers.</summary>
        public int SpotterSizePercent = 30;

        /// <summary>Grow the spotter light as the car alongside gets closer, instead of a fixed size.</summary>
        public bool SpotterGrow = false;

        /// <summary>With SpotterGrow: full size at this distance or closer (the game's unit, normally metres).</summary>
        public int SpotterNearDistance = 1;

        /// <summary>With SpotterGrow: smallest size at this distance or further.</summary>
        public int SpotterFarDistance = 6;

        /// <summary>DRS may be opened. Drawn over its area, like ABS / TC.</summary>
        public AssistSettings DrsAvailable;

        /// <summary>DRS is open. Replaces the "available" look while it lasts.</summary>
        public AssistSettings DrsActive;

        /// <summary>Push-to-pass is being used.</summary>
        public AssistSettings PushToPass;

        /// <summary>A wheel is locked under braking. Drawn over its area, like ABS / TC.</summary>
        public AssistSettings WheelLock;

        /// <summary>A wheel is spinning under power.</summary>
        public AssistSettings WheelSpin;

        /// <summary>A wheel counts as locked or spinning when it differs from the others by this much.</summary>
        public int WheelSlipPercent = 15;

        /// <summary>Low fuel warning: drawn over its area, like ABS / TC.</summary>
        public AssistSettings Fuel;

        /// <summary>Warn when the estimated fuel is at or below this many laps. 0 = follow SimHub's own per-car fuel alert.</summary>
        public int FuelWarningLaps = 2;

        // ---- Fixed lists

        public static readonly TrackFlag[] AllFlags =
        {
            TrackFlag.Green, TrackFlag.Yellow, TrackFlag.Blue, TrackFlag.White,
            TrackFlag.Orange, TrackFlag.Black, TrackFlag.Checkered
        };

        public static readonly FlagEffect[] AllEffects =
        {
            FlagEffect.Solid, FlagEffect.Flash, FlagEffect.Pulse,
            FlagEffect.Chase, FlagEffect.Alternate, FlagEffect.Checkered, FlagEffect.Strobe
        };

        // ---- Loading: making whatever was read safe to use

        /// <summary>
        /// Makes freshly loaded settings safe to use: creates what is missing, converts
        /// what older versions wrote, and forces every number into its valid range.
        /// Called after every load and after edits that can push a value out of range.
        /// Calling it again changes nothing.
        /// </summary>
        /// <summary>The section of the settings screen with this title is unfolded.</summary>
        public bool IsSectionOpen(string title)
        {
            return !ClosedSections.Contains(title);
        }

        /// <summary>Remembers a section of the settings screen as unfolded or folded away.</summary>
        public void SetSectionOpen(string title, bool open)
        {
            ClosedSections.Remove(title);
            if (!open) ClosedSections.Add(title);
        }

        public void Normalize()
        {
            NormalizeGeneral();
            NormalizeFlags();
            NormalizeStates();
            NormalizeDisplays();
            NormalizeDevices();
            NormalizeProfiles();
        }

        private void NormalizeGeneral()
        {
            FlashIntervalMs = Numbers.Clamp(FlashIntervalMs, 50, 5000);
            GreenDurationSec = Numbers.Clamp(GreenDurationSec, 0, 3600);
            BrightnessPercent = Numbers.Clamp(BrightnessPercent, 1, 100);
        }

        /// <summary>Exactly one entry per flag, each with a usable look.</summary>
        private void NormalizeFlags()
        {
            if (Flags == null) Flags = new List<FlagSettings>();
            Flags.RemoveAll(f => f == null || f.Flag == TrackFlag.None);
            foreach (TrackFlag flag in AllFlags)
            {
                if (Find(flag) == null) Flags.Add(DefaultFor(flag));
            }
            foreach (FlagSettings flag in Flags)
            {
                RepairLook(flag, DefaultFor(flag.Flag).Effect);
            }
        }

        /// <summary>
        /// The things that are drawn like a flag but are not flags: the pit limiter, idle
        /// and impact lights over a whole segment, and the area overlays (ABS, TC, spotter, DRS,
        /// push-to-pass, fuel).
        /// </summary>
        private void NormalizeStates()
        {
            // Magenta: not used by any flag, so the pit limiter cannot be mistaken for one.
            if (PitLimiter == null) PitLimiter = NewLook("#FF00FF", FlagEffect.Alternate);
            // Dim white: enough to see the strip is alive without lighting the room.
            if (Idle == null) Idle = NewLook("#181818", FlagEffect.Solid);
            if (Impact == null)
            {
                // Blue on both halves, like an ambulance. Make the second colour red for a police car.
                Impact = new ImpactSettings();
                Impact.Color = "#0000FF";
                Impact.Color2 = "#0000FF";
                Impact.Effect = FlagEffect.Strobe;
            }
            Impact.ThresholdTenths = Numbers.Clamp(Impact.ThresholdTenths, 5, 500);
            Impact.HoldSeconds = Numbers.Clamp(Impact.HoldSeconds, 1, 60);
            // Green for a session best and purple for an all-time best, as on a timing screen.
            if (LapSessionBest == null) LapSessionBest = NewLook("#00FF00", FlagEffect.Flash);
            if (LapAllTimeBest == null) LapAllTimeBest = NewLook("#B000FF", FlagEffect.Flash);
            LapFlashSeconds = Numbers.Clamp(LapFlashSeconds, 1, 30);
            foreach (FlagSettings state in new[] { PitLimiter, Idle, Impact, LapSessionBest, LapAllTimeBest })
            {
                state.Flag = TrackFlag.None;
                RepairLook(state, FlagEffect.Solid);
            }

            if (Abs == null) Abs = NewAssist("#FF6400", FlagEffect.Flash, AssistArea.Start);
            if (Tc == null) Tc = NewAssist("#00C8FF", FlagEffect.Flash, AssistArea.End);
            // Red: no flag in SimHub's telemetry uses it, and it reads as "do not turn in".
            if (SpotterLeft == null) SpotterLeft = NewAssist("#FF0000", FlagEffect.Solid, AssistArea.Start);
            if (SpotterRight == null) SpotterRight = NewAssist("#FF0000", FlagEffect.Solid, AssistArea.End);
            if (DrsAvailable == null) DrsAvailable = NewAssist("#00FF00", FlagEffect.Pulse, AssistArea.End);
            if (DrsActive == null) DrsActive = NewAssist("#00FF00", FlagEffect.Solid, AssistArea.End);
            if (PushToPass == null) PushToPass = NewAssist("#B000FF", FlagEffect.Solid, AssistArea.Start);
            if (Fuel == null) Fuel = NewAssist("#FF3000", FlagEffect.Pulse, AssistArea.Full);
            if (WheelLock == null) WheelLock = NewAssist("#FF00A0", FlagEffect.Flash, AssistArea.Start);
            if (WheelSpin == null) WheelSpin = NewAssist("#FFFF00", FlagEffect.Flash, AssistArea.End);

            // The second argument is the area to fall back to when the stored one is not valid.
            RepairAssist(Abs, AssistArea.Start);
            RepairAssist(Tc, AssistArea.End);
            RepairAssist(SpotterLeft, AssistArea.Start);
            RepairAssist(SpotterRight, AssistArea.End);
            RepairAssist(DrsAvailable, AssistArea.End);
            RepairAssist(DrsActive, AssistArea.End);
            RepairAssist(PushToPass, AssistArea.End);
            RepairAssist(Fuel, AssistArea.Full);
            RepairAssist(WheelLock, AssistArea.Start);
            RepairAssist(WheelSpin, AssistArea.End);

            AssistIntervalMs = Numbers.Clamp(AssistIntervalMs, 30, 2000);
            AssistSizePercent = Numbers.Clamp(AssistSizePercent, 1, 100);
            SpotterSizePercent = Numbers.Clamp(SpotterSizePercent, 1, 100);
            SpotterNearDistance = Numbers.Clamp(SpotterNearDistance, 0, 99);
            SpotterFarDistance = Numbers.Clamp(SpotterFarDistance, SpotterNearDistance + 1, 100);
            FuelWarningLaps = Numbers.Clamp(FuelWarningLaps, 0, 100);
            WheelSlipPercent = Numbers.Clamp(WheelSlipPercent, 5, 90);
        }

        /// <summary>The features that draw their own picture: start lights, rev lights, car tracker, delta and gap bars.</summary>
        private void NormalizeDisplays()
        {
            if (StartLights == null) StartLights = new StartLightSettings();
            if (StartLights.Color == null) StartLights.Color = "#FF0000";
            if (StartLights.GoColor == null) StartLights.GoColor = "#00FF00";
            StartLights.GoSeconds = Numbers.Clamp(StartLights.GoSeconds, 0, 30);

            if (Sectors == null) Sectors = new SectorSettings();
            Sectors.HoldSeconds = Numbers.Clamp(Sectors.HoldSeconds, 0, 60);

            if (Pedals == null) Pedals = new PedalSettings();

            if (GBall == null) GBall = new BallSettings();
            GBall.SizeLeds = Numbers.Clamp(GBall.SizeLeds, 1, 25);
            GBall.FullScaleTenths = Numbers.Clamp(GBall.FullScaleTenths, 5, 100);

            if (Speed == null) Speed = new SpeedSettings();
            Speed.TopSpeedKmh = Numbers.Clamp(Speed.TopSpeedKmh, 50, 500);
            if (Gear == null) Gear = new GearSettings();
            if (Tyres == null) Tyres = new TyreSettings();
            Tyres.WornPercent = Numbers.Clamp(Tyres.WornPercent, 0, 99);
            if (Damage == null) Damage = new DamageSettings();

            if (RevLights == null) RevLights = new RevLightSettings();
            RevLights.StartPercent = Numbers.Clamp(RevLights.StartPercent, 0, 98);
            RevLights.ShiftPercent = Numbers.Clamp(RevLights.ShiftPercent, RevLights.StartPercent + 1, 100);

            if (Tracker == null) Tracker = new TrackerSettings();
            Tracker.PlayerSize = Numbers.Clamp(Tracker.PlayerSize, 1, 25);
            Tracker.StartFinishPercent = Numbers.Clamp(Tracker.StartFinishPercent, 0, 99);
            Tracker.MaxCarsAhead = Numbers.Clamp(Tracker.MaxCarsAhead, 0, 200);
            Tracker.MaxCarsBehind = Numbers.Clamp(Tracker.MaxCarsBehind, 0, 200);
            Tracker.MaxGapSeconds = Numbers.Clamp(Tracker.MaxGapSeconds, 0, 3600);

            if (Delta == null) Delta = new DeltaSettings();
            Delta.FullScaleTenths = Numbers.Clamp(Delta.FullScaleTenths, 1, 600);

            if (Gap == null) Gap = new GapSettings();
            Gap.FullScaleTenths = Numbers.Clamp(Gap.FullScaleTenths, 1, 6000);
        }

        private void NormalizeDevices()
        {
            if (Devices == null) Devices = new List<WledDeviceSettings>();
            Devices.RemoveAll(d => d == null);
            foreach (WledDeviceSettings device in Devices)
            {
                if (device.Host == null) device.Host = "";
                if (device.Name == null) device.Name = "";
                if (device.Port <= 0 || device.Port > 65535) device.Port = 21324;
                device.LedCount = Numbers.Clamp(device.LedCount, 1, 4096);
                device.BrightnessPercent = Numbers.Clamp(device.BrightnessPercent, 1, 100);

                device.EnsureSegments();
                foreach (SegmentSettings segment in device.Segments)
                {
                    if (segment.Name == null) segment.Name = "";
                    segment.Start = Numbers.Clamp(segment.Start, 0, device.LedCount - 1);
                    segment.Length = Numbers.Clamp(segment.Length, 0, device.LedCount - segment.Start);
                    segment.BrightnessPercent = Numbers.Clamp(segment.BrightnessPercent, 1, 100);
                    segment.MatrixWidth = Numbers.Clamp(segment.MatrixWidth, 0, Matrix.MaxSide);
                    segment.MatrixHeight = Numbers.Clamp(segment.MatrixHeight, 0, Matrix.MaxSide);
                }
            }
        }

        /// <summary>At least one profile, unique names, and an active profile that exists.</summary>
        private void NormalizeProfiles()
        {
            if (ClosedSections == null) ClosedSections = new List<string>();
            ClosedSections.RemoveAll(title => title == null);
            if (Profiles == null) Profiles = new List<ProfileSettings>();
            Profiles.RemoveAll(p => p == null);
            if (Profiles.Count == 0) Profiles.Add(new ProfileSettings());
            foreach (ProfileSettings profile in Profiles)
            {
                if (profile.Game == null) profile.Game = "";
                if (profile.Car == null) profile.Car = "";
                profile.Name = UniqueProfileName(profile.Name, profile);
                if (profile.Layouts == null) continue;
                profile.Layouts.RemoveAll(l => l == null || l.Segments == null);
                foreach (DeviceLayout layout in profile.Layouts)
                {
                    layout.Segments.RemoveAll(s => s == null);
                }
            }
            if (FindProfile(ActiveProfile) == null) ActiveProfile = Profiles[0].Name;
        }

        private static FlagSettings NewLook(string color, FlagEffect effect)
        {
            FlagSettings look = new FlagSettings();
            look.Color = color;
            look.Effect = effect;
            return look;
        }

        private static AssistSettings NewAssist(string color, FlagEffect effect, AssistArea area)
        {
            AssistSettings assist = new AssistSettings();
            assist.Color = color;
            assist.Effect = effect;
            assist.Area = area;
            return assist;
        }

        /// <summary>
        /// Gives a look a valid effect and two colours. Settings files from before
        /// effects existed only had an on/off Flash switch, which is converted here once.
        /// </summary>
        /// <param name="fallback">Effect to use when there is neither a valid effect nor an old Flash switch.</param>
        private static void RepairLook(FlagSettings look, FlagEffect fallback)
        {
            bool validEffect = look.Effect != FlagEffect.Unset && Array.IndexOf(AllEffects, look.Effect) >= 0;
            if (!validEffect)
            {
                if (look.Flag == TrackFlag.Checkered) look.Effect = FlagEffect.Checkered;
                else if (look.Flash.HasValue) look.Effect = look.Flash.Value ? FlagEffect.Flash : FlagEffect.Solid;
                else look.Effect = fallback;
                if (look.Effect == FlagEffect.Unset) look.Effect = FlagEffect.Solid;
            }
            look.Flash = null;
            if (look.Color == null) look.Color = "#FFFFFF";
            if (look.Color2 == null) look.Color2 = "#000000";
        }

        private static void RepairAssist(AssistSettings assist, AssistArea fallbackArea)
        {
            assist.Flag = TrackFlag.None;
            if (!Enum.IsDefined(typeof(AssistArea), assist.Area)) assist.Area = fallbackArea;
            RepairLook(assist, FlagEffect.Solid);
        }

        // ---- Small helpers

        public FlagSettings Find(TrackFlag flag)
        {
            foreach (FlagSettings f in Flags)
            {
                if (f.Flag == flag) return f;
            }
            return null;
        }

        private static FlagSettings DefaultFor(TrackFlag flag)
        {
            FlagSettings f = new FlagSettings();
            f.Flag = flag;
            switch (flag)
            {
                case TrackFlag.Green: f.Color = "#00FF00"; f.Effect = FlagEffect.Solid; break;
                case TrackFlag.Yellow: f.Color = "#FFB400"; f.Effect = FlagEffect.Flash; break;
                case TrackFlag.Blue: f.Color = "#0000FF"; f.Effect = FlagEffect.Flash; break;
                case TrackFlag.White: f.Color = "#FFFFFF"; f.Effect = FlagEffect.Solid; break;
                case TrackFlag.Orange: f.Color = "#FF5000"; f.Effect = FlagEffect.Flash; break;
                // A black flag cannot be shown as black light: white flash by default.
                case TrackFlag.Black: f.Color = "#FFFFFF"; f.Effect = FlagEffect.Flash; break;
                case TrackFlag.Checkered: f.Color = "#FFFFFF"; f.Effect = FlagEffect.Checkered; break;
            }
            return f;
        }

        public static bool TryParseColor(string text, out byte r, out byte g, out byte b)
        {
            r = g = b = 0;
            if (text == null) return false;
            string s = text.Trim().TrimStart('#');
            if (s.Length != 6) return false;
            int v;
            if (!int.TryParse(s, System.Globalization.NumberStyles.HexNumber,
                System.Globalization.CultureInfo.InvariantCulture, out v)) return false;
            r = (byte)((v >> 16) & 0xFF);
            g = (byte)((v >> 8) & 0xFF);
            b = (byte)(v & 0xFF);
            return true;
        }
    }
}

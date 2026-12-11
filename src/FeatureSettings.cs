// Settings of the individual features: how a flag or state looks, and the options of
// the rev lights, car tracker, delta bar and gap bars.
//
// Everything here is stored in SimHub's settings file by JSON.net. See "Settings
// compatibility" in the README before renaming or renumbering anything.

using System;
using System.Collections.Generic;

namespace WledForSimHub
{
    /// <summary>
    /// Track flags, in ascending display priority.
    /// Stored in the settings file by number: do not renumber.
    /// </summary>
    public enum TrackFlag
    {
        None = 0,
        Green = 1,
        White = 2,
        Orange = 3,
        Blue = 4,
        Yellow = 5,
        Checkered = 6,
        Black = 7
    }

    /// <summary>
    /// How a flag is drawn. Stored in the settings file by number: do not renumber.
    /// </summary>
    public enum FlagEffect
    {
        /// <summary>Not chosen yet (settings written before effects existed).</summary>
        Unset = 0,
        Solid = 1,
        Flash = 2,
        Pulse = 3,
        Chase = 4,
        Alternate = 5,
        Checkered = 6,
        /// <summary>The two halves take turns double-flashing, like the lights of an emergency vehicle.</summary>
        Strobe = 7
    }

    public class FlagSettings
    {
        public TrackFlag Flag;
        public bool Enabled = true;
        /// <summary>Main colour, #RRGGBB.</summary>
        public string Color = "#FFFFFF";
        /// <summary>Second colour, #RRGGBB: the "off" side of flash, pulse, chase, alternate and checkered, and the second half of strobe.</summary>
        public string Color2 = "#000000";
        public FlagEffect Effect = FlagEffect.Unset;

        /// <summary>Legacy on/off flash switch, only read to migrate old settings files.</summary>
        public bool? Flash;

        public bool ShouldSerializeFlash()
        {
            return false;
        }
    }

    /// <summary>
    /// Which part of a device's segment an overlay covers.
    /// Stored in the settings file by number: do not renumber.
    /// </summary>
    public enum AssistArea
    {
        Start = 0,
        End = 1,
        BothEnds = 2,
        Full = 3
    }

    /// <summary>ABS or traction control: drawn like a flag, but only over part of the strip.</summary>
    public class AssistSettings : FlagSettings
    {
        public AssistArea Area = AssistArea.Start;
    }

    /// <summary>
    /// Impact lights: drawn like a flag over the whole segment, for a while after the
    /// car's G-force goes over a limit.
    /// </summary>
    public class ImpactSettings : FlagSettings
    {
        /// <summary>The lights start at this G-force or more, in tenths of a G (100 = 10 G).</summary>
        public int ThresholdTenths = 100;
        /// <summary>How long the lights stay on after the G-force drops below the limit again.</summary>
        public int HoldSeconds = 3;
    }

    /// <summary>
    /// Race start lights: the start sequence of the game mirrored on a segment, one
    /// block per light, then the whole segment in the "go" colour for a moment.
    /// </summary>
    public class StartLightSettings
    {
        public bool Enabled = true;
        /// <summary>Colour of a light that is on.</summary>
        public string Color = "#FF0000";
        /// <summary>Colour of the whole segment once the race is started.</summary>
        public string GoColor = "#00FF00";
        /// <summary>How long the "go" colour is shown, 0 = not at all.</summary>
        public int GoSeconds = 2;
    }

    /// <summary>Sector colours: one block per sector, coloured by how the sector went.</summary>
    public class SectorSettings
    {
        /// <summary>Your best time in that sector.</summary>
        public string BestColor = "#B000FF";
        /// <summary>Faster than the same sector of your best lap.</summary>
        public string FasterColor = "#00FF00";
        /// <summary>Slower than the same sector of your best lap.</summary>
        public string SlowerColor = "#FFB400";
        /// <summary>At the start of a lap, keep showing the lap just finished for this long.</summary>
        public int HoldSeconds = 5;
    }

    /// <summary>Pedal bars: throttle and brake as two bars growing from the middle of the segment.</summary>
    public class PedalSettings
    {
        /// <summary>Throttle. Grows from the middle towards the end of the segment.</summary>
        public string ThrottleColor = "#00FF00";
        /// <summary>Brake. Grows from the middle towards the start of the segment.</summary>
        public string BrakeColor = "#FF0000";
        public string CenterColor = "#202020";
    }

    /// <summary>G-force ball: a dot that moves along the segment with the sideways G-force.</summary>
    public class BallSettings
    {
        public string Color = "#FFFFFF";
        /// <summary>Number of LEDs the dot is wide.</summary>
        public int SizeLeds = 3;
        /// <summary>The dot reaches the end of the segment at this many tenths of a G.</summary>
        public int FullScaleTenths = 30;
    }

    /// <summary>Speed glow: the whole segment in a colour between two, by speed.</summary>
    public class SpeedSettings
    {
        /// <summary>Colour when standing still.</summary>
        public string SlowColor = "#0000FF";
        /// <summary>Colour at the top speed and above.</summary>
        public string FastColor = "#FF0000";
        public int TopSpeedKmh = 300;
    }

    public class RevLightSettings
    {
        /// <summary>RPM, as a percentage of the redline, where the first LED lights.</summary>
        public int StartPercent = 70;
        /// <summary>RPM, as a percentage of the redline, where the bar is full and the shift flash starts.</summary>
        public int ShiftPercent = 97;
        /// <summary>Colour of the first half of the bar.</summary>
        public string ColorLow = "#00FF00";
        /// <summary>Colour of the next 30% of the bar.</summary>
        public string ColorMid = "#FFB400";
        /// <summary>Colour of the last 20% of the bar.</summary>
        public string ColorHigh = "#FF0000";
        public bool ShiftFlash = true;
        public string ShiftColor = "#0000FF";
        /// <summary>Fill from both ends towards the middle instead of from one end.</summary>
        public bool Mirrored = false;
    }

    /// <summary>Car tracker: the strip as a map of the lap.</summary>
    public class TrackerSettings
    {
        public string PlayerColor = "#FFFFFF";
        /// <summary>Cars classified ahead of the player.</summary>
        public string AheadColor = "#FF2000";
        /// <summary>Cars classified behind the player.</summary>
        public string BehindColor = "#0050FF";
        /// <summary>Number of LEDs used for the player's car.</summary>
        public int PlayerSize = 3;
        public bool ShowOpponents = true;
        public bool HidePitCars = true;
        /// <summary>Show only this many of the nearest cars ahead of the player on the road, 0 = all.</summary>
        public int MaxCarsAhead = 0;
        /// <summary>Show only this many of the nearest cars behind the player on the road, 0 = all.</summary>
        public int MaxCarsBehind = 0;
        /// <summary>Hide cars further than this many seconds from the player on the road, 0 = no limit.</summary>
        public int MaxGapSeconds = 60;
        /// <summary>Give cars on a different lap from the player their own colours.</summary>
        public bool MarkLapped = true;
        /// <summary>A car that is a lap or more ahead of the player: it is lapping you.</summary>
        public string LappingColor = "#FF00FF";
        /// <summary>A car that is a lap or more behind the player: a backmarker.</summary>
        public string BackmarkerColor = "#404040";
        /// <summary>Give cars of another class their own colour, whatever their position.</summary>
        public bool MarkOtherClasses = true;
        public string OtherClassColor = "#806000";
        /// <summary>Keep the player in the middle of the strip and move everything else around it.</summary>
        public bool Centered = false;
        /// <summary>Where the start/finish line sits along the strip, 0-99 (not used when centred).</summary>
        public int StartFinishPercent = 0;
        public bool ShowStartFinish = true;
        public string StartFinishColor = "#303030";
    }

    /// <summary>Delta to best lap: a bar growing from the middle of the segment.</summary>
    public class DeltaSettings
    {
        /// <summary>Faster than the reference lap. Grows from the middle towards the end of the segment.</summary>
        public string GainColor = "#00FF00";
        /// <summary>Slower than the reference lap. Grows from the middle towards the start of the segment.</summary>
        public string LossColor = "#FF0000";
        public string CenterColor = "#202020";
        /// <summary>The bar is full at this many tenths of a second.</summary>
        public int FullScaleTenths = 10;
        /// <summary>Compare with the all-time best lap instead of the best lap of this session.</summary>
        public bool UseAllTimeBest = false;
    }

    /// <summary>
    /// Gap to the cars directly ahead and behind in the standings: two bars growing
    /// from the middle of the segment as the gaps shrink.
    /// </summary>
    public class GapSettings
    {
        /// <summary>The car ahead. Its bar grows from the middle towards the end of the segment as you catch it.</summary>
        public string AheadColor = "#00FF00";
        /// <summary>The car behind. Its bar grows from the middle towards the start of the segment as it catches you.</summary>
        public string BehindColor = "#FF0000";
        public string CenterColor = "#404040";
        /// <summary>A bar starts to appear when the gap drops below this many tenths of a second.</summary>
        public int FullScaleTenths = 30;
    }

    /// <summary>Gear indicator, on a matrix: the gear under a bar of rev lights.</summary>
    public class GearSettings
    {
        public string Color = "#FFFFFF";
        /// <summary>Colour of the gear when it is time to shift.</summary>
        public string ShiftColor = "#0000FF";
        /// <summary>Show the rev lights as a bar along the top of the panel.</summary>
        public bool ShowRevBar = true;
    }

    /// <summary>Tyre wear, on a matrix: a tyre in each corner.</summary>
    public class TyreSettings
    {
        public string GoodColor = "#00FF00";
        public string WornColor = "#FF0000";
        /// <summary>Tread left, in percent, at which a tyre is fully in the worn colour.</summary>
        public int WornPercent = 40;
    }

    /// <summary>Damage, on a matrix: the car's body between the tyres.</summary>
    public class DamageSettings
    {
        public string OkColor = "#202020";
        public string DamagedColor = "#FF0000";
    }
}

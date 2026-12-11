// What the plugin knows about the game at one instant.
//
// SimHub hands the plugin a large telemetry frame about 60 times a second, on a
// thread that must not be held up. TelemetryReader copies the few values the plugin
// draws into one of these small objects, and the render thread works from that copy.

using System;

namespace WledForSimHub
{
    /// <summary>
    /// One telemetry frame, reduced to what the plugin can show. A new object is made
    /// for every frame and never changed after it is published, so the render thread
    /// can read it without locking and always sees values that belong together.
    /// </summary>
    public sealed class Telemetry
    {
        /// <summary>What is used before the first frame arrives: no game, nothing active.</summary>
        public static readonly Telemetry None = new Telemetry();

        /// <summary>Environment.TickCount when the frame was read. Old frames are ignored.</summary>
        public int Tick;

        /// <summary>A session is loaded. Still true while the game is paused.</summary>
        public bool GameRunning;
        /// <summary>The game as SimHub names it, known even before a session starts.</summary>
        public string GameName = "";
        /// <summary>Car model, or its id when the game gives no model. Empty outside a session.</summary>
        public string Car = "";

        /// <summary>One bit per active flag: bit number = (int)TrackFlag.</summary>
        public int FlagMask;
        /// <summary>Low fuel, by the plugin's own limit or SimHub's alert, whichever the settings ask for.</summary>
        public bool FuelLow;

        // Everything below is only reported while the game is not paused.

        /// <summary>The game is running and not paused: the values below are live.</summary>
        public bool Driving;

        /// <summary>Pedals, 0 (released) to 1 (fully pressed).</summary>
        public double Throttle;
        public double Brake;
        public double SpeedKmh;

        /// <summary>A wheel is turning clearly slower than the others while braking.</summary>
        public bool WheelLock;
        /// <summary>A wheel is turning clearly faster than the others under power.</summary>
        public bool WheelSpin;

        /// <summary>False when the game does not report sideways acceleration.</summary>
        public bool LateralValid;
        /// <summary>Sideways G-force. Which sign is left depends on the game.</summary>
        public double LateralG;

        /// <summary>Laps finished so far in this session.</summary>
        public int CompletedLaps;
        /// <summary>Lap times in seconds, 0 when there is none yet.</summary>
        public double LastLapSeconds;
        public double BestLapSeconds;
        public double AllTimeBestSeconds;
        /// <summary>Time into the current lap.</summary>
        public double CurrentLapSeconds;

        /// <summary>Sector times in seconds, one entry per sector, NaN where there is none. Null when the game is paused.</summary>
        public double[] Sectors;
        /// <summary>The sectors of the lap just finished.</summary>
        public double[] LastLapSectors;
        /// <summary>Your best time in each sector.</summary>
        public double[] SectorBests;
        /// <summary>The sectors of your best lap.</summary>
        public double[] BestLapSectors;

        public bool PitLimiter;
        public bool Abs;
        public bool Tc;
        public bool DrsAvailable;
        public bool DrsOpen;
        public bool PushToPass;

        /// <summary>How many start lights to draw when the game gives no count, and in the Test.</summary>
        public const int DefaultStartLights = 5;

        /// <summary>Where the race start is: nothing going on, lights coming on, or started.</summary>
        public StartPhase StartPhase;
        /// <summary>While the lights are coming on: how many are lit.</summary>
        public int StartLit;
        /// <summary>How many start lights there are.</summary>
        public int StartTotal;

        /// <summary>
        /// How hard the car is being pushed forwards, backwards or sideways, in G. Zero
        /// when the game does not say. Braking and cornering count too: a GT car reaches
        /// about 2 G on its own and a fast single-seater about 5.
        /// </summary>
        public double GForce;

        public bool SpotterLeft;
        public bool SpotterRight;
        /// <summary>Distance to the car alongside, in the game's unit (normally metres).</summary>
        public double SpotterLeftDistance;
        public double SpotterRightDistance;
        /// <summary>Direction to the car alongside, as the game reports it.</summary>
        public double SpotterLeftAngle;
        public double SpotterRightAngle;

        /// <summary>The gear as the game names it (a digit, R or N), or null.</summary>
        public string Gear;
        /// <summary>Tread left on each tyre in percent, front left, front right, rear left, rear right; null when the game reports none.</summary>
        public double[] TyresRemaining;
        /// <summary>Damage of the worst-hit part of the car, 0 (none) to 1.</summary>
        public double Damage;

        /// <summary>False when the engine is off or the car has no known redline.</summary>
        public bool RevValid;
        /// <summary>RPM divided by the redline RPM.</summary>
        public double RevRatio;

        /// <summary>False until there is a reference lap to compare with.</summary>
        public bool DeltaValid;
        /// <summary>Seconds to the reference lap, negative = faster.</summary>
        public double DeltaSeconds;

        /// <summary>False when gaps were not asked for or the standings are unknown.</summary>
        public bool GapsValid;
        /// <summary>Gap to the car one place ahead in the standings, NaN when there is none.</summary>
        public double GapAheadSeconds = double.NaN;
        /// <summary>Gap to the car one place behind in the standings, NaN when there is none.</summary>
        public double GapBehindSeconds = double.NaN;

        /// <summary>Where the cars are. Null when not asked for or not available.</summary>
        public TrackSnapshot Track;

        public bool HasFlag(TrackFlag flag)
        {
            return (FlagMask & (1 << (int)flag)) != 0;
        }
    }

    /// <summary>How a sector went, for the sector colours.</summary>
    public enum SectorResult
    {
        /// <summary>Not driven yet, or the game does not say.</summary>
        None = 0,
        /// <summary>Slower than the same sector of your best lap.</summary>
        Slower = 1,
        /// <summary>Faster than the same sector of your best lap.</summary>
        Faster = 2,
        /// <summary>Your best time in that sector.</summary>
        Best = 3
    }

    /// <summary>How a finished lap compares, for the lap result flash.</summary>
    public enum LapResult
    {
        None = 0,
        /// <summary>Your best lap of this session.</summary>
        SessionBest = 1,
        /// <summary>Your best lap ever with this car on this track.</summary>
        AllTimeBest = 2
    }

    /// <summary>The race start, as far as the start lights are concerned.</summary>
    public enum StartPhase
    {
        /// <summary>No start in progress, or the game does not report one.</summary>
        None = 0,
        /// <summary>The lights are coming on, or are all on.</summary>
        Lights = 1,
        /// <summary>The lights went out: go.</summary>
        Go = 2
    }

    /// <summary>
    /// Where the cars are on the lap, for the car tracker. Like Telemetry, it is never
    /// changed after it is published. The arrays all have one entry per other car.
    /// </summary>
    public sealed class TrackSnapshot
    {
        /// <summary>Player's lap position, 0 to 1.</summary>
        public double Player;
        /// <summary>Lap position of every other car, 0 to 1.</summary>
        public double[] Cars;
        /// <summary>Per car: true when it is classified ahead of the player.</summary>
        public bool[] Ahead;
        /// <summary>Per car: true when it is in the pit lane or its pit box.</summary>
        public bool[] InPit;
        /// <summary>Per car: seconds between it and the player on the road, NaN when the game does not say.</summary>
        public double[] GapSeconds;
        /// <summary>Per car: true when it is one or more laps ahead of or behind the player. May be null.</summary>
        public bool[] OtherLap;
        /// <summary>Per car: true when it is in a different class from the player. May be null.</summary>
        public bool[] OtherClass;
    }
}

// A device is one WLED strip. A segment is a part of a strip that behaves like a
// device of its own: it has its own LED range, direction, brightness and choice of
// what to show.

using System;
using System.Collections.Generic;

namespace WledForSimHub
{
    /// <summary>
    /// The things a segment can be asked to show: one per tick under "Shows" in the
    /// settings screen. Not stored anywhere; the settings file keeps one true/false per
    /// feature on the segment (ShowFlags, ShowRevLights, ...).
    /// </summary>
    public enum Feature
    {
        Flags,
        PitLimiter,
        Assists,
        Spotter,
        Drs,
        Fuel,
        RevLights,
        Tracker,
        Delta,
        Gap,
        Idle,
        Impact,
        StartLights,
        LapResult,
        Sectors,
        Pedals,
        WheelSlip,
        GBall,
        Speed,
        Gear,
        Tyres,
        Damage
    }

    /// <summary>
    /// A part of a strip that behaves like a device of its own: it has its own range,
    /// direction, brightness and choice of what to show.
    /// </summary>
    public class SegmentSettings
    {
        public string Name = "Segment";
        /// <summary>First LED of the segment, 0-based.</summary>
        public int Start = 0;
        /// <summary>Number of LEDs, 0 = up to the end of the strip.</summary>
        public int Length = 0;
        /// <summary>Draw from the far end of the segment towards its first LED.</summary>
        public bool Reverse = false;
        /// <summary>Scales this segment on top of the master and device brightness.</summary>
        public int BrightnessPercent = 100;

        /// <summary>Columns of the grid when the segment is a matrix; 0 for a line.</summary>
        public int MatrixWidth = 0;
        /// <summary>Rows of the grid when the segment is a matrix; 0 for a line.</summary>
        public int MatrixHeight = 0;
        // How the panel is wired. All false is the order WLED presents for a panel set up
        // in its own 2D configuration: the first LED top left, rows left to right.
        /// <summary>The first LED is on the right.</summary>
        public bool MatrixFromRight = false;
        /// <summary>The first LED is at the bottom.</summary>
        public bool MatrixFromBottom = false;
        /// <summary>The LEDs run along columns instead of rows.</summary>
        public bool MatrixColumns = false;
        /// <summary>Every second row (or column) runs the other way.</summary>
        public bool MatrixZigZag = false;

        // What this segment shows. Impact lights and the pit limiter take it over completely; otherwise a
        // flag, or rev lights / car tracker with ABS / TC on top; the spotter goes over all.
        public bool ShowFlags = true;
        public bool ShowRevLights = false;
        public bool ShowPitLimiter = false;
        public bool ShowAssists = false;
        public bool ShowSpotter = false;
        public bool ShowTracker = false;
        /// <summary>Low fuel warning.</summary>
        public bool ShowFuel = false;
        /// <summary>DRS and push-to-pass.</summary>
        public bool ShowDrs = false;
        /// <summary>Delta to best lap bar.</summary>
        public bool ShowDelta = false;
        /// <summary>Gap to the cars ahead and behind in the standings.</summary>
        public bool ShowGap = false;
        /// <summary>Resting look while the game runs and nothing else is showing here.</summary>
        public bool ShowIdle = false;
        /// <summary>Impact lights: flash after a hard hit. They take over from everything else here.</summary>
        public bool ShowImpact = false;
        /// <summary>Race start lights.</summary>
        public bool ShowStartLights = false;
        /// <summary>Lap result flash.</summary>
        public bool ShowLapResult = false;
        /// <summary>Sector colours.</summary>
        public bool ShowSectors = false;
        /// <summary>Pedal bars.</summary>
        public bool ShowPedals = false;
        /// <summary>Wheel lock and wheelspin.</summary>
        public bool ShowWheelSlip = false;
        /// <summary>G-force ball.</summary>
        public bool ShowGBall = false;
        /// <summary>Speed glow.</summary>
        public bool ShowSpeed = false;
        /// <summary>Gear indicator, on a matrix.</summary>
        public bool ShowGear = false;
        /// <summary>Tyre wear, on a matrix.</summary>
        public bool ShowTyres = false;
        /// <summary>Damage, on a matrix.</summary>
        public bool ShowDamage = false;

        /// <summary>Whether this segment has the given feature ticked.</summary>
        public bool Shows(Feature feature)
        {
            Tick tick;
            return Ticks.TryGetValue(feature, out tick) && tick.Get(this);
        }

        public void SetShows(Feature feature, bool shown)
        {
            Tick tick;
            if (Ticks.TryGetValue(feature, out tick)) tick.Set(this, shown);
        }

        /// <summary>How to read and write the stored true/false of one feature.</summary>
        private sealed class Tick
        {
            public readonly Func<SegmentSettings, bool> Get;
            public readonly Action<SegmentSettings, bool> Set;

            public Tick(Func<SegmentSettings, bool> get, Action<SegmentSettings, bool> set)
            {
                Get = get;
                Set = set;
            }
        }

        /// <summary>
        /// The one place that ties each feature to its Show field. The fields keep their
        /// own names because those are what the settings file stores.
        /// </summary>
        private static readonly Dictionary<Feature, Tick> Ticks = new Dictionary<Feature, Tick>
        {
            { Feature.Flags, new Tick(delegate(SegmentSettings s) { return s.ShowFlags; }, delegate(SegmentSettings s, bool on) { s.ShowFlags = on; }) },
            { Feature.PitLimiter, new Tick(delegate(SegmentSettings s) { return s.ShowPitLimiter; }, delegate(SegmentSettings s, bool on) { s.ShowPitLimiter = on; }) },
            { Feature.Assists, new Tick(delegate(SegmentSettings s) { return s.ShowAssists; }, delegate(SegmentSettings s, bool on) { s.ShowAssists = on; }) },
            { Feature.Spotter, new Tick(delegate(SegmentSettings s) { return s.ShowSpotter; }, delegate(SegmentSettings s, bool on) { s.ShowSpotter = on; }) },
            { Feature.Drs, new Tick(delegate(SegmentSettings s) { return s.ShowDrs; }, delegate(SegmentSettings s, bool on) { s.ShowDrs = on; }) },
            { Feature.Fuel, new Tick(delegate(SegmentSettings s) { return s.ShowFuel; }, delegate(SegmentSettings s, bool on) { s.ShowFuel = on; }) },
            { Feature.RevLights, new Tick(delegate(SegmentSettings s) { return s.ShowRevLights; }, delegate(SegmentSettings s, bool on) { s.ShowRevLights = on; }) },
            { Feature.Tracker, new Tick(delegate(SegmentSettings s) { return s.ShowTracker; }, delegate(SegmentSettings s, bool on) { s.ShowTracker = on; }) },
            { Feature.Delta, new Tick(delegate(SegmentSettings s) { return s.ShowDelta; }, delegate(SegmentSettings s, bool on) { s.ShowDelta = on; }) },
            { Feature.Gap, new Tick(delegate(SegmentSettings s) { return s.ShowGap; }, delegate(SegmentSettings s, bool on) { s.ShowGap = on; }) },
            { Feature.Idle, new Tick(delegate(SegmentSettings s) { return s.ShowIdle; }, delegate(SegmentSettings s, bool on) { s.ShowIdle = on; }) },
            { Feature.Impact, new Tick(delegate(SegmentSettings s) { return s.ShowImpact; }, delegate(SegmentSettings s, bool on) { s.ShowImpact = on; }) },
            { Feature.StartLights, new Tick(delegate(SegmentSettings s) { return s.ShowStartLights; }, delegate(SegmentSettings s, bool on) { s.ShowStartLights = on; }) },
            { Feature.LapResult, new Tick(delegate(SegmentSettings s) { return s.ShowLapResult; }, delegate(SegmentSettings s, bool on) { s.ShowLapResult = on; }) },
            { Feature.Sectors, new Tick(delegate(SegmentSettings s) { return s.ShowSectors; }, delegate(SegmentSettings s, bool on) { s.ShowSectors = on; }) },
            { Feature.Pedals, new Tick(delegate(SegmentSettings s) { return s.ShowPedals; }, delegate(SegmentSettings s, bool on) { s.ShowPedals = on; }) },
            { Feature.WheelSlip, new Tick(delegate(SegmentSettings s) { return s.ShowWheelSlip; }, delegate(SegmentSettings s, bool on) { s.ShowWheelSlip = on; }) },
            { Feature.GBall, new Tick(delegate(SegmentSettings s) { return s.ShowGBall; }, delegate(SegmentSettings s, bool on) { s.ShowGBall = on; }) },
            { Feature.Speed, new Tick(delegate(SegmentSettings s) { return s.ShowSpeed; }, delegate(SegmentSettings s, bool on) { s.ShowSpeed = on; }) },
            { Feature.Gear, new Tick(delegate(SegmentSettings s) { return s.ShowGear; }, delegate(SegmentSettings s, bool on) { s.ShowGear = on; }) },
            { Feature.Tyres, new Tick(delegate(SegmentSettings s) { return s.ShowTyres; }, delegate(SegmentSettings s, bool on) { s.ShowTyres = on; }) },
            { Feature.Damage, new Tick(delegate(SegmentSettings s) { return s.ShowDamage; }, delegate(SegmentSettings s, bool on) { s.ShowDamage = on; }) }
        };

        public SegmentSettings Clone()
        {
            return (SegmentSettings)MemberwiseClone();
        }

        /// <summary>
        /// The segment is a grid that fits in its LEDs. A grid that does not fit is
        /// treated as a line, so that a wrong number never writes outside the segment.
        /// </summary>
        /// <param name="length">The segment's LED count, from GetRange.</param>
        public bool IsMatrix(int length)
        {
            return MatrixWidth > 0 && MatrixHeight > 0 && MatrixWidth * MatrixHeight <= length;
        }

        /// <summary>Resolves the segment against a strip of the given length.</summary>
        public void GetRange(int total, out int start, out int length)
        {
            start = Numbers.Clamp(Start, 0, total - 1);
            int rest = total - start;
            length = Length <= 0 ? rest : Math.Min(Length, rest);
        }
    }

    public class WledDeviceSettings
    {
        public bool Enabled = true;
        public string Name = "WLED";
        public string Host = "";
        public int LedCount = 30;
        public int Port = 21324;

        /// <summary>Scales this device on top of the master brightness.</summary>
        public int BrightnessPercent = 100;

        /// <summary>
        /// The parts of the strip the plugin draws on. Left null by the constructor
        /// (JSON.net appends to pre-populated lists); EnsureSegments() fills it.
        /// LEDs not covered by any segment stay dark while the plugin has the strip.
        /// </summary>
        public List<SegmentSettings> Segments;

        // Settings files from before segments existed kept one range and one set of
        // "shows" ticks on the device itself. Read once to build the first segment,
        // never written again.
        public int SegmentStart = 0;
        public int SegmentLength = 0;
        public bool Reverse = false;
        public bool ShowFlags = true;
        public bool ShowRevLights = false;
        public bool ShowPitLimiter = false;
        public bool ShowAssists = false;
        public bool ShowSpotter = false;
        public bool ShowTracker = false;

        public bool ShouldSerializeSegmentStart() { return false; }
        public bool ShouldSerializeSegmentLength() { return false; }
        public bool ShouldSerializeReverse() { return false; }
        public bool ShouldSerializeShowFlags() { return false; }
        public bool ShouldSerializeShowRevLights() { return false; }
        public bool ShouldSerializeShowPitLimiter() { return false; }
        public bool ShouldSerializeShowAssists() { return false; }
        public bool ShouldSerializeShowSpotter() { return false; }
        public bool ShouldSerializeShowTracker() { return false; }

        /// <summary>A method, not a property, so it is not written to the settings file.</summary>
        public int GetTotalLeds()
        {
            return Numbers.Clamp(LedCount, 1, 4096);
        }

        /// <summary>Makes sure there is at least one segment, converting the old single range if needed.</summary>
        public void EnsureSegments()
        {
            if (Segments == null)
            {
                Segments = new List<SegmentSettings>();
                SegmentSettings first = new SegmentSettings();
                first.Name = "Segment 1";
                first.Start = SegmentStart;
                first.Length = SegmentLength;
                first.Reverse = Reverse;
                first.ShowFlags = ShowFlags;
                first.ShowRevLights = ShowRevLights;
                first.ShowPitLimiter = ShowPitLimiter;
                first.ShowAssists = ShowAssists;
                first.ShowSpotter = ShowSpotter;
                first.ShowTracker = ShowTracker;
                Segments.Add(first);
            }
            Segments.RemoveAll(x => x == null);
            if (Segments.Count == 0)
            {
                SegmentSettings whole = new SegmentSettings();
                whole.Name = "Segment 1";
                Segments.Add(whole);
            }
        }

        /// <summary>
        /// Adds a segment after the existing ones. When the last segment runs to the end
        /// of the strip it is cut in half to make room, so "add" works as "split".
        /// The new segment shows nothing until something is ticked.
        /// </summary>
        public SegmentSettings AddSegment()
        {
            EnsureSegments();
            int total = GetTotalLeds();
            SegmentSettings last = Segments[Segments.Count - 1];
            int start, length;
            last.GetRange(total, out start, out length);
            int end = start + length;
            if (end >= total && length >= 2)
            {
                last.Length = length / 2;
                end = start + last.Length;
            }
            SegmentSettings added = new SegmentSettings();
            added.Name = "Segment " + (Segments.Count + 1);
            added.Start = Math.Min(end, total - 1);
            added.Length = 0;
            added.ShowFlags = false;
            Segments.Add(added);
            return added;
        }
    }
}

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
        Impact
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

        /// <summary>Whether this segment has the given feature ticked.</summary>
        public bool Shows(Feature feature)
        {
            switch (feature)
            {
                case Feature.Flags: return ShowFlags;
                case Feature.PitLimiter: return ShowPitLimiter;
                case Feature.Assists: return ShowAssists;
                case Feature.Spotter: return ShowSpotter;
                case Feature.Drs: return ShowDrs;
                case Feature.Fuel: return ShowFuel;
                case Feature.RevLights: return ShowRevLights;
                case Feature.Tracker: return ShowTracker;
                case Feature.Delta: return ShowDelta;
                case Feature.Gap: return ShowGap;
                case Feature.Idle: return ShowIdle;
                case Feature.Impact: return ShowImpact;
                default: return false;
            }
        }

        public void SetShows(Feature feature, bool shown)
        {
            switch (feature)
            {
                case Feature.Flags: ShowFlags = shown; break;
                case Feature.PitLimiter: ShowPitLimiter = shown; break;
                case Feature.Assists: ShowAssists = shown; break;
                case Feature.Spotter: ShowSpotter = shown; break;
                case Feature.Drs: ShowDrs = shown; break;
                case Feature.Fuel: ShowFuel = shown; break;
                case Feature.RevLights: ShowRevLights = shown; break;
                case Feature.Tracker: ShowTracker = shown; break;
                case Feature.Delta: ShowDelta = shown; break;
                case Feature.Gap: ShowGap = shown; break;
                case Feature.Idle: ShowIdle = shown; break;
                case Feature.Impact: ShowImpact = shown; break;
            }
        }

        public SegmentSettings Clone()
        {
            return (SegmentSettings)MemberwiseClone();
        }

        /// <summary>Resolves the segment against a strip of the given length.</summary>
        public void GetRange(int total, out int start, out int length)
        {
            start = WledSettings.Clamp(Start, 0, total - 1);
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
            return WledSettings.Clamp(LedCount, 1, 4096);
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

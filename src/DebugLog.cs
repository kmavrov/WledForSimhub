// An optional log of what the plugin does, for reporting a problem.
//
// It is off until the user switches it on, and off again at every start of SimHub.
// While on, it writes to a file of its own in SimHub's Logs folder: what the setup
// is, what the game reports, and what the plugin shows, each only when it changes.
// The text is meant to be pasted on a public page, so addresses and user folders are
// taken out before anything is written.
//
// Writing a line opens the file, so nothing here may be called from SimHub's data
// thread.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace WledForSimHub
{
    public sealed class DebugLog
    {
        public const string FileName = "WledForSimHub.log";
        /// <summary>The previous file, kept when the current one is full.</summary>
        public const string OlderFileName = "WledForSimHub.old.log";
        /// <summary>How many of the last lines a report carries.</summary>
        public const int ReportLines = 300;

        private const int DefaultMaxBytes = 2 * 1024 * 1024;
        private static readonly Regex Address = new Regex(@"\b\d{1,3}(\.\d{1,3}){3}\b");
        private static readonly Regex UserFolder = new Regex(@"(?i)((?:[\\/]users|/home)[\\/])[^\\/:\r\n]+");

        private readonly string _folder;
        private readonly int _maxBytes;
        private readonly object _fileLock = new object();
        private volatile bool _enabled;
        private volatile string[] _private = new string[0];

        /// <param name="folder">Where the file goes. Created when the first line is written.</param>
        /// <param name="maxBytes">Size at which the file is set aside and a new one started.</param>
        public DebugLog(string folder, int maxBytes = DefaultMaxBytes)
        {
            _folder = folder;
            _maxBytes = maxBytes;
        }

        /// <summary>Lines are written only while this is true.</summary>
        public bool Enabled
        {
            get { return _enabled; }
            set { _enabled = value; }
        }

        public string Folder
        {
            get { return _folder; }
        }

        /// <summary>Texts that must never appear in the log, such as device addresses. Each is written as "(hidden)".</summary>
        public void Hide(IEnumerable<string> texts)
        {
            List<string> hidden = new List<string>();
            foreach (string text in texts)
            {
                if (!string.IsNullOrWhiteSpace(text)) hidden.Add(text.Trim());
            }
            // Longest first, so that one hidden text inside another does not leave a rest.
            hidden.Sort(delegate(string a, string b) { return b.Length.CompareTo(a.Length); });
            _private = hidden.ToArray();
        }

        /// <summary>Writes one line, with the time in front, if the log is on.</summary>
        public void Write(string line)
        {
            if (!_enabled) return;
            string text = DateTime.Now.ToString("HH:mm:ss.fff") + " " + Scrub(line) + Environment.NewLine;
            try
            {
                lock (_fileLock)
                {
                    Directory.CreateDirectory(_folder);
                    string path = Path.Combine(_folder, FileName);
                    FileInfo file = new FileInfo(path);
                    if (file.Exists && file.Length + text.Length > _maxBytes)
                    {
                        string older = Path.Combine(_folder, OlderFileName);
                        File.Delete(older);
                        File.Move(path, older);
                    }
                    File.AppendAllText(path, text, Encoding.UTF8);
                }
            }
            catch (Exception)
            {
                // A log that cannot be written must not disturb what it is logging.
            }
        }

        /// <summary>Writes an error with where it happened in the code.</summary>
        public void Error(string what, Exception ex)
        {
            if (_enabled) Write("ERROR " + what + ": " + ex);
        }

        /// <summary>The last lines of the log, oldest first; empty when there is none.</summary>
        public string Tail(int lines)
        {
            try
            {
                lock (_fileLock)
                {
                    string path = Path.Combine(_folder, FileName);
                    if (!File.Exists(path)) return "";
                    string[] all = File.ReadAllLines(path, Encoding.UTF8);
                    int first = Math.Max(0, all.Length - lines);
                    return string.Join(Environment.NewLine, all, first, all.Length - first);
                }
            }
            catch (Exception ex)
            {
                return "(the log could not be read: " + ex.Message + ")";
            }
        }

        /// <summary>The text with network addresses, user folders and everything given to Hide taken out.</summary>
        public string Scrub(string text)
        {
            if (text == null) return "";
            foreach (string hidden in _private)
            {
                text = Regex.Replace(text, Regex.Escape(hidden), "(hidden)", RegexOptions.IgnoreCase);
            }
            text = Address.Replace(text, "(address)");
            return UserFolder.Replace(text, "$1(user)");
        }

        // ------------------------------------------------------------------ what a report says

        /// <summary>
        /// The devices and segments as lines of text: sizes, layout and what each segment
        /// shows, without names or addresses.
        /// </summary>
        public static List<string> Setup(WledSettings settings)
        {
            List<string> lines = new List<string>();
            lines.Add("plugin " + (settings.Enabled ? "on" : "off") + ", master brightness " + settings.BrightnessPercent
                + "%, profile " + (settings.ActiveProfile == "Default" ? "Default" : "(custom)") + " of " + settings.Profiles.Count);
            for (int i = 0; i < settings.Devices.Count; i++)
            {
                WledDeviceSettings device = settings.Devices[i];
                lines.Add("device " + (i + 1) + ": " + (device.Enabled ? "on" : "off") + ", " + device.LedCount + " LEDs, brightness "
                    + device.BrightnessPercent + "%, " + (string.IsNullOrWhiteSpace(device.Host) ? "no address" : "address set"));
                for (int j = 0; j < device.Segments.Count; j++)
                {
                    lines.Add("  segment " + (j + 1) + ": " + Describe(device.Segments[j], device.GetTotalLeds()));
                }
            }
            return lines;
        }

        private static string Describe(SegmentSettings segment, int ledCount)
        {
            int start, length;
            segment.GetRange(ledCount, out start, out length);
            StringBuilder text = new StringBuilder();
            text.Append("LEDs ").Append(start).Append(" to ").Append(start + length - 1);
            if (segment.IsMatrix(length))
            {
                text.Append(", matrix ").Append(segment.MatrixWidth).Append(" x ").Append(segment.MatrixHeight);
                if (segment.MatrixFromRight) text.Append(" from right");
                if (segment.MatrixFromBottom) text.Append(" from bottom");
                if (segment.MatrixColumns) text.Append(" in columns");
                if (segment.MatrixZigZag) text.Append(" zig-zag");
            }
            else if (segment.MatrixWidth > 0 || segment.MatrixHeight > 0)
            {
                text.Append(", matrix ").Append(segment.MatrixWidth).Append(" x ").Append(segment.MatrixHeight).Append(" does not fit: treated as a strip");
            }
            if (segment.Reverse) text.Append(", reversed");
            text.Append(", brightness ").Append(segment.BrightnessPercent).Append("%, shows:");
            foreach (Feature feature in Enum.GetValues(typeof(Feature)))
            {
                if (segment.Shows(feature)) text.Append(' ').Append(feature);
            }
            return text.ToString();
        }

        /// <summary>Which values the game is filling, as one line.</summary>
        public static string Describe(Telemetry telemetry)
        {
            return "game '" + telemetry.GameName + "' car '" + telemetry.Car + "'"
                + " session=" + YesNo(telemetry.GameRunning)
                + " driving=" + YesNo(telemetry.Driving)
                + " revs=" + YesNo(telemetry.RevValid)
                + " gear=" + YesNo(telemetry.Gear != null)
                + " sidewaysG=" + YesNo(telemetry.LateralValid)
                + " tyres=" + YesNo(telemetry.TyresRemaining != null)
                + " carPositions=" + YesNo(telemetry.Track != null)
                + " lapTimes=" + YesNo(telemetry.LastLapSeconds > 0 || telemetry.BestLapSeconds > 0);
        }

        /// <summary>The lasting things on show, as one line. Short bursts such as ABS are left out: they would fill the log.</summary>
        public static string Describe(Scene scene)
        {
            return "showing flag=" + scene.Flag
                + " pitLimiter=" + YesNo(scene.PitLimiter)
                + " impact=" + YesNo(scene.Impact)
                + " startLights=" + YesNo(scene.Start)
                + " lapResult=" + scene.LapResult
                + " revs=" + YesNo(scene.Rev)
                + " spotterLeft=" + YesNo(scene.SpotterLeft)
                + " spotterRight=" + YesNo(scene.SpotterRight)
                + " fuelLow=" + YesNo(scene.FuelLow)
                + " drs=" + YesNo(scene.DrsAvailable || scene.DrsOpen)
                + " idle=" + YesNo(scene.Idle);
        }

        private static string YesNo(bool value)
        {
            return value ? "yes" : "no";
        }
    }
}

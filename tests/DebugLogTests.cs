// The optional debug log: that it stays silent until switched on, what it takes out
// of the text before writing, and what a report says about the setup.

using System;
using System.IO;
using WledForSimHub;

namespace WledForSimHub.Tests
{
    public static class DebugLogTests
    {
        public static void Run()
        {
            Writing();
            Scrubbing();
            Describing();
        }

        private static void Writing()
        {
            Check.Group("Debug log: writing");
            string folder = Path.Combine(Path.GetTempPath(), "wled-for-simhub-tests-" + Guid.NewGuid().ToString("N"));
            try
            {
                DebugLog log = new DebugLog(folder, 200);
                string path = Path.Combine(folder, DebugLog.FileName);
                log.Write("nobody asked");
                log.Error("nobody asked", new InvalidOperationException("still nobody"));
                Check.That("nothing is written, not even the folder, until it is switched on", !Directory.Exists(folder));
                Check.Equal("and there is nothing to report", "", log.Tail(10));

                log.Enabled = true;
                log.Write("first");
                log.Write("second");
                string[] lines = File.ReadAllLines(path);
                Check.That("switched on, each note is a line with the time in front",
                    lines.Length == 2 && lines[0].EndsWith(" first") && lines[0][2] == ':' && lines[1].EndsWith(" second"));
                Check.That("the tail is the last lines, oldest first", log.Tail(1).EndsWith(" second") && !log.Tail(1).Contains("first"));

                log.Error("drawing", new InvalidOperationException("it broke"));
                Check.That("an error is written with what went wrong", log.Tail(1).Contains("ERROR drawing") && log.Tail(1).Contains("it broke"));

                for (int i = 0; i < 20; i++) log.Write("filling the file, line " + i);
                Check.That("a full file is set aside and a new one started, so it never grows without end",
                    File.Exists(Path.Combine(folder, DebugLog.OlderFileName)) && new FileInfo(path).Length <= 200);

                log.Enabled = false;
                long size = new FileInfo(path).Length;
                log.Write("after switching off");
                Check.That("switched off again, nothing more is written", new FileInfo(path).Length == size);
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        private static void Scrubbing()
        {
            Check.Group("Debug log: what is left out");
            DebugLog log = new DebugLog("unused");
            Check.Equal("a network address", "could not reach (address):21324", log.Scrub("could not reach 192.0.2.17:21324"));
            Check.Equal("a Windows user folder", @"C:\Users\(user)\AppData\file.json", log.Scrub(@"C:\Users\Some One\AppData\file.json"));
            Check.Equal("a Linux home folder", "/home/(user)/pfx/drive_c", log.Scrub("/home/someone/pfx/drive_c"));
            log.Hide(new[] { "strip.example", "strip.example.local", "", null });
            Check.Equal("a device's host name, however it is written", "no answer from (hidden) or (hidden)",
                log.Scrub("no answer from Strip.Example.local or strip.example"));
            Check.Equal("ordinary text stays as it is", "flag=Yellow version 0.15.0", log.Scrub("flag=Yellow version 0.15.0"));
        }

        private static void Describing()
        {
            Check.Group("Debug log: what a report says");
            WledSettings settings = new WledSettings();
            settings.Devices = new System.Collections.Generic.List<WledDeviceSettings>();
            WledDeviceSettings device = new WledDeviceSettings();
            device.Host = "192.0.2.1";
            device.Name = "Desk strip";
            device.LedCount = 100;
            settings.Devices.Add(device);
            settings.Normalize();
            SegmentSettings segment = device.Segments[0];
            segment.Name = "Top of the monitor";
            segment.Length = 64;
            segment.MatrixWidth = 8;
            segment.MatrixHeight = 8;
            segment.MatrixZigZag = true;
            segment.ShowGear = true;

            string setup = string.Join("\n", DebugLog.Setup(settings));
            Check.That("the device by its place in the list, with its size", setup.Contains("device 1: on, 100 LEDs"));
            Check.That("the segment with its range, its matrix and what it shows",
                setup.Contains("segment 1: LEDs 0 to 63, matrix 8 x 8 zig-zag") && setup.Contains("shows: Flags Gear"));
            Check.That("no address and no names", !setup.Contains("192.0.2.1") && !setup.Contains("Desk") && !setup.Contains("monitor"));

            segment.MatrixHeight = 9;
            Check.That("a matrix that does not fit is called out",
                string.Join("\n", DebugLog.Setup(settings)).Contains("matrix 8 x 9 does not fit: treated as a strip"));

            Telemetry telemetry = new Telemetry();
            telemetry.GameName = "Game";
            telemetry.GameRunning = true;
            telemetry.Gear = "3";
            string game = DebugLog.Describe(telemetry);
            Check.That("which values the game fills", game.Contains("game 'Game'") && game.Contains("session=yes") && game.Contains("gear=yes") && game.Contains("tyres=no"));
        }
    }
}

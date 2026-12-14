// Writes out what the plugin draws for each feature, frame by frame, for the pictures
// in the README. It presses the same Test buttons as the settings screen, against a
// strip and a panel that exist only in memory, and prints every frame as text.
// draw.py turns that text into the images. Run both with ./pictures.sh.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using WledForSimHub;

namespace WledForSimHub.Pictures
{
    /// <summary>Stands in for the network: keeps the last frame the Renderer sent.</summary>
    internal sealed class Catcher : IStripSender
    {
        public byte[] Last;

        public bool SendFrame(WledDeviceSettings device, byte[] rgb, int ledCount, byte timeoutSeconds)
        {
            Last = (byte[])rgb.Clone();
            return true;
        }

        public void Release(WledDeviceSettings device)
        {
            Last = null;
        }
    }

    /// <summary>One press of a Test button.</summary>
    internal sealed class Step
    {
        public readonly TestKind Kind;
        public readonly TrackFlag Flag;
        public readonly int DurationMs;

        public Step(TestKind kind, int durationMs) : this(kind, TrackFlag.None, durationMs) { }

        public Step(TestKind kind, TrackFlag flag, int durationMs)
        {
            Kind = kind;
            Flag = flag;
            DurationMs = durationMs;
        }
    }

    internal static class Program
    {
        private const int StripLeds = 30;
        private const int PanelSide = 16;
        private const int FrameMs = 50;
        /// <summary>Panels have many more LEDs, so half the frames keep their pictures small.</summary>
        private const int PanelFrameMs = 100;
        private const int TestMs = 4000;
        private const int ShortMs = 2000;
        private const int TrackerMs = 10000;
        /// <summary>A moment well after start, as in the tests.</summary>
        private const int T0 = 10000;

        private static TextWriter _out;

        private static int Main(string[] args)
        {
            if (args.Length != 1)
            {
                Console.Error.WriteLine("usage: Frames.exe <output file>");
                return 1;
            }
            using (_out = new StreamWriter(args[0], false, new UTF8Encoding(false)))
            {
                Strips();
                Effects();
                Panels();
            }
            return 0;
        }

        private static void Strips()
        {
            Strip("flags", null,
                new Step(TestKind.Flag, TrackFlag.Green, ShortMs), new Step(TestKind.Flag, TrackFlag.Yellow, ShortMs),
                new Step(TestKind.Flag, TrackFlag.Blue, ShortMs), new Step(TestKind.Flag, TrackFlag.White, ShortMs),
                new Step(TestKind.Flag, TrackFlag.Orange, ShortMs), new Step(TestKind.Flag, TrackFlag.Black, ShortMs),
                new Step(TestKind.Flag, TrackFlag.Checkered, ShortMs));
            Strip("pit-limiter", null, new Step(TestKind.PitLimiter, ShortMs));
            Strip("start-lights", null, new Step(TestKind.StartLights, TestMs));
            Strip("impact", null, new Step(TestKind.Impact, ShortMs));
            Strip("lap-result", null, new Step(TestKind.LapSessionBest, ShortMs), new Step(TestKind.LapAllTimeBest, ShortMs));
            Strip("rev-lights", null, new Step(TestKind.RevLights, TestMs));
            Strip("assists", null, new Step(TestKind.Abs, ShortMs), new Step(TestKind.Tc, ShortMs));
            Strip("spotter", null, new Step(TestKind.SpotterLeft, ShortMs), new Step(TestKind.SpotterRight, ShortMs));
            Strip("drs", null, new Step(TestKind.DrsAvailable, ShortMs), new Step(TestKind.DrsActive, ShortMs), new Step(TestKind.PushToPass, ShortMs));
            Strip("fuel", null, new Step(TestKind.Fuel, ShortMs));
            Strip("tracker", null, new Step(TestKind.Tracker, TrackerMs));
            Strip("delta", null, new Step(TestKind.Delta, TestMs));
            Strip("gap", null, new Step(TestKind.Gap, TestMs));
            Strip("sectors", null, new Step(TestKind.Sectors, TestMs));
            Strip("pedals", null, new Step(TestKind.Pedals, TestMs));
            Strip("wheel-slip", null, new Step(TestKind.WheelLock, ShortMs), new Step(TestKind.WheelSpin, ShortMs));
            Strip("g-ball", null, new Step(TestKind.GBall, TestMs));
            Strip("speed", null, new Step(TestKind.Speed, TestMs));
            Strip("idle", null, new Step(TestKind.Idle, ShortMs));
        }

        /// <summary>The seven effects, each on a yellow flag; blue as the second colour where one shows.</summary>
        private static void Effects()
        {
            foreach (FlagEffect effect in WledSettings.AllEffects)
            {
                if (effect == FlagEffect.Unset) continue;
                bool twoColours = effect == FlagEffect.Alternate || effect == FlagEffect.Checkered || effect == FlagEffect.Strobe;
                FlagEffect chosen = effect;
                Strip("effect-" + effect.ToString().ToLowerInvariant(),
                    delegate(WledSettings settings)
                    {
                        FlagSettings yellow = settings.Find(TrackFlag.Yellow);
                        yellow.Effect = chosen;
                        yellow.Color2 = twoColours ? "#0000FF" : "#000000";
                    },
                    new Step(TestKind.Flag, TrackFlag.Yellow, ShortMs));
            }
        }

        /// <summary>The matrix displays, each on a few panel sizes: columns x rows.</summary>
        private static void Panels()
        {
            int[][] gearSizes = { new[] { 3, 6 }, new[] { 5, 8 }, new[] { 8, 8 }, new[] { 16, 16 }, new[] { 32, 8 } };
            int[][] carSizes = { new[] { 8, 8 }, new[] { 16, 16 }, new[] { 32, 8 } };
            int[][] spotterSizes = { new[] { 8, 8 }, new[] { 16, 16 }, new[] { 32, 8 } };
            int[][] flagSizes = { new[] { 8, 8 }, new[] { 16, 16 }, new[] { 32, 8 } };

            foreach (int[] size in gearSizes) Panel("matrix-gear", size, new Step(TestKind.Gear, 2 * TestMs));
            foreach (int[] size in carSizes) Panel("matrix-car", size, new Step(TestKind.Tyres, TestMs), new Step(TestKind.Damage, TestMs));
            foreach (int[] size in spotterSizes) Panel("matrix-spotter", size, new Step(TestKind.SpotterLeft, TestMs), new Step(TestKind.SpotterRight, TestMs));
            foreach (int[] size in flagSizes) Panel("matrix-checkered", size, new Step(TestKind.Flag, TrackFlag.Checkered, ShortMs));
            Panel("matrix-rev-lights", new[] { PanelSide, PanelSide }, new Step(TestKind.RevLights, TestMs));
        }

        private static void Strip(string name, Action<WledSettings> change, params Step[] steps)
        {
            Record(name, StripLeds, 0, FrameMs, change, steps);
        }

        /// <summary>Records a panel; the picture is named after it and its size, as in "matrix-gear-8x8".</summary>
        private static void Panel(string name, int[] size, params Step[] steps)
        {
            Record(name + "-" + size[0] + "x" + size[1], size[0], size[1], PanelFrameMs, null, steps);
        }

        /// <param name="height">Rows of a panel, or 0 for a strip.</param>
        private static void Record(string name, int width, int height, int frameMs, Action<WledSettings> change, Step[] steps)
        {
            int leds = width * Math.Max(1, height);
            WledSettings settings = new WledSettings();
            WledDeviceSettings device = new WledDeviceSettings();
            device.Host = "192.0.2.1";
            device.LedCount = leds;
            settings.Devices = new List<WledDeviceSettings>();
            settings.Devices.Add(device);
            settings.Normalize();
            SegmentSettings segment = device.Segments[0];
            foreach (Feature feature in Enum.GetValues(typeof(Feature))) segment.SetShows(feature, true);
            if (height > 0)
            {
                segment.MatrixWidth = width;
                segment.MatrixHeight = height;
            }
            if (change != null) change(settings);

            Catcher sent = new Catcher();
            Renderer renderer = new Renderer(settings, new object(), sent);
            List<string> frames = new List<string>();
            int now = T0;
            foreach (Step step in steps)
            {
                renderer.Preview.Start(step.Kind, step.Flag, step.DurationMs, now);
                for (int until = now + step.DurationMs; now < until; now += frameMs)
                {
                    renderer.Tick(now);
                    frames.Add(Hex(sent.Last, leds));
                }
            }

            _out.WriteLine("picture {0} {1} {2} {3} {4}", name, width, height, frameMs, frames.Count);
            foreach (string frame in frames) _out.WriteLine(frame);
            Console.WriteLine("  {0}: {1} frames", name, frames.Count);
        }

        private static string Hex(byte[] frame, int leds)
        {
            StringBuilder text = new StringBuilder(leds * 6);
            for (int i = 0; i < leds * 3; i++)
            {
                text.Append((frame != null && i < frame.Length ? frame[i] : (byte)0).ToString("X2"));
            }
            return text.ToString();
        }
    }
}

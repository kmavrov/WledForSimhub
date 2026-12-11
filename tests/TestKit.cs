// A very small test framework, so the tests need nothing but the C# compiler.

using System;
using System.Collections.Generic;
using System.Text;
using WledForSimHub;

namespace WledForSimHub.Tests
{
    public static class Check
    {
        public static int Failures;
        public static int Passed;
        private static string _group = "";

        public static void Group(string name)
        {
            _group = name;
            Console.WriteLine();
            Console.WriteLine(name);
        }

        public static void That(string what, bool ok)
        {
            if (ok) Passed++; else Failures++;
            Console.WriteLine("  " + (ok ? "ok    " : "FAILED") + " " + what);
        }

        public static void Equal(string what, string expected, string actual)
        {
            bool ok = expected == actual;
            That(what, ok);
            if (!ok)
            {
                Console.WriteLine("           expected: " + expected);
                Console.WriteLine("           actual:   " + actual);
            }
        }
    }

    /// <summary>Stands in for the network: remembers what the Renderer sent.</summary>
    public sealed class FakeSender : IStripSender
    {
        public readonly List<byte[]> Frames = new List<byte[]>();
        public readonly List<WledDeviceSettings> FrameTargets = new List<WledDeviceSettings>();
        public readonly List<WledDeviceSettings> Releases = new List<WledDeviceSettings>();

        public bool SendFrame(WledDeviceSettings device, byte[] rgb, int ledCount, byte timeoutSeconds)
        {
            Frames.Add((byte[])rgb.Clone());
            FrameTargets.Add(device);
            return true;
        }

        public void Release(WledDeviceSettings device)
        {
            Releases.Add(device);
        }

        public byte[] Last
        {
            get { return Frames.Count > 0 ? Frames[Frames.Count - 1] : null; }
        }

        public void Clear()
        {
            Frames.Clear();
            FrameTargets.Clear();
            Releases.Clear();
        }
    }

    public static class Picture
    {
        /// <summary>
        /// One character per LED, from a legend of "RRGGBB=c" entries. Dark is '.',
        /// a colour not in the legend is '?'.
        /// </summary>
        public static string Of(byte[] frame, params string[] legend)
        {
            if (frame == null) return "(none)";
            StringBuilder text = new StringBuilder();
            for (int i = 0; i < frame.Length / 3; i++)
            {
                string hex = frame[i * 3].ToString("X2") + frame[i * 3 + 1].ToString("X2") + frame[i * 3 + 2].ToString("X2");
                char c = hex == "000000" ? '.' : '?';
                foreach (string entry in legend)
                {
                    if (entry.StartsWith(hex + "=", StringComparison.OrdinalIgnoreCase)) c = entry[entry.Length - 1];
                }
                text.Append(c);
            }
            return text.ToString();
        }

        public static string Hex(byte[] frame, int led)
        {
            return frame[led * 3].ToString("X2") + frame[led * 3 + 1].ToString("X2") + frame[led * 3 + 2].ToString("X2");
        }
    }
}

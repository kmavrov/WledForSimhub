// The grid of a matrix segment: which LED sits where for each way a panel can be
// wired, and the pictures that are made for a grid.

using System.Text;
using WledForSimHub;

namespace WledForSimHub.Tests
{
    public static class MatrixTests
    {
        public static void Run()
        {
            Wiring();
            Pictures();
            Gear();
            CarAndSpotter();
        }

        private static readonly string[] Legend = { "FF0000=r", "00FF00=g", "0000FF=b", "FFFFFF=w", "202020=d" };
        private static readonly byte[] White = { 255, 255, 255 }, Red = { 255, 0, 0 }, Blue = { 0, 0, 255 };

        /// <summary>A matrix picture as text, its rows from the top separated by '/'.</summary>
        private static string Rows(byte[] cells, int width)
        {
            string picture = Picture.Of(cells, Legend);
            StringBuilder text = new StringBuilder();
            for (int start = 0; start < picture.Length; start += width)
            {
                if (start > 0) text.Append('/');
                text.Append(picture, start, width);
            }
            return text.ToString();
        }

        private static void Gear()
        {
            Check.Group("Matrix: gear indicator and checkered flag");
            GearSettings gear = new GearSettings();
            RevLightSettings rev = new RevLightSettings();
            Check.Equal("the gear under a one-row rev bar, dark below the first rev light",
                "...../..w../.ww../..w../..w../..w../..w../.www.", Rows(MatrixEffects.Gear(gear, rev, "1", 0, 0, 5, 8), 5));
            Check.Equal("at the shift point the bar flashes and the gear takes the shift colour",
                "bbbbb/..b../.bb../..b../..b../..b../..b../.bbb.", Rows(MatrixEffects.Gear(gear, rev, "1", 1.0, 0, 5, 8), 5));
            Check.Equal("part way up the revs, part of the bar is lit",
                "gg...", Rows(MatrixEffects.Gear(gear, rev, "1", 0.835, 0, 5, 8), 5).Substring(0, 5));
            Check.Equal("twice the room, twice the size",
                "..ww", Rows(MatrixEffects.Gear(gear, rev, "1", 0, 0, 10, 16), 10).Substring(24, 4));
            string tall = Rows(MatrixEffects.Gear(gear, rev, "1", 0.835, 0, 16, 16), 16);
            Check.That("a gear that would touch a two-row bar takes one of its rows as a gap",
                tall.Substring(0, 2) == "gg" && tall.Substring(17, 16) == "................" && tall.Substring(34, 16).IndexOf('w') >= 0);
            Check.Equal("a spare row goes between the bar and the gear",
                ".../.../.w./ww./.w./.w./www", Rows(MatrixEffects.Gear(gear, rev, "1", 0, 0, 3, 7), 3));
            gear.ShowRevBar = false;
            Check.Equal("a small panel gets small letters, and no bar when that is switched off",
                "w.w/www/www/www/w.w", Rows(MatrixEffects.Gear(gear, rev, "n", 0, 0, 3, 5), 3));
            Check.Equal("reverse", "ww./w.w/ww./w.w/w.w", Rows(MatrixEffects.Gear(gear, rev, "R", 0, 0, 3, 5), 3));
            Check.Equal("a panel too small for any letter stays dark", "../..", Rows(MatrixEffects.Gear(gear, rev, "1", 0, 0, 2, 2), 2));
            Check.Equal("a gear that is no digit, R or N draws nothing", ".../.../.../.../...", Rows(MatrixEffects.Gear(gear, rev, "?", 0, 0, 3, 5), 3));

            Check.Equal("a checkered flag is squares in both directions",
                "wrwr/rwrw/wrwr/rwrw", Rows(MatrixEffects.Checkered(White, Red, 0, 500, 4, 4), 4));
            Check.Equal("which swap places every interval",
                "rwrw/wrwr/rwrw/wrwr", Rows(MatrixEffects.Checkered(White, Red, 500, 500, 4, 4), 4));
            Check.Equal("larger squares on a larger panel",
                "wwrrwwrr/wwrrwwrr/rrwwrrww", Rows(MatrixEffects.Checkered(White, Red, 0, 500, 8, 8), 8).Substring(0, 26));
        }

        private static void CarAndSpotter()
        {
            Check.Group("Matrix: tyres, damage and the spotter's view from above");
            TyreSettings tyres = new TyreSettings();
            DamageSettings damage = new DamageSettings();
            double[] remaining = { 100, 40, 10, 100 };
            Check.Equal("a tyre in each corner, new ones green and worn ones red, the body between them",
                "ggddddrr/ggddddrr/..dddd../..dddd../rrddddgg/rrddddgg", Rows(MatrixEffects.Car(tyres, remaining, damage, 0, 8, 6), 8));
            Check.Equal("a wreck has a red body", "..rrrr..", Rows(MatrixEffects.Car(tyres, null, damage, 1, 8, 6), 8).Substring(0, 8));
            Check.Equal("tyres alone", "gg....rr", Rows(MatrixEffects.Car(tyres, remaining, damage, -1, 8, 6), 8).Substring(0, 8));
            byte[] half = MatrixEffects.Car(tyres, new double[] { 70, 100, 100, 100 }, damage, -1, 8, 6);
            Check.Equal("a half-worn tyre is half way between the colours", "808000", Picture.Hex(half, 0));

            Check.Equal("you in the middle, a car ahead on the left and one behind on the right",
                "r..../r.w../..w.b/....b", Rows(MatrixEffects.Radar(true, 1, Red, true, -1, Blue, 5, 4), 5));
            Check.Equal("a car level with you sits beside you",
                "...../r.w../r.w../.....", Rows(MatrixEffects.Radar(true, 0, Red, false, 0, Blue, 5, 4), 5));

            Check.That("straight ahead at half the range is half way up", System.Math.Abs(MatrixEffects.RadarForward(3, 0, 6) - 0.5) < 1e-9);
            Check.That("straight behind is the same the other way", System.Math.Abs(MatrixEffects.RadarForward(3, 180, 6) + 0.5) < 1e-9);
            Check.That("exactly beside is level", System.Math.Abs(MatrixEffects.RadarForward(3, 90, 6)) < 1e-9);
            Check.That("beyond the range it stays at the edge", MatrixEffects.RadarForward(60, 0, 6) == 1);
            Check.That("no distance from the game means level", MatrixEffects.RadarForward(0, 0, 6) == 0);
        }

        private static SegmentSettings Grid(int width, int height)
        {
            SegmentSettings segment = new SegmentSettings();
            segment.MatrixWidth = width;
            segment.MatrixHeight = height;
            return segment;
        }

        /// <summary>The LED numbers of a grid as text, row by row from the top: "012/345".</summary>
        private static string Map(SegmentSettings segment)
        {
            StringBuilder text = new StringBuilder();
            for (int y = 0; y < segment.MatrixHeight; y++)
            {
                if (y > 0) text.Append('/');
                for (int x = 0; x < segment.MatrixWidth; x++)
                {
                    text.Append(Matrix.LedOf(x, y, segment));
                }
            }
            return text.ToString();
        }

        private static void Wiring()
        {
            Check.Group("Matrix: which LED sits where (3 columns, 2 rows)");
            SegmentSettings segment = Grid(3, 2);
            Check.Equal("no options: rows from the top, left to right, as WLED presents a 2D panel", "012/345", Map(segment));

            segment.MatrixZigZag = true;
            Check.Equal("zig-zag: every second row runs back", "012/543", Map(segment));

            segment = Grid(3, 2);
            segment.MatrixFromRight = true;
            Check.Equal("from the right", "210/543", Map(segment));

            segment = Grid(3, 2);
            segment.MatrixFromBottom = true;
            Check.Equal("from the bottom", "345/012", Map(segment));

            segment = Grid(3, 2);
            segment.MatrixColumns = true;
            Check.Equal("in columns", "024/135", Map(segment));

            segment.MatrixZigZag = true;
            Check.Equal("in columns, zig-zag", "034/125", Map(segment));

            segment.MatrixFromRight = true;
            segment.MatrixFromBottom = true;
            Check.Equal("in columns, zig-zag, from the bottom right", "521/430", Map(segment));

            bool[] used = new bool[12];
            SegmentSettings large = Grid(4, 3);
            large.MatrixZigZag = true;
            large.MatrixColumns = true;
            large.MatrixFromBottom = true;
            bool once = true;
            for (int y = 0; y < 3; y++)
            {
                for (int x = 0; x < 4; x++)
                {
                    int led = Matrix.LedOf(x, y, large);
                    once &= led >= 0 && led < 12 && !used[led];
                    if (led >= 0 && led < 12) used[led] = true;
                }
            }
            Check.That("every cell gets an LED of its own, inside the grid", once);
        }

        private static void Pictures()
        {
            Check.Group("Matrix: pictures (r red, g green, b blue, w white)");
            string[] legend = { "FF0000=r", "00FF00=g", "0000FF=b", "FFFFFF=w" };
            byte[] line = { 255, 0, 0, 0, 255, 0, 0, 0, 255 };
            Check.Equal("a line becomes columns", "rgbrgb", Picture.Of(Matrix.FromLine(line, 3, 2, false), legend));
            Check.Equal("mirrored, its first LED is on the right", "bgrbgr", Picture.Of(Matrix.FromLine(line, 3, 2, true), legend));
            Check.Equal("the Identify picture: green top, red left, white corner", "wggr..r..",
                Picture.Of(Matrix.Orientation(3, 3), legend));

            SegmentSettings segment = Grid(3, 2);
            segment.MatrixZigZag = true;
            Check.Equal("wiring puts each cell at its LED", "rgbbgr",
                Picture.Of(Matrix.Wire(Matrix.FromLine(line, 3, 2, false), segment), legend));
        }
    }
}

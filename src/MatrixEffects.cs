// The pictures that only a matrix segment can show: the gear with shift lights, a
// checkered flag, the car's tyres and damage, and the spotter as a view from above.
//
// A picture is drawn as cells, 3 bytes each, row by row from the top left; Matrix.cs
// puts them on the panel. Like Effects.cs this file is pure: same inputs, same
// picture.

using System;

namespace WledForSimHub
{
    public static class MatrixEffects
    {
        /// <summary>Position of each tyre in the arrays of tyre values: front left, front right, rear left, rear right.</summary>
        public const int TyreCount = 4;

        /// <summary>A checkered flag has about this many squares along the shorter side of the panel.</summary>
        private const int CheckerSquares = 4;
        /// <summary>The rev bar over the gear takes one row for every this many rows of the panel.</summary>
        private const int RowsPerBarRow = 8;
        /// <summary>A tyre takes a quarter of the panel's width and a third of its height.</summary>
        private const int TyresAcross = 4, TyresDown = 3;
        /// <summary>A car on the spotter view is a fifth of the panel wide and half of it tall.</summary>
        private const int CarsAcross = 5, CarsDown = 2;
        private static readonly byte[] OwnCarColor = { 255, 255, 255 };

        // ------------------------------------------------------------------ glyphs

        private const int LargeWidth = 5, LargeHeight = 7, SmallWidth = 3, SmallHeight = 5;
        private const string GlyphOrder = "0123456789RN";

        /// <summary>Glyphs of 5 by 7, rows separated by '/', in the order of GlyphOrder.</summary>
        private static readonly string[] LargeGlyphs =
        {
            ".###./#...#/#..##/#.#.#/##..#/#...#/.###.",
            "..#../.##../..#../..#../..#../..#../.###.",
            ".###./#...#/....#/...#./..#../.#.../#####",
            ".###./#...#/....#/..##./....#/#...#/.###.",
            "...#./..##./.#.#./#..#./#####/...#./...#.",
            "#####/#..../####./....#/....#/#...#/.###.",
            ".###./#..../#..../####./#...#/#...#/.###.",
            "#####/....#/...#./..#../..#../..#../..#..",
            ".###./#...#/#...#/.###./#...#/#...#/.###.",
            ".###./#...#/#...#/.####/....#/....#/.###.",
            "####./#...#/#...#/####./#.#../#..#./#...#",
            "#...#/##..#/#.#.#/#.#.#/#.#.#/#..##/#...#"
        };

        /// <summary>The same glyphs at 3 by 5, for panels too small for the large ones.</summary>
        private static readonly string[] SmallGlyphs =
        {
            "###/#.#/#.#/#.#/###",
            ".#./##./.#./.#./###",
            "###/..#/###/#../###",
            "###/..#/###/..#/###",
            "#.#/#.#/###/..#/..#",
            "###/#../###/..#/###",
            "###/#../###/#.#/###",
            "###/..#/..#/.#./.#.",
            "###/#.#/###/#.#/###",
            "###/#.#/###/..#/###",
            "##./#.#/##./#.#/#.#",
            "#.#/###/###/###/#.#"
        };

        // ------------------------------------------------------------------ pictures

        /// <summary>A checkered flag: squares of two colours that swap places every interval.</summary>
        public static byte[] Checkered(byte[] a, byte[] b, int elapsedMs, int tempoMs, int width, int height)
        {
            byte[] cells = new byte[width * height * 3];
            int square = Math.Max(1, Math.Min(width, height) / CheckerSquares);
            int phase = elapsedMs / Math.Max(1, tempoMs);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Set(cells, width, x, y, ((x / square + y / square + phase) & 1) == 0 ? a : b);
                }
            }
            return cells;
        }

        /// <summary>
        /// The gear, as large as fits, under a bar of rev lights. At the shift point the
        /// gear takes the shift colour.
        /// </summary>
        /// <param name="text">The gear as the game names it: a digit, R or N.</param>
        /// <param name="revRatio">RPM divided by the redline, or 0 when unknown.</param>
        public static byte[] Gear(GearSettings gear, RevLightSettings rev, string text, double revRatio, int nowMs, int width, int height)
        {
            byte[] cells = new byte[width * height * 3];
            int barRows = gear.ShowRevBar ? Math.Max(1, height / RowsPerBarRow) : 0;
            // A gear that fills everything below the bar would touch it. A bar of more
            // than one row gives one up, and the gear is drawn one row further down.
            if (barRows > 1 && GlyphHeight(width, height - barRows) == height - barRows) barRows--;
            if (barRows > 0)
            {
                byte[] bar = new byte[width * 3];
                Effects.RenderRev(rev, revRatio, nowMs, width, bar);
                for (int y = 0; y < barRows; y++)
                {
                    Array.Copy(bar, 0, cells, y * width * 3, bar.Length);
                }
            }
            byte[] color = Effects.Parse(Effects.ShiftDue(rev, revRatio) ? gear.ShiftColor : gear.Color);
            DrawGlyph(cells, width, height, text, barRows, color);
            return cells;
        }

        /// <summary>
        /// The car from above: a tyre in each corner, coloured by how worn it is, and the
        /// body between them, coloured by damage. Either part can be left out.
        /// </summary>
        /// <param name="remaining">Tread left on each tyre in percent (100 = new), or null to leave the tyres out.</param>
        /// <param name="damageLevel">Damage from 0 (none) to 1, or a negative number to leave the body out.</param>
        public static byte[] Car(TyreSettings tyres, double[] remaining, DamageSettings damage, double damageLevel, int width, int height)
        {
            byte[] cells = new byte[width * height * 3];
            int tyreWidth = Math.Max(1, width / TyresAcross), tyreHeight = Math.Max(1, height / TyresDown);
            if (damageLevel >= 0)
            {
                byte[] body = Effects.Mix(Effects.Parse(damage.OkColor), Effects.Parse(damage.DamagedColor), Numbers.Clamp01(damageLevel));
                FillRect(cells, width, height, tyreWidth, 0, width - 2 * tyreWidth, height, body);
            }
            if (remaining != null)
            {
                byte[] good = Effects.Parse(tyres.GoodColor), worn = Effects.Parse(tyres.WornColor);
                for (int tyre = 0; tyre < TyreCount; tyre++)
                {
                    bool right = tyre % 2 == 1, rear = tyre >= 2;
                    double wear = Numbers.Clamp01((100 - remaining[tyre]) / Math.Max(1, 100 - tyres.WornPercent));
                    FillRect(cells, width, height, right ? width - tyreWidth : 0, rear ? height - tyreHeight : 0,
                        tyreWidth, tyreHeight, Effects.Mix(good, worn, wear));
                }
            }
            return cells;
        }

        /// <summary>
        /// The spotter from above: your car in the middle, and a car alongside on its
        /// side of the panel, further up when it is ahead and further down when behind.
        /// </summary>
        /// <param name="leftForward">Where the car on the left is, from -1 (a car length behind) to 1 (ahead); ignored without one.</param>
        public static byte[] Radar(bool left, double leftForward, byte[] leftColor, bool right, double rightForward, byte[] rightColor,
            int width, int height)
        {
            byte[] cells = new byte[width * height * 3];
            int carWidth = Math.Max(1, width / CarsAcross), carHeight = Math.Max(1, height / CarsDown);
            int middle = (height - carHeight) / 2;
            FillRect(cells, width, height, (width - carWidth) / 2, middle, carWidth, carHeight, OwnCarColor);
            if (left) FillRect(cells, width, height, 0, RadarRow(leftForward, middle), carWidth, carHeight, leftColor);
            if (right) FillRect(cells, width, height, width - carWidth, RadarRow(rightForward, middle), carWidth, carHeight, rightColor);
            return cells;
        }

        /// <summary>
        /// How far ahead a car alongside is, from -1 to 1, taking the angle as the
        /// direction to it in degrees with 0 straight ahead.
        /// </summary>
        /// <param name="range">The distance that puts the car at the edge of the panel.</param>
        public static double RadarForward(double distance, double angleDegrees, double range)
        {
            if (distance <= 0 || range <= 0) return 0;
            return Numbers.Clamp(Math.Cos(angleDegrees * Math.PI / 180) * distance / range, -1, 1);
        }

        /// <summary>Top row of a car on the spotter view: the middle row moved up for a car ahead.</summary>
        private static int RadarRow(double forward, int middle)
        {
            return middle - (int)Math.Round(Numbers.Clamp(forward, -1, 1) * middle);
        }

        // ------------------------------------------------------------------ drawing

        /// <summary>Which character size fits in the given room, and how many times enlarged. A scale of 0 means none fits.</summary>
        private static void FitGlyph(int width, int room, out bool large, out int scale)
        {
            large = width >= LargeWidth && room >= LargeHeight;
            scale = Math.Max(0, Math.Min(width / (large ? LargeWidth : SmallWidth), room / (large ? LargeHeight : SmallHeight)));
        }

        /// <summary>How many rows a character takes when drawn in the given room; 0 when none fits.</summary>
        private static int GlyphHeight(int width, int room)
        {
            bool large;
            int scale;
            FitGlyph(width, room, out large, out scale);
            return (large ? LargeHeight : SmallHeight) * scale;
        }

        /// <summary>
        /// Draws one character, as large as fits below the given row and centred there.
        /// A spare row that cannot be shared goes above it, away from what is drawn at
        /// the top. Unknown characters draw nothing.
        /// </summary>
        private static void DrawGlyph(byte[] cells, int width, int height, string text, int top, byte[] color)
        {
            int index = string.IsNullOrEmpty(text) ? -1 : GlyphOrder.IndexOf(char.ToUpperInvariant(text[0]));
            if (index < 0) return;

            int room = height - top, scale;
            bool large;
            FitGlyph(width, room, out large, out scale);
            if (scale < 1) return;

            int glyphWidth = large ? LargeWidth : SmallWidth, glyphHeight = large ? LargeHeight : SmallHeight;
            string[] rows = (large ? LargeGlyphs : SmallGlyphs)[index].Split('/');
            int left = (width - glyphWidth * scale) / 2, first = top + (room - glyphHeight * scale + 1) / 2;
            for (int row = 0; row < glyphHeight; row++)
            {
                for (int column = 0; column < glyphWidth; column++)
                {
                    if (rows[row][column] != '#') continue;
                    FillRect(cells, width, height, left + column * scale, first + row * scale, scale, scale, color);
                }
            }
        }

        /// <summary>Fills a rectangle, leaving out whatever of it lies outside the panel.</summary>
        private static void FillRect(byte[] cells, int width, int height, int x, int y, int rectWidth, int rectHeight, byte[] color)
        {
            for (int row = Math.Max(0, y); row < Math.Min(height, y + rectHeight); row++)
            {
                for (int column = Math.Max(0, x); column < Math.Min(width, x + rectWidth); column++)
                {
                    Set(cells, width, column, row, color);
                }
            }
        }

        private static void Set(byte[] cells, int width, int x, int y, byte[] color)
        {
            Array.Copy(color, 0, cells, (y * width + x) * 3, 3);
        }
    }
}

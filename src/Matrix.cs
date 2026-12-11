// A segment whose LEDs form a grid instead of a line.
//
// A picture for a matrix is drawn as cells: 3 bytes per cell, row by row from the top
// left, whatever way the panel is wired. Wire() then puts each cell at the LED that
// sits there. With no wiring options set, that order is the one WLED presents for a
// panel set up in its own 2D configuration: rows from the top, each left to right.
//
// Pure, like Effects: same inputs, same picture.

using System;

namespace WledForSimHub
{
    public static class Matrix
    {
        /// <summary>The longest side a matrix may have.</summary>
        public const int MaxSide = 128;

        private static readonly byte[] TopColor = { 0, 255, 0 };
        private static readonly byte[] LeftColor = { 255, 0, 0 };
        private static readonly byte[] CornerColor = { 255, 255, 255 };

        /// <summary>The LED, counted from the segment's first, that sits at column x of row y (both from 0, from the top left).</summary>
        public static int LedOf(int x, int y, SegmentSettings segment)
        {
            int width = segment.MatrixWidth;
            int height = segment.MatrixHeight;
            int column = segment.MatrixFromRight ? width - 1 - x : x;
            int row = segment.MatrixFromBottom ? height - 1 - y : y;
            if (segment.MatrixColumns)
            {
                if (segment.MatrixZigZag && column % 2 == 1) row = height - 1 - row;
                return column * height + row;
            }
            if (segment.MatrixZigZag && row % 2 == 1) column = width - 1 - column;
            return row * width + column;
        }

        /// <summary>Cells in the order the LEDs are wired: the picture to place on the strip.</summary>
        public static byte[] Wire(byte[] cells, SegmentSettings segment)
        {
            int width = segment.MatrixWidth;
            byte[] wired = new byte[cells.Length];
            for (int y = 0; y < segment.MatrixHeight; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Array.Copy(cells, (y * width + x) * 3, wired, LedOf(x, y, segment) * 3, 3);
                }
            }
            return wired;
        }

        /// <summary>
        /// A picture drawn for a line, shown on a matrix: every LED of the line becomes a
        /// column. This is how a matrix shows the features that are drawn for strips.
        /// </summary>
        /// <param name="line">One LED per column of the matrix.</param>
        /// <param name="mirrored">Put the line's first LED on the right.</param>
        public static byte[] FromLine(byte[] line, int width, int height, bool mirrored)
        {
            byte[] cells = new byte[width * height * 3];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Array.Copy(line, (mirrored ? width - 1 - x : x) * 3, cells, (y * width + x) * 3, 3);
                }
            }
            return cells;
        }

        /// <summary>
        /// The picture Identify shows on a matrix: a green top row, a red left column and
        /// a white top left corner. Anything else on the panel means the wiring options
        /// do not match it.
        /// </summary>
        public static byte[] Orientation(int width, int height)
        {
            byte[] cells = new byte[width * height * 3];
            for (int x = 0; x < width; x++)
            {
                Array.Copy(TopColor, 0, cells, x * 3, 3);
            }
            for (int y = 0; y < height; y++)
            {
                Array.Copy(LeftColor, 0, cells, y * width * 3, 3);
            }
            Array.Copy(CornerColor, 0, cells, 0, 3);
            return cells;
        }
    }
}

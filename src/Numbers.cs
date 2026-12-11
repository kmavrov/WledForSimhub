// Small arithmetic that every layer needs: keeping a number inside a range, and
// telling a usable number from the NaN and infinity that games sometimes report.

using System;

namespace WledForSimHub
{
    public static class Numbers
    {
        public static int Clamp(int value, int min, int max)
        {
            return value < min ? min : (value > max ? max : value);
        }

        public static double Clamp(double value, double min, double max)
        {
            return value < min ? min : (value > max ? max : value);
        }

        /// <summary>Forces a fraction into 0 to 1.</summary>
        public static double Clamp01(double value)
        {
            return Clamp(value, 0.0, 1.0);
        }

        /// <summary>True for an ordinary number: not NaN and not infinite.</summary>
        public static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        /// <summary>True when the game gave a value at all and it is an ordinary number.</summary>
        public static bool IsFinite(double? value)
        {
            return value.HasValue && IsFinite(value.Value);
        }

        /// <summary>The value when it is an ordinary number, otherwise the fallback.</summary>
        public static double FiniteOr(double value, double fallback)
        {
            return IsFinite(value) ? value : fallback;
        }
    }
}

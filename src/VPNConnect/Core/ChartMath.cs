using System;

namespace VPNConnect.Core
{
    /// <summary>
    /// Pure geometry for the sweeping traffic chart, same math as the Android and Mac apps.
    /// Positions are fractions of the chart width, 0 = left, 1 = right.
    /// </summary>
    public static class ChartMath
    {
        public const double SpanSecs = 60;
        /// <summary>The right edge shows this long ago, so a bar's height is known before it slides out from under the edge.</summary>
        public const double DelaySecs = 1.3;
        public const double MaxGain = 1.16;
        const double LensAmount = 0.18;

        public static double Smooth(double v)
        {
            var t = Math.Min(Math.Max(v, 0), 1);
            return t * t * (3 - 2 * t);
        }

        /// <summary>Where the moment <paramref name="t"/> sits across the chart when <paramref name="edge"/> is the moment at the right edge.</summary>
        public static double Position(DateTime t, DateTime edge) => 1 - (edge - t).TotalSeconds / SpanSecs;

        /// <summary>Mild fish-eye: both ends stay put, the middle is spread out and the sides squeezed to match.</summary>
        public static double Lens(double f)
        {
            var u = 2 * f - 1;
            return (u + LensAmount * Math.Sin(Math.PI * u) / Math.PI + 1) / 2;
        }

        /// <summary>Height gain that goes with <see cref="Lens"/>: 1 at the sides, <see cref="MaxGain"/> in the middle.</summary>
        public static double Gain(double f)
        {
            var c = Math.Cos(Math.PI * (Math.Min(Math.Max(f, 0), 1) - 0.5));
            return 1 + (MaxGain - 1) * c * c;
        }

        /// <summary>Bars grow in over the first seconds after the right edge and sink away before the left edge.</summary>
        public static double Envelope(double f) => Smooth((1 - f) * SpanSecs / 2.5) * Smooth(f * SpanSecs / 9);
    }
}

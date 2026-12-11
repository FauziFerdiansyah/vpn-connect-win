using System;
using System.Collections.Generic;
using System.Globalization;

namespace VPNConnect.Core
{
    public sealed class RateSample
    {
        public readonly DateTime Time;
        public readonly double Down;
        public readonly double Up;
        /// <summary>Seconds of traffic this sample covers, so the chart can span it exactly.</summary>
        public readonly double Period;

        public RateSample(DateTime time, double down, double up, double period = 1)
        {
            Time = time;
            Down = down;
            Up = up;
            Period = period;
        }
    }

    /// <summary>Turns OpenVPN's cumulative byte counters into per-second rates and session totals.</summary>
    public sealed class RateSeries
    {
        readonly int capacity;
        readonly List<RateSample> samples = new List<RateSample>();
        bool hasLast;
        DateTime lastTime;
        ulong lastRx, lastTx;

        public RateSeries(int capacity) { this.capacity = capacity; }

        public IList<RateSample> Samples => samples;
        public ulong TotalDown { get; private set; }
        public ulong TotalUp { get; private set; }

        public void Record(ulong rx, ulong tx, DateTime time)
        {
            // Counters restart from zero when OpenVPN renegotiates the link.
            if (hasLast && rx >= lastRx && tx >= lastTx)
            {
                var dt = (time - lastTime).TotalSeconds;
                if (dt > 0)
                {
                    ulong drx = rx - lastRx, dtx = tx - lastTx;
                    TotalDown += drx;
                    TotalUp += dtx;
                    samples.Add(new RateSample(time, drx / dt, dtx / dt, dt));
                    if (samples.Count > capacity) samples.RemoveRange(0, samples.Count - capacity);
                }
            }
            hasLast = true;
            lastTime = time;
            lastRx = rx;
            lastTx = tx;
        }

        public void Reset()
        {
            samples.Clear();
            TotalDown = 0;
            TotalUp = 0;
            hasLast = false;
        }
    }

    public static class Format
    {
        static readonly string[] Units = { "B", "KB", "MB", "GB", "TB" };

        public static string Bytes(ulong n)
        {
            double value = n;
            int i = 0;
            while (value >= 1024 && i < Units.Length - 1)
            {
                value /= 1024;
                i++;
            }
            if (i == 0) return n.ToString(CultureInfo.InvariantCulture) + " B";
            return value.ToString(value >= 100 ? "0" : "0.0", CultureInfo.InvariantCulture) + " " + Units[i];
        }

        public static string Rate(double bytesPerSecond) => Bytes((ulong)Math.Round(Math.Max(bytesPerSecond, 0))) + "/s";

        public static string Clock(int seconds)
        {
            var s = Math.Max(seconds, 0);
            return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}:{2:00}", s / 3600, s / 60 % 60, s % 60);
        }
    }
}

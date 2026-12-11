using System;

namespace VPNConnect.Core
{
    /// <summary>Solid colors shared with the Android and Mac apps (RGB). Background and surface are the ends of the backdrop gradient.</summary>
    public sealed class ThemeTokens
    {
        public uint Background, Surface, Ink, InkMuted, Accent, AccentEnd, AccentStrong, OnAccent, TrackOff, Knob, Danger;

        public static readonly ThemeTokens Light = new ThemeTokens
        {
            Background = 0xFFF7E8, Surface = 0xFFE6B8, Ink = 0x2A1602, InkMuted = 0x5C4426,
            Accent = 0xFF7A00, AccentEnd = 0xFFC400, AccentStrong = 0xD9480F, OnAccent = 0x2A1602,
            TrackOff = 0x8A8076, Knob = 0xFFFFFF, Danger = 0xB32222,
        };

        public static readonly ThemeTokens Dark = new ThemeTokens
        {
            Background = 0x1A0F05, Surface = 0x0B0704, Ink = 0xFFF4E3, InkMuted = 0xC9BBA6,
            Accent = 0xFF7A00, AccentEnd = 0xFFC400, AccentStrong = 0xFF9A3D, OnAccent = 0x2A1602,
            TrackOff = 0x8A8076, Knob = 0xFFFFFF, Danger = 0xFF8787,
        };

        public static double Luminance(uint rgb)
        {
            Func<uint, double> channel = v =>
            {
                var c = (v & 0xFF) / 255.0;
                return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
            };
            return 0.2126 * channel(rgb >> 16) + 0.7152 * channel(rgb >> 8) + 0.0722 * channel(rgb);
        }

        public static double Contrast(uint a, uint b)
        {
            double la = Luminance(a), lb = Luminance(b);
            return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
        }
    }
}

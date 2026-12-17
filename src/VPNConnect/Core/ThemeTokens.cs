using System;
using System.Collections.Generic;

namespace VPNConnect.Core
{
    /// <summary>The accent palette a profile uses; empty or unknown means the default orange brand theme.</summary>
    public enum AccentId { Orange, Blue, Purple, Red, Yellow, Green, Gray }

    /// <summary>Solid colors shared with the Android and Mac apps (RGB). Background and surface are the ends of the backdrop gradient.</summary>
    public sealed class ThemeTokens
    {
        public uint Background, Surface, Ink, InkMuted, Accent, AccentEnd, AccentStrong, OnAccent, TrackOff, Knob, Danger;
        /// <summary>ARGB backdrop glow colors, derived from the accent.</summary>
        public uint[] Blobs;

        public static readonly ThemeTokens Light = new ThemeTokens
        {
            Background = 0xFFF7E8, Surface = 0xFFE6B8, Ink = 0x2A1602, InkMuted = 0x5C4426,
            Accent = 0xFF7A00, AccentEnd = 0xFFC400, AccentStrong = 0xD9480F, OnAccent = 0x2A1602,
            TrackOff = 0x8A8076, Knob = 0xFFFFFF, Danger = 0xB32222,
            Blobs = new uint[] { 0xB3FF8A1F, 0xCCFFD23F, 0x80FFB36B },
        };

        public static readonly ThemeTokens Dark = new ThemeTokens
        {
            Background = 0x1A0F05, Surface = 0x0B0704, Ink = 0xFFF4E3, InkMuted = 0xC9BBA6,
            Accent = 0xFF7A00, AccentEnd = 0xFFC400, AccentStrong = 0xFF9A3D, OnAccent = 0x2A1602,
            TrackOff = 0x8A8076, Knob = 0xFFFFFF, Danger = 0xFF8787,
            Blobs = new uint[] { 0x73FF7A00, 0x40FFB300, 0x59C2410C },
        };

        static readonly Dictionary<string, AccentId> ByName = new Dictionary<string, AccentId>
        {
            { "orange", AccentId.Orange }, { "blue", AccentId.Blue }, { "purple", AccentId.Purple },
            { "red", AccentId.Red }, { "yellow", AccentId.Yellow }, { "green", AccentId.Green }, { "gray", AccentId.Gray },
        };

        public static AccentId ParseAccent(string raw)
        {
            AccentId id;
            return raw != null && ByName.TryGetValue(raw, out id) ? id : AccentId.Orange;
        }

        public static string Name(AccentId id) => id.ToString().ToLowerInvariant();

        /// <summary>Download bars and the download rate tint (RGB), at least 4.5:1 on both backdrop ends.</summary>
        public static uint DownloadTrace(AccentId id, bool dark)
        {
            switch (id)
            {
                case AccentId.Blue: return dark ? 0x45B9FFu : 0x005FBB;
                case AccentId.Purple: return dark ? 0xCE83FFu : 0x7728C6;
                case AccentId.Red: return dark ? 0xFF7165u : 0xBD2632;
                case AccentId.Yellow: return dark ? 0xFFDB25u : 0x896400;
                case AccentId.Green: return dark ? 0x39EE81u : 0x00713D;
                case AccentId.Gray: return dark ? 0xF0F0F0u : 0x343434;
                default: return dark ? 0xFF9A3Du : 0xAC4600;
            }
        }

        /// <summary>Full palette for one accent; neutral text, track, and knob stay constant per mode.</summary>
        public static ThemeTokens Tokens(AccentId id, bool dark)
        {
            if (id == AccentId.Orange) return dark ? Dark : Light;
            switch (id)
            {
                case AccentId.Blue: return dark ? new ThemeTokens
                {
                    Background = 0x0A1220, Surface = 0x060B14, Ink = 0xE6F0FF, InkMuted = 0x9FB4D6,
                    Accent = 0x388BFD, AccentEnd = 0x58A6FF, AccentStrong = 0x79B8FF, OnAccent = 0x08111F,
                    TrackOff = 0x7C8797, Knob = 0xFFFFFF, Danger = 0xFF8787,
                    Blobs = new uint[] { 0x731F6FEB, 0x4058A6FF, 0x59123A77 },
                } : new ThemeTokens
                {
                    Background = 0xEAF3FF, Surface = 0xC9DEFF, Ink = 0x0E1F3D, InkMuted = 0x3D537A,
                    Accent = 0x1F6FEB, AccentEnd = 0x2A6FDE, AccentStrong = 0x0B4DA8, OnAccent = 0xFFFFFF,
                    TrackOff = 0x5F5F66, Knob = 0xFFFFFF, Danger = 0xB32222,
                    Blobs = new uint[] { 0xB33D86FF, 0xCC58A6FF, 0x801F6FEB },
                };
                case AccentId.Purple: return dark ? new ThemeTokens
                {
                    Background = 0x120A1E, Surface = 0x0B0614, Ink = 0xF1E8FF, InkMuted = 0xB7A6D6,
                    Accent = 0xA78BFA, AccentEnd = 0xC4B5FD, AccentStrong = 0xC4B5FD, OnAccent = 0x14092B,
                    TrackOff = 0x8A8099, Knob = 0xFFFFFF, Danger = 0xFF8787,
                    Blobs = new uint[] { 0x738B5CF6, 0x40A78BFA, 0x59412096 },
                } : new ThemeTokens
                {
                    Background = 0xF4EDFF, Surface = 0xE2D2FF, Ink = 0x241238, InkMuted = 0x5A4478,
                    Accent = 0x7C3AED, AccentEnd = 0x9333EA, AccentStrong = 0x6D28D9, OnAccent = 0xFFFFFF,
                    TrackOff = 0x5F5F66, Knob = 0xFFFFFF, Danger = 0xB32222,
                    Blobs = new uint[] { 0xB3A078FF, 0xCCC084FC, 0x808B5CF6 },
                };
                case AccentId.Red: return dark ? new ThemeTokens
                {
                    Background = 0x1C0B08, Surface = 0x120604, Ink = 0xFFE9E4, InkMuted = 0xD6AFA4,
                    Accent = 0xFF6B62, AccentEnd = 0xFF9E7A, AccentStrong = 0xFF8A80, OnAccent = 0x2B0A06,
                    TrackOff = 0x9C857C, Knob = 0xFFFFFF, Danger = 0xFF8787,
                    Blobs = new uint[] { 0x73E5484D, 0x40FF8A65, 0x59701F1B },
                } : new ThemeTokens
                {
                    Background = 0xFFF0EC, Surface = 0xFFD7CC, Ink = 0x3D140C, InkMuted = 0x7A4636,
                    Accent = 0xD32F2F, AccentEnd = 0xC94028, AccentStrong = 0xC62828, OnAccent = 0xFFFFFF,
                    TrackOff = 0x5F5F66, Knob = 0xFFFFFF, Danger = 0xB32222,
                    Blobs = new uint[] { 0xB3FF8A65, 0xCCFF9E7A, 0x80E5484D },
                };
                case AccentId.Yellow: return dark ? new ThemeTokens
                {
                    Background = 0x191204, Surface = 0x100B02, Ink = 0xFFF6D9, InkMuted = 0xD6C69B,
                    Accent = 0xFFD84D, AccentEnd = 0xFFE896, AccentStrong = 0xFFE896, OnAccent = 0x241A03,
                    TrackOff = 0x99907A, Knob = 0xFFFFFF, Danger = 0xFF8787,
                    Blobs = new uint[] { 0x73D9A000, 0x40FFD84D, 0x59664A00 },
                } : new ThemeTokens
                {
                    Background = 0xFFF8DF, Surface = 0xFFEEB0, Ink = 0x33270A, InkMuted = 0x6B5A2E,
                    Accent = 0xF5B800, AccentEnd = 0xFFD84D, AccentStrong = 0x8F6A00, OnAccent = 0x2A1F02,
                    TrackOff = 0x5F5F66, Knob = 0xFFFFFF, Danger = 0xB32222,
                    Blobs = new uint[] { 0xB3FFD84D, 0xCCFFE896, 0x80F5B800 },
                };
                case AccentId.Green: return dark ? new ThemeTokens
                {
                    Background = 0x0A170C, Surface = 0x060F07, Ink = 0xE4F5E5, InkMuted = 0xA9C9AC,
                    Accent = 0x3FB950, AccentEnd = 0x7BC96F, AccentStrong = 0x7BD88F, OnAccent = 0x06170A,
                    TrackOff = 0x7E9482, Knob = 0xFFFFFF, Danger = 0xFF8787,
                    Blobs = new uint[] { 0x732FA44F, 0x407BC96F, 0x59174A1C },
                } : new ThemeTokens
                {
                    Background = 0xEDF7EC, Surface = 0xCFE9CC, Ink = 0x123016, InkMuted = 0x3F5C43,
                    Accent = 0x1E7A38, AccentEnd = 0x2F7A34, AccentStrong = 0x1E7A38, OnAccent = 0xFFFFFF,
                    TrackOff = 0x5F5F66, Knob = 0xFFFFFF, Danger = 0xB32222,
                    Blobs = new uint[] { 0xB37BC96F, 0xCC9DE896, 0x802FA44F },
                };
                default: return dark ? new ThemeTokens
                {
                    Background = 0x141416, Surface = 0x0C0C0E, Ink = 0xF2F2F4, InkMuted = 0xA8A8B0,
                    Accent = 0x8A8A94, AccentEnd = 0xB9B9C0, AccentStrong = 0xC9C9D1, OnAccent = 0x101012,
                    TrackOff = 0x8E8E93, Knob = 0xFFFFFF, Danger = 0xFF8787,
                    Blobs = new uint[] { 0x735A5A66, 0x408A8A94, 0x59383842 },
                } : new ThemeTokens
                {
                    Background = 0xF2F2F4, Surface = 0xDCDCE0, Ink = 0x1D1D22, InkMuted = 0x5A5A64,
                    Accent = 0x5F5F66, AccentEnd = 0x6E6E78, AccentStrong = 0x4C4C52, OnAccent = 0xFFFFFF,
                    TrackOff = 0x5F5F66, Knob = 0xFFFFFF, Danger = 0xB32222,
                    Blobs = new uint[] { 0xB3AEAEB6, 0xCCC9C9D1, 0x807A7A85 },
                };
            }
        }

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

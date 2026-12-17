using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using VPNConnect.Core;

namespace VPNConnect.Ui
{
    sealed class Palette
    {
        public Color BgTop, BgBottom, Ink, InkMuted, Accent, AccentEnd, AccentStrong, OnAccent, TrackOff, Knob, Danger;
        /// <summary>Download bars and rate tint (the accent, high contrast); upload stays neutral gray.</summary>
        public Color Down, Up;
        public Color Hairline, GlassTop, GlassBottom, EdgeHigh, EdgeLow, Field;
        public Color[] Blobs;
    }

    /// <summary>Colors shared with the Android and Mac apps: glass cards over the active profile's accent backdrop.</summary>
    static class Theme
    {
        static Color Rgb(uint rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        static Color Argb(uint argb) => Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);

        static Palette Make(AccentId id, bool dark) {
            var t = ThemeTokens.Tokens(id, dark);
            return new Palette
            {
                BgTop = Rgb(t.Background), BgBottom = Rgb(t.Surface), Ink = Rgb(t.Ink), InkMuted = Rgb(t.InkMuted),
                Accent = Rgb(t.Accent), AccentEnd = Rgb(t.AccentEnd), AccentStrong = Rgb(t.AccentStrong), OnAccent = Rgb(t.OnAccent),
                TrackOff = Rgb(t.TrackOff), Knob = Rgb(t.Knob), Danger = Rgb(t.Danger),
                Down = Rgb(ThemeTokens.DownloadTrace(id, dark)),
                Up = dark ? Rgb(0xACACAC) : Rgb(0x606060),
                Hairline = dark ? Argb(0x2AFFFFFF) : Argb(0x281D1D22),
                GlassTop = dark ? Argb(0x32FFFFFF) : Argb(0xD9FFFFFF),
                GlassBottom = dark ? Argb(0x16FFFFFF) : Argb(0xA6FFFFFF),
                EdgeHigh = dark ? Argb(0x66FFFFFF) : Argb(0xFFFFFFFF),
                EdgeLow = dark ? Argb(0x24808080) : Argb(0x66808080),
                Field = dark ? Argb(0x24FFFFFF) : Argb(0xA6FFFFFF),
                Blobs = t.Blobs.Select(Argb).ToArray(),
            };
        }

        static readonly Dictionary<Tuple<AccentId, bool>, Palette> Palettes = new Dictionary<Tuple<AccentId, bool>, Palette>();

        static Palette PaletteFor(AccentId id, bool dark)
        {
            var key = Tuple.Create(id, dark);
            Palette p;
            if (!Palettes.TryGetValue(key, out p)) Palettes[key] = p = Make(id, dark);
            return p;
        }

        public static readonly Palette Light = PaletteFor(AccentId.Orange, false);
        public static readonly Palette Dark = PaletteFor(AccentId.Orange, true);

        /// <summary>Set by the snapshot harness to render a fixed theme.</summary>
        public static bool? ForceDark;

        public static bool IsDark
        {
            get
            {
                if (ForceDark.HasValue) return ForceDark.Value;
                var mode = AppSettings.Current.Theme;
                if (mode == "dark") return true;
                if (mode == "light") return false;
                return ReadPersonalize("AppsUseLightTheme", 1) == 0;
            }
        }

        /// <summary>The taskbar has its own light or dark setting on Windows 10 1903 and later; older taskbars are dark.</summary>
        public static bool TaskbarIsLight => ReadPersonalize("SystemUsesLightTheme", 0) == 1;

        static int ReadPersonalize(string name, int fallback)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                    return key?.GetValue(name) is int v ? v : fallback;
            }
            catch (Exception) { return fallback; }
        }

        /// <summary>The palette of the active profile's accent; rebuilt by the callers on every settings change.</summary>
        public static Palette P => PaletteFor(AppSettings.Current.ActiveProfile.AccentId, IsDark);

        public static readonly FontFamily Font = new FontFamily("Segoe UI Variable Text, Segoe UI");
        public static readonly FontFamily Mono = new FontFamily("Cascadia Mono, Consolas");

        /// <summary>Opaque color from an RRGGBB value, for callers holding ThemeTokens colors.</summary>
        public static Color ColorOf(uint rgb) => Rgb(rgb);

        public static SolidColorBrush Brush(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        public static LinearGradientBrush Vertical(Color top, Color bottom)
        {
            var b = new LinearGradientBrush(top, bottom, 90);
            b.Freeze();
            return b;
        }

        public static LinearGradientBrush AccentGradient()
        {
            var b = new LinearGradientBrush(P.Accent, P.AccentEnd, 0);
            b.Freeze();
            return b;
        }

        public static Border Glass(double radius, UIElement child = null, Thickness? padding = null) => new Border
        {
            CornerRadius = new CornerRadius(radius),
            Background = Vertical(P.GlassTop, P.GlassBottom),
            BorderBrush = Vertical(P.EdgeHigh, P.EdgeLow),
            BorderThickness = new Thickness(1),
            Padding = padding ?? new Thickness(0),
            Child = child,
        };

        public static TextBlock Text(string text, double size = 13, Color? color = null, FontWeight? weight = null) => new TextBlock
        {
            Text = text,
            FontSize = size,
            FontFamily = Font,
            Foreground = Brush(color ?? P.Ink),
            FontWeight = weight ?? FontWeights.Normal,
            TextWrapping = TextWrapping.Wrap,
        };

        static BitmapImage snail;

        public static ImageSource Snail
        {
            get
            {
                if (snail != null) return snail;
                snail = new BitmapImage();
                snail.BeginInit();
                snail.StreamSource = typeof(Theme).Assembly.GetManifestResourceStream("snail.png");
                snail.CacheOption = BitmapCacheOption.OnLoad;
                snail.EndInit();
                snail.Freeze();
                return snail;
            }
        }

        public static bool ReduceMotion => !SystemParameters.ClientAreaAnimation;
    }
}

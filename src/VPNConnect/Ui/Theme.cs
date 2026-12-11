using System;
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
        public Color Hairline, GlassTop, GlassBottom, EdgeHigh, EdgeLow, Field;
        public Color[] Blobs;
    }

    /// <summary>Colors shared with the Android and Mac apps: glass cards over a warm orange and yellow backdrop.</summary>
    static class Theme
    {
        static Color Rgb(uint rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        static Color Argb(uint argb) => Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);

        static Palette Make(ThemeTokens t, bool dark) => new Palette
        {
            BgTop = Rgb(t.Background), BgBottom = Rgb(t.Surface), Ink = Rgb(t.Ink), InkMuted = Rgb(t.InkMuted),
            Accent = Rgb(t.Accent), AccentEnd = Rgb(t.AccentEnd), AccentStrong = Rgb(t.AccentStrong), OnAccent = Rgb(t.OnAccent),
            TrackOff = Rgb(t.TrackOff), Knob = Rgb(t.Knob), Danger = Rgb(t.Danger),
            Hairline = dark ? Argb(0x24FFF4E3) : Argb(0x242A1602),
            GlassTop = dark ? Argb(0x24FFFFFF) : Argb(0xA6FFFFFF),
            GlassBottom = dark ? Argb(0x0DFFFFFF) : Argb(0x59FFFFFF),
            EdgeHigh = dark ? Argb(0x52FFFFFF) : Argb(0xF2FFFFFF),
            EdgeLow = dark ? Argb(0x0FFFFFFF) : Argb(0x40FFFFFF),
            Field = dark ? Argb(0x1FFFFFFF) : Argb(0x8CFFFFFF),
            Blobs = dark
                ? new[] { Argb(0x73FF7A00), Argb(0x40FFB300), Argb(0x59C2410C) }
                : new[] { Argb(0xB3FF8A1F), Argb(0xCCFFD23F), Argb(0x80FFB36B) },
        };

        public static readonly Palette Light = Make(ThemeTokens.Light, false);
        public static readonly Palette Dark = Make(ThemeTokens.Dark, true);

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

        public static Palette P => IsDark ? Dark : Light;

        public static readonly FontFamily Font = new FontFamily("Segoe UI Variable Text, Segoe UI");
        public static readonly FontFamily Mono = new FontFamily("Cascadia Mono, Consolas");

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

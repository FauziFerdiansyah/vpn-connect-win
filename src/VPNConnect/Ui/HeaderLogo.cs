using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace VPNConnect.Ui
{
    /// <summary>
    /// The snail logo; while the VPN is up it crossfades to the animated turbo snail (owner-supplied, same framing),
    /// like the Android app. The frames come from one horizontal strip, since .NET Framework cannot decode WebP.
    /// </summary>
    sealed class HeaderLogo : Grid
    {
        const double FrameSeconds = 0.041;
        static BitmapSource[] frames;
        readonly Image still = new Image { Source = Theme.Snail };
        readonly Image turbo = new Image { Opacity = 0 };
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(FrameSeconds) };
        readonly DateTime started = DateTime.UtcNow;
        bool active;

        public HeaderLogo(double size)
        {
            Width = size;
            Height = size;
            Children.Add(still);
            Children.Add(turbo);
            RenderOptions.SetBitmapScalingMode(turbo, BitmapScalingMode.HighQuality);
            timer.Tick += (s, e) => ShowFrame();
            IsVisibleChanged += (s, e) => UpdateTimer();
            Unloaded += (s, e) => timer.Stop();
        }

        internal static BitmapSource[] Frames
        {
            get
            {
                if (frames != null) return frames;
                var strip = new BitmapImage();
                strip.BeginInit();
                strip.StreamSource = typeof(HeaderLogo).Assembly.GetManifestResourceStream("snail-turbo-strip.png");
                strip.CacheOption = BitmapCacheOption.OnLoad;
                strip.EndInit();
                strip.Freeze();
                var side = strip.PixelHeight;
                frames = new BitmapSource[strip.PixelWidth / side];
                for (int i = 0; i < frames.Length; i++)
                {
                    var frame = new CroppedBitmap(strip, new Int32Rect(i * side, 0, side, side));
                    frame.Freeze();
                    frames[i] = frame;
                }
                return frames;
            }
        }

        public void Set(bool isActive, bool animate = true)
        {
            if (isActive == active && turbo.Source != null) return;
            active = isActive;
            ShowFrame();
            if (animate && !Theme.ReduceMotion)
            {
                turbo.BeginAnimation(OpacityProperty, new DoubleAnimation(active ? 1 : 0, TimeSpan.FromMilliseconds(400)));
                still.BeginAnimation(OpacityProperty, new DoubleAnimation(active ? 0 : 1, TimeSpan.FromMilliseconds(400)));
            }
            else
            {
                turbo.BeginAnimation(OpacityProperty, null);
                still.BeginAnimation(OpacityProperty, null);
                turbo.Opacity = active ? 1 : 0;
                still.Opacity = active ? 0 : 1;
            }
            UpdateTimer();
        }

        void UpdateTimer()
        {
            if (active && IsVisible && !Theme.ReduceMotion) timer.Start(); else timer.Stop();
        }

        void ShowFrame()
        {
            var all = Frames;
            if (all.Length == 0) return;
            var index = Theme.ReduceMotion ? 0 : (int)((DateTime.UtcNow - started).TotalSeconds / FrameSeconds) % all.Length;
            turbo.Source = all[index];
        }
    }
}

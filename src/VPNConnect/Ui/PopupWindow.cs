using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace VPNConnect.Ui
{
    /// <summary>Borderless panel that opens next to the tray icon and hides when it loses focus.</summary>
    sealed class PopupWindow : Window
    {
        public readonly PanelView Panel;
        readonly Grid frame;
        readonly ScrollViewer scroller;
        DateTime hiddenAt;

        public PopupWindow(IVpnView vpn)
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            SizeToContent = SizeToContent.WidthAndHeight;
            Title = "VPN Connect";
            Panel = new PanelView(vpn);
            scroller = new ScrollViewer { Content = Panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            frame = new Grid { Margin = new Thickness(10) };
            frame.Children.Add(scroller);
            frame.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 18, ShadowDepth = 4, Direction = 270, Opacity = 0.3 };
            frame.SizeChanged += (s, e) => scroller.Clip = new RectangleGeometry(new Rect(0, 0, scroller.ActualWidth, scroller.ActualHeight), 16, 16);
            Content = frame;
            Deactivated += (s, e) => HidePanel();
            PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) HidePanel(); };
            ApplyOpacity();
        }

        public void ApplyOpacity() => Opacity = AppSettings.Current.Opacity;

        void HidePanel()
        {
            if (!IsVisible) return;
            hiddenAt = DateTime.UtcNow;
            Hide();
        }

        /// <summary>A click on the tray icon first deactivates the panel; that same click must not reopen it.</summary>
        public void ToggleNearTray()
        {
            if (IsVisible)
            {
                HidePanel();
                return;
            }
            if ((DateTime.UtcNow - hiddenAt).TotalMilliseconds < 300) return;
            ShowNearTray();
        }

        public void ShowNearTray()
        {
            var work = SystemParameters.WorkArea;
            scroller.MaxHeight = Math.Max(work.Height - 24, 300);
            Show();
            UpdateLayout();
            var screenW = SystemParameters.PrimaryScreenWidth;
            var screenH = SystemParameters.PrimaryScreenHeight;
            // Put the panel in the corner next to the taskbar, wherever the taskbar sits.
            Left = work.Left > 0 ? work.Left : work.Right - ActualWidth;
            Top = work.Top > 0 ? work.Top : work.Bottom - ActualHeight;
            if (work.Right < screenW && work.Left == 0) Left = work.Right - ActualWidth;
            if (work.Bottom < screenH && work.Top == 0) Top = work.Bottom - ActualHeight;
            Activate();
            Panel.Refresh(false);
        }
    }
}

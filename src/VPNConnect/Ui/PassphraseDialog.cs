using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using VPNConnect.Core;
using static VPNConnect.S;

namespace VPNConnect.Ui
{
    /// <summary>Asks for the .vpnc passphrase; on export it also asks for it twice. Runs the slow key work off the UI thread.</summary>
    sealed class PassphraseDialog : Window
    {
        readonly PasswordBox first = new PasswordBox(), second = new PasswordBox();
        readonly TextBlock error;
        readonly PillButton ok;
        readonly StackPanel busy;
        readonly bool export;
        public Func<string, string> Work;

        public PassphraseDialog(Window owner, bool export)
        {
            this.export = export;
            Owner = owner;
            Title = export ? L("Ekspor cadangan", "Export backup") : L("Impor cadangan", "Import backup");
            Width = 440;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            var p = Theme.P;
            Background = Theme.Vertical(p.BgTop, p.BgBottom);
            var stack = new StackPanel { Margin = new Thickness(22) };
            TextElement.SetFontFamily(stack, Theme.Font);
            stack.Children.Add(Theme.Text(Title, 18, p.Ink, FontWeights.SemiBold));
            var info = Theme.Text(export
                ? L("Buat kata sandi untuk mengunci berkas ini, minimal " + Backup.MinPassphrase + " karakter. Kata sandi ini tidak disimpan di mana pun; tanpanya berkas tidak bisa dibuka.",
                    "Create a passphrase to lock this file, at least " + Backup.MinPassphrase + " characters. It is not stored anywhere; without it the file cannot be opened.")
                : L("Masukkan kata sandi yang dipakai saat berkas ini diekspor. Pengaturan di PC ini akan diganti isi cadangan.",
                    "Enter the passphrase used when this file was exported. The settings on this PC will be replaced by the backup."), 12.5, p.InkMuted);
            info.Margin = new Thickness(0, 8, 0, 12);
            stack.Children.Add(info);
            foreach (var box in export ? new[] { first, second } : new[] { first })
            {
                box.Padding = new Thickness(8, 6, 8, 6);
                box.Margin = new Thickness(0, 4, 0, 4);
                box.Background = Theme.Brush(p.Field);
                box.Foreground = Theme.Brush(p.Ink);
                box.CaretBrush = Theme.Brush(p.Ink);
                box.BorderBrush = Theme.Brush(p.Hairline);
                box.PasswordChanged += (s, e) => Validate();
                stack.Children.Add(Theme.Text(box == first ? L("Kata sandi cadangan", "Backup passphrase") : L("Ulangi kata sandi", "Repeat passphrase"), 12, p.InkMuted));
                stack.Children.Add(box);
            }
            error = Theme.Text("", 12.5, p.Danger);
            error.Margin = new Thickness(0, 6, 0, 0);
            error.Visibility = Visibility.Collapsed;
            stack.Children.Add(error);
            var row = new DockPanel { Margin = new Thickness(0, 16, 0, 0) };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            var cancel = PillButton.OfText(L("Batal", "Cancel"));
            cancel.Clicked += () => { DialogResult = false; };
            ok = PillButton.OfText(export ? L("Ekspor", "Export") : L("Impor", "Import"), true);
            ok.Margin = new Thickness(8, 0, 0, 0);
            ok.Clicked += Run;
            buttons.Children.Add(cancel);
            buttons.Children.Add(ok);
            DockPanel.SetDock(buttons, Dock.Right);
            row.Children.Add(buttons);
            busy = new StackPanel { Orientation = Orientation.Horizontal, Visibility = Visibility.Collapsed, VerticalAlignment = VerticalAlignment.Center };
            busy.Children.Add(new Spinner(16) { Margin = new Thickness(0, 0, 8, 0) });
            busy.Children.Add(Theme.Text(export ? L("Mengenkripsi…", "Encrypting…") : L("Membuka…", "Opening…"), 12.5, p.InkMuted));
            row.Children.Add(busy);
            stack.Children.Add(row);
            Content = stack;
            Loaded += (s, e) => first.Focus();
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter && ok.IsEnabled) Run();
                if (e.Key == Key.Escape) DialogResult = false;
            };
            Validate();
        }

        void Validate()
        {
            ok.IsEnabled = export ? first.Password.Length >= Backup.MinPassphrase && first.Password == second.Password : first.Password.Length > 0;
        }

        async void Run()
        {
            if (!ok.IsEnabled || Work == null) return;
            var secret = first.Password;
            ok.IsEnabled = false;
            busy.Visibility = Visibility.Visible;
            error.Visibility = Visibility.Collapsed;
            var problem = await System.Threading.Tasks.Task.Run(() => Work(secret));
            busy.Visibility = Visibility.Collapsed;
            if (problem == null)
            {
                DialogResult = true;
                return;
            }
            error.Text = problem;
            error.Visibility = Visibility.Visible;
            Validate();
        }
    }
}

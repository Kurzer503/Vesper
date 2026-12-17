using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Vesper.Services;

namespace Vesper
{
    public partial class MainWindow : Window
    {
        private readonly Settings _settings = Settings.Load();
        private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromSeconds(5) };
        private readonly DispatcherTimer _plateTimer = new() { Interval = TimeSpan.FromSeconds(2.5) };
        private readonly DispatcherTimer _screenTimer = new() { Interval = TimeSpan.FromSeconds(1.5) };

        private IntPtr _hwnd;
        private double _angle;
        private string _dialShown = "";
        private ConfigWindow? _configWindow;

        /// <param name="mode">Empty, or how the last update ended (see UpdateSwap).</param>
        /// <param name="version">The version that update was for.</param>
        public MainWindow(string mode, string version)
        {
            InitializeComponent();

            Topmost = _settings.PinnedToFront;

            _tick.Tick += (_, _) => UpdateDial(animate: true);
            _plateTimer.Tick += (_, _) => { _plateTimer.Stop(); FadePlate(0, 500); };
            _screenTimer.Tick += (_, _) => { _screenTimer.Stop(); RestorePosition(); };

            SourceInitialized += OnSourceInitialized;
            Loaded += (_, _) => RestorePosition();
            MouseLeftButtonDown += OnDrag;
            Closed += OnClosed;
            ContentRendered += async (_, _) =>
            {
                UpdateSwap.Send(UpdateSwap.ClockUp); // the stand-in's picture can go now
                await UpdateAsync(mode, version);
            };
        }

        public bool IsPinned => _settings.PinnedToFront;

        public void TogglePin()
        {
            _settings.PinnedToFront = !_settings.PinnedToFront;
            Topmost = _settings.PinnedToFront;
            _settings.Save();
        }

        public bool IsRealTime => _settings.RealTime;

        public void SetRealTime(bool realTime)
        {
            if (_settings.RealTime != realTime)
            {
                _settings.RealTime = realTime;
                _settings.Save();
                UpdateDial(animate: true);
                LogStatus(realTime ? "Switched to Real Time." : "Switched to Pax Time.");
            }

            // Ask for the zip once. If they EXIT, it's a plain 6 to 6 day and
            // CONFIGURE is there whenever they want it.
            if (realTime && _settings.ZipCode == null && !_settings.AskedForZip)
            {
                _settings.AskedForZip = true;
                _settings.Save();
                Configure();
            }
        }

        public void Configure()
        {
            if (_configWindow != null)
            {
                _configWindow.Activate();
                return;
            }
            _configWindow = new ConfigWindow(_settings);
            _configWindow.Saved += () =>
            {
                UpdateDial(animate: true);
                LogStatus("Settings saved.");
                if (_settings.Town != null) ShowPlate(_settings.Town);
            };
            _configWindow.Closed += (_, _) => _configWindow = null;
            _configWindow.Show();
        }

        public void BringForward()
        {
            RestorePosition();
            Topmost = false;
            Topmost = true;
            Topmost = _settings.PinnedToFront;
        }

        // ---- start and stop ----

        private void OnSourceInitialized(object? sender, EventArgs e)
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            RestorePosition();
            UpdateDial(animate: false);
            _tick.Start();
            SystemEvents.DisplaySettingsChanged += OnScreensChanged;
            LogStatus($"Vesper {UpdateService.CurrentVersion} started.");
        }

        private void OnClosed(object? sender, EventArgs e)
        {
            SystemEvents.DisplaySettingsChanged -= OnScreensChanged;
            _tick.Stop();
            _screenTimer.Stop();
            _plateTimer.Stop();
            _settings.Save();
        }

        // ---- where it sits ----

        private void RestorePosition()
        {
            if (_settings.WindowX is int x && _settings.WindowY is int y &&
                ScreenPlacement.TryGetWindowRect(_hwnd, out _, out _, out int w, out int h) &&
                ScreenPlacement.IsOnAnyScreen(x, y, w, h))
            {
                // Twice: the first move can land on a monitor with other scaling,
                // and Windows may shift the window while resizing it.
                ScreenPlacement.MoveTo(_hwnd, x, y);
                ScreenPlacement.MoveTo(_hwnd, x, y);
                return;
            }
            // Never moved, or its screen is gone. The saved spot is kept, so it
            // goes back by itself when that screen returns.
            ScreenPlacement.CenterOnMouseMonitor(_hwnd);
        }

        private void OnScreensChanged(object? sender, EventArgs e)
        {
            // Windows fires this several times in a row; act once it settles.
            Dispatcher.BeginInvoke(new Action(() => { _screenTimer.Stop(); _screenTimer.Start(); }));
        }

        private void OnDrag(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState != MouseButtonState.Pressed) return;
            DragMove();
            if (ScreenPlacement.TryGetWindowRect(_hwnd, out int x, out int y, out _, out _) &&
                (x != _settings.WindowX || y != _settings.WindowY))
            {
                _settings.WindowX = x;
                _settings.WindowY = y;
                _settings.Save();
            }
        }

        // ---- the dial ----

        private static double Phase() => PaxTime.Phase(DateTime.UtcNow);

        private void LogStatus(string what)
        {
            if (_settings.RealTime)
            {
                var (middle, half) = Daylight();
                Log.Write($"{what} Real Time, {_settings.Town ?? "no zip"}, sunrise {RealTime.ClockAt(middle + half)}, sunset {RealTime.ClockAt(middle - half)}.");
            }
            else
            {
                Log.Write($"{what} Pax time {PaxTime.Format(Phase())}.");
            }
        }

        private (double Middle, double Half) Daylight()
        {
            DateTime today = DateTime.Today;
            return RealTime.Daylight(today, TimeZoneInfo.Local.GetUtcOffset(today.AddHours(12)),
                _settings.Latitude, _settings.Longitude);
        }

        /// <summary>Repaints the dial only when it has to change: switching modes, a
        /// new zip, or a new day in Real Time.</summary>
        private void PaintDial()
        {
            string wanted = _settings.RealTime
                ? $"real {DateTime.Today:yyyy-MM-dd} {_settings.Latitude} {_settings.Longitude}"
                : "pax";
            if (wanted == _dialShown) return;
            _dialShown = wanted;

            if (_settings.RealTime)
            {
                var (middle, half) = Daylight();
                DialImage.Source = DialPainter.Paint(middle, half, glowWidth: 20);
            }
            else
            {
                DialImage.Source = DialPainter.Paint(0, PaxTime.DialAngle(PaxTime.SunsetPhase), glowWidth: 35.5);
            }
        }

        private void UpdateDial(bool animate)
        {
            PaintDial();
            double target = _settings.RealTime
                ? RealTime.DialAngle(DateTime.Now)
                : PaxTime.DialAngle(Phase());
            // Always take the short way round, so passing noon doesn't spin it back.
            double step = PaxTime.Wrap(target - _angle + 180, 360) - 180;
            _angle += step;

            if (animate)
            {
                DialTurn.BeginAnimation(RotateTransform.AngleProperty,
                    new DoubleAnimation(_angle, new Duration(TimeSpan.FromMilliseconds(250))));
            }
            else
            {
                DialTurn.Angle = _angle;
            }
        }

        // ---- updates ----

        private async Task UpdateAsync(string mode, string version)
        {
            // Skip a version that wouldn't start, or a release that turned out to
            // have an old exe attached. Otherwise it would update forever.
            if (version != "" && version != UpdateService.CurrentVersion)
            {
                Log.Write($"Update {version} didn't work out ({mode}), skipping it from now on.");
                _settings.SkipVersion = version;
                _settings.Save();
            }

            await UpdateSwap.CleanUpAsync();
            var update = await UpdateService.CheckAsync(_settings.SkipVersion);
            if (update == null) return;

            Log.Write($"Update: {UpdateService.CurrentVersion} to {update.Version}, downloading.");
            HoldPlate("Updating");
            var progress = new Progress<int>(percent => TimeText.Text = $"Updating {percent}%");
            if (await UpdateService.DownloadAsync(update, UpdateSwap.NewExe, progress))
            {
                TimeText.Text = "Restarting";
                await Task.Delay(1000); // long enough to read
                _tick.Stop();
                SavePicture();
                if (Environment.ProcessPath is string exe &&
                    ScreenPlacement.TryGetWindowRect(_hwnd, out int x, out int y, out int w, out int h) &&
                    await UpdateSwap.HandOffAsync(new UpdateSwap.Plan
                    {
                        OldProcess = Environment.ProcessId, Exe = exe, Version = update.Version,
                        X = x, Y = y, Width = w, Height = h,
                    }))
                {
                    Application.Current.Shutdown();
                    return;
                }
                _tick.Start();
            }
            FadePlate(0, 500); // stays on this version, tries again next start
        }

        private void SavePicture()
        {
            try
            {
                var dpi = VisualTreeHelper.GetDpi(this);
                var picture = new RenderTargetBitmap(
                    (int)Math.Ceiling(Root.ActualWidth * dpi.DpiScaleX), (int)Math.Ceiling(Root.ActualHeight * dpi.DpiScaleY),
                    dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
                picture.Render(Root);
                var png = new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(picture));
                using var file = File.Create(UpdateSwap.PicturePath);
                png.Save(file);
            }
            catch (Exception ex)
            {
                Log.Write("Update: couldn't save the picture. " + ex.Message);
            }
        }

        // ---- the plate over the rose ----

        private void HoldPlate(string text)
        {
            _plateTimer.Stop();
            TimeText.Text = text;
            FadePlate(1, 120);
        }

        private void ShowPlate(string text)
        {
            TimeText.Text = text;
            FadePlate(1, 120);
            _plateTimer.Stop();
            _plateTimer.Start();
        }

        private void FadePlate(double to, int milliseconds) =>
            TimePlate.BeginAnimation(OpacityProperty,
                new DoubleAnimation(to, new Duration(TimeSpan.FromMilliseconds(milliseconds))));

        // ---- right-click menu ----

        private void WatchMenu_Opened(object sender, RoutedEventArgs e)
        {
            PaxItem.IsChecked = !IsRealTime;
            RealItem.IsChecked = IsRealTime;
            PinItem.IsChecked = IsPinned;
        }

        private void Pax_Click(object sender, RoutedEventArgs e) => SetRealTime(false);
        private void Real_Click(object sender, RoutedEventArgs e) => SetRealTime(true);
        private void Configure_Click(object sender, RoutedEventArgs e) => Configure();
        private void Pin_Click(object sender, RoutedEventArgs e) => TogglePin();
        private void Exit_Click(object sender, RoutedEventArgs e) => Application.Current.Shutdown();
    }
}

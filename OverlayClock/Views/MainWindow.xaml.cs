using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using OverlayClock.Models;
using OverlayClock.Services;

namespace OverlayClock.Views
{
    public partial class MainWindow : Window
    {
        // Public GitHub repo whose releases BuildRelease.ps1 uploads to
        internal const string RepoUrl = "https://github.com/kreaton/OverlayClock";

        private ClockSettings _settings = ClockSettings.Load();
        private readonly DispatcherTimer _timer = new();
        private readonly DispatcherTimer _updateTimer = new() { Interval = Updater.CheckInterval };

        // Rendered clock face size (square, in WPF device-independent pixels)
        private double _faceSize = 300;

        // Centre of the clock face
        private double Centre => _faceSize / 2.0;

        // ── Bindable property for context menu ────────────────────────────────
        public bool AlwaysOnTop
        {
            get => _settings.AlwaysOnTop;
            set
            {
                _settings.AlwaysOnTop = value;
                Topmost = value;
                _settings.Save();
            }
        }

        public MainWindow()
        {
            InitializeComponent();
            DataContext = this;

            Left = _settings.WindowLeft;
            Top  = _settings.WindowTop;
            Opacity = _settings.WindowOpacity;
            Topmost = _settings.AlwaysOnTop;

            ApplySettings();

            _timer.Interval = TimeSpan.FromMilliseconds(200);
            _timer.Tick += (_, _) => DrawHands();
            _timer.Start();

            // The app can run for weeks, so it also looks for a new version while it runs. That one is then ready when the app or Windows closes.
            _updateTimer.Tick += (_, _) => _ = Updater.DownloadLatestAsync();
            _updateTimer.Start();

            _alarmTimer.Tick += (_, _) => UpdateAlarm();
            _ringTimer.Tick  += (_, _) => RingTick();
        }

        // ── Public: called by SettingsWindow after changes ─────────────────────
        public void ApplySettings()
        {
            _settings = ClockSettings.Load();
            Topmost   = _settings.AlwaysOnTop;
            Opacity   = _settings.WindowOpacity;
            LoadFaceImage();
            RebuildStaticOverlay();
            DrawHands();
        }

        // ── Face image ─────────────────────────────────────────────────────────
        private void LoadFaceImage()
        {
            BitmapImage? bmp = null;

            // Try user-specified image
            if (!string.IsNullOrWhiteSpace(_settings.ClockFaceImagePath) &&
                System.IO.File.Exists(_settings.ClockFaceImagePath))
            {
                bmp = SafeLoadBitmap(_settings.ClockFaceImagePath);
            }

            // Fall back to bundled default
            if (bmp == null)
            {
                var defaultPath = System.IO.Path.Combine(
                    AppContext.BaseDirectory, "Assets", "clockface_default.png");
                if (System.IO.File.Exists(defaultPath))
                    bmp = SafeLoadBitmap(defaultPath);
            }

            // Scale: use image pixel size as native, then apply ScaleFactor
            double nativeSize = 512; // fallback
            if (bmp != null)
            {
                // Use whichever dimension is smaller (face should be square-ish)
                nativeSize = Math.Min(bmp.PixelWidth, bmp.PixelHeight);
            }

            _faceSize = Math.Max(80, nativeSize * _settings.ScaleFactor);

            // Size root canvas & image
            RootCanvas.Width  = _faceSize;
            RootCanvas.Height = _faceSize;
            FaceImage.Width   = _faceSize;
            FaceImage.Height  = _faceSize;
            FaceImage.Source  = bmp;

            OverlayCanvas.Width  = _faceSize;
            OverlayCanvas.Height = _faceSize;

            // Face colour replaces the image with a solid disc; opacity applies to the face only
            bool useColor = TryParseColor(_settings.FaceColor, out var faceColor);
            FaceDisc.Width      = _faceSize;
            FaceDisc.Height     = _faceSize;
            FaceDisc.Fill       = useColor ? new SolidColorBrush(faceColor) : null;
            FaceDisc.Visibility = useColor ? Visibility.Visible : Visibility.Collapsed;
            FaceImage.Visibility = useColor ? Visibility.Collapsed : Visibility.Visible;

            double faceOpacity = Math.Clamp(_settings.FaceOpacity, 0.0, 1.0);
            FaceDisc.Opacity  = faceOpacity;
            FaceImage.Opacity = faceOpacity;

            // Rim: a stroke drawn inside the face edge
            int rimWidth = Math.Clamp(_settings.RimWidth, 0, 9);
            FaceRim.Width           = _faceSize;
            FaceRim.Height          = _faceSize;
            FaceRim.StrokeThickness = rimWidth;
            FaceRim.Stroke          = new SolidColorBrush(ParseColor(_settings.RimColor));
            FaceRim.Visibility      = rimWidth > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private static BitmapImage? SafeLoadBitmap(string path)
        {
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(path, UriKind.Absolute);
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch { return null; }
        }

        // ── Static overlay: tick marks ─────────────────────────────────────────
        private void RebuildStaticOverlay()
        {
            OverlayCanvas.Children.Clear();

            var mode         = _settings.ActiveMode();
            var majorColor   = ParseColor(_settings.MajorTickColor);
            var minorColor   = ParseColor(_settings.MinorTickColor);

            double r          = Centre;
            double totalTicks = mode.MajorTicks * (mode.MinorTicksPerSegment + 1);

            for (int i = 0; i < totalTicks; i++)
            {
                bool isMajor = (i % (mode.MinorTicksPerSegment + 1)) == 0;
                if (isMajor && !_settings.ShowMajorTicks) continue;
                if (!isMajor && !_settings.ShowMinorTicks) continue;

                double angle    = 360.0 * i / totalTicks - 90.0; // -90 so 0 is at top
                double rad      = angle * Math.PI / 180.0;

                double outerR   = r * 0.93;
                double innerR   = isMajor ? r * 0.80 : r * 0.88;
                double thick    = isMajor
                    ? Math.Max(1.5, r * 0.018)
                    : Math.Max(0.8, r * 0.010);

                var line = new Line
                {
                    X1              = r + Math.Cos(rad) * innerR,
                    Y1              = r + Math.Sin(rad) * innerR,
                    X2              = r + Math.Cos(rad) * outerR,
                    Y2              = r + Math.Sin(rad) * outerR,
                    StrokeThickness    = thick,
                    Stroke             = new SolidColorBrush(isMajor ? majorColor : minorColor),
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap   = PenLineCap.Round
                };
                OverlayCanvas.Children.Add(line);
            }

            // Date link on the lower part of the face
            DateHost.Visibility = _settings.ShowDate ? Visibility.Visible : Visibility.Collapsed;
            DateHost.Width      = _faceSize;
            BtnDate.FontSize    = Math.Max(9, r * 0.10);
            BtnDate.Foreground  = new SolidColorBrush(ParseColor(_settings.DateColor));
            Canvas.SetLeft(DateHost, 0);
            Canvas.SetTop(DateHost, r * 1.40);

            // Alarm countdown sits in the upper half, between the cogwheel and the centre
            AlarmHost.Width    = _faceSize;
            AlarmText.FontSize = Math.Max(9, r * 0.10);
            Canvas.SetLeft(AlarmHost, 0);
            Canvas.SetTop(AlarmHost, r * 0.48);

            // Cogwheel sits just below the top (0°) major tick, which ends at 0.80 r
            double cogSize = Math.Max(16, r * 0.16);
            BtnCog.Width      = cogSize;
            BtnCog.Height     = cogSize;
            BtnCog.Foreground = new SolidColorBrush(majorColor);
            Canvas.SetLeft(BtnCog, r - cogSize / 2);
            Canvas.SetTop(BtnCog, r - r * 0.68 - cogSize / 2);
        }

        // ── Date ──────────────────────────────────────────────────────────────
        private void UpdateDate(TimeZoneInfo tz)
        {
            if (!_settings.ShowDate) return;

            // Runs on every tick so the date rolls over at midnight in the chosen zone
            var text = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz).ToString("ddd d MMM");
            if (BtnDate.Content as string != text)
                BtnDate.Content = text;
        }

        private void OpenCalendar_Click(object sender, RoutedEventArgs e)
        {
            if (!CalendarLauncher.TryOpen())
                MessageBox.Show(this, "No default calendar app could be opened.", "Overlay Clock",
                                MessageBoxButton.OK, MessageBoxImage.Information);
        }

        // ── Alarm ─────────────────────────────────────────────────────────────
        private DateTime? _alarmEndUtc;
        private int _alarmMinutes;
        private readonly DispatcherTimer _alarmTimer = new() { Interval = TimeSpan.FromMilliseconds(500) };
        private readonly DispatcherTimer _ringTimer  = new() { Interval = TimeSpan.FromMilliseconds(400) };

        private void SetAlarm(int minutes)
        {
            StopRinging();
            _alarmMinutes = minutes;
            _alarmEndUtc  = DateTime.UtcNow.AddMinutes(minutes);
            AlarmHost.Visibility      = Visibility.Visible;
            MnuCancelAlarm.Visibility = Visibility.Visible;
            UpdateAlarm();
            _alarmTimer.Start();
        }

        private void CancelAlarm()
        {
            _alarmTimer.Stop();
            _alarmEndUtc = null;
            AlarmHost.Visibility      = Visibility.Collapsed;
            MnuCancelAlarm.Visibility = Visibility.Collapsed;
        }

        private void UpdateAlarm()
        {
            if (_alarmEndUtc is not { } end) return;

            var left = end - DateTime.UtcNow;
            if (left <= TimeSpan.Zero)
            {
                CancelAlarm();
                RingAlarm();
                return;
            }

            // Whole minutes, rounded up, so "1 min" means under a minute is left
            int mins = (int)Math.Ceiling(left.TotalMinutes);
            AlarmText.Text = $"⏰ {mins} min";
        }

        // Ringing: beep and flash the face red until clicked, or for at most RingDuration
        private static readonly TimeSpan RingDuration = TimeSpan.FromSeconds(60);
        private DateTime _ringStartUtc;
        private bool _flashOn;
        private bool IsRinging => _ringTimer.IsEnabled;

        private void RingAlarm()
        {
            _ringStartUtc = DateTime.UtcNow;
            _flashOn = false;
            FlashOverlay.Width  = _faceSize;
            FlashOverlay.Height = _faceSize;
            FlashOverlay.Visibility = Visibility.Visible;
            MnuStopAlarm.Visibility = Visibility.Visible;
            _ringTimer.Start();
            RingTick();
        }

        private void RingTick()
        {
            if (DateTime.UtcNow - _ringStartUtc > RingDuration)
            {
                StopRinging();
                return;
            }

            _flashOn = !_flashOn;
            FlashOverlay.Opacity = _flashOn ? 0.6 : 0;
            if (_flashOn)
                System.Threading.Tasks.Task.Run(() => { try { Console.Beep(1000, 250); } catch { } });
        }

        private void StopRinging()
        {
            _ringTimer.Stop();
            FlashOverlay.Opacity    = 0;
            FlashOverlay.Visibility = Visibility.Collapsed;
            MnuStopAlarm.Visibility = Visibility.Collapsed;
        }

        private void StopAlarm_Click(object sender, RoutedEventArgs e) => StopRinging();

        private void SetAlarmPreset_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem { Tag: string tag } && int.TryParse(tag, out int minutes))
                SetAlarm(minutes);
        }

        private void SetAlarmCustom_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new AlarmDialog(_alarmMinutes > 0 ? _alarmMinutes : 25) { Owner = this };
            if (dlg.ShowDialog() == true)
                SetAlarm(dlg.Minutes);
        }

        private void CancelAlarm_Click(object sender, RoutedEventArgs e) => CancelAlarm();

        private void AlarmBadge_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true; // don't start a window drag
            if (MessageBox.Show(this, "Cancel the alarm?", "Overlay Clock",
                                MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                CancelAlarm();
        }

        // ── Hands ─────────────────────────────────────────────────────────────
        // Tag constants so we can remove old hands before redrawing
        private const string TagHour   = "H";
        private const string TagMinute = "M";
        private const string TagSecond = "S";
        private const string TagDot    = "D";
        private const string TagAlarm  = "A";

        private void DrawHands()
        {
            // Remove previous hand elements
            for (int i = OverlayCanvas.Children.Count - 1; i >= 0; i--)
            {
                var el = OverlayCanvas.Children[i];
                var tag = (el as FrameworkElement)?.Tag as string;
                if (tag is TagHour or TagMinute or TagSecond or TagDot or TagAlarm)
                    OverlayCanvas.Children.RemoveAt(i);
            }

            var mode    = _settings.ActiveMode();
            var tz      = _settings.ActiveTimeZone();
            var (hourAngle, minuteAngle, secondAngle) = mode.GetAngles(DateTime.UtcNow, tz);

            UpdateDate(tz);

            double r   = Centre;
            double bas = r * 0.010; // base thickness unit

            // Alarm marker: a red dot on the rim where the minute hand will be when the alarm goes off
            if (_alarmEndUtc is { } alarmEnd)
            {
                var (_, alarmMinuteAngle, _) = mode.GetAngles(alarmEnd, tz);
                double aRad   = (alarmMinuteAngle - 90) * Math.PI / 180.0;
                double aR     = Math.Max(4, r * 0.055);
                double rimPos = r * 0.865; // middle of the tick ring
                var alarmDot = new Ellipse
                {
                    Width  = aR * 2,
                    Height = aR * 2,
                    Fill   = Brushes.Red,
                    Stroke = Brushes.White,
                    StrokeThickness = Math.Max(1, r * 0.008),
                    Tag    = TagAlarm,
                    ToolTip = $"Alarm at {TimeZoneInfo.ConvertTimeFromUtc(alarmEnd, tz):HH:mm}"
                };
                Canvas.SetLeft(alarmDot, r + Math.Cos(aRad) * rimPos - aR);
                Canvas.SetTop(alarmDot,  r + Math.Sin(aRad) * rimPos - aR);
                OverlayCanvas.Children.Add(alarmDot);
            }

            // Hour hand
            AddHand(hourAngle,
                length: r * 0.52,
                tailLength: r * 0.12,
                thickness: bas * 5.5 * _settings.HourHandThickness,
                color: ParseColor(_settings.HourHandColor),
                tag: TagHour);

            // Minute hand
            AddHand(minuteAngle,
                length: r * 0.76,
                tailLength: r * 0.12,
                thickness: bas * 3.5 * _settings.MinuteHandThickness,
                color: ParseColor(_settings.MinuteHandColor),
                tag: TagMinute);

            // Second hand
            if (_settings.ShowSeconds)
            {
                AddHand(secondAngle,
                    length: r * 0.84,
                    tailLength: r * 0.18,
                    thickness: bas * 1.5 * _settings.SecondHandThickness,
                    color: ParseColor(_settings.SecondHandColor),
                    tag: TagSecond);
            }

            // Centre dot
            double dotR = bas * 4;
            var dot = new Ellipse
            {
                Width  = dotR * 2,
                Height = dotR * 2,
                Fill   = new SolidColorBrush(ParseColor(_settings.CenterDotColor)),
                Tag    = TagDot
            };
            Canvas.SetLeft(dot, r - dotR);
            Canvas.SetTop(dot,  r - dotR);
            OverlayCanvas.Children.Add(dot);
        }

        private void AddHand(double angleDeg, double length, double tailLength,
                              double thickness, Color color, string tag)
        {
            double r   = Centre;
            double rad = (angleDeg - 90) * Math.PI / 180.0;

            double x2 = r + Math.Cos(rad) * length;
            double y2 = r + Math.Sin(rad) * length;
            double x1 = r - Math.Cos(rad) * tailLength;
            double y1 = r - Math.Sin(rad) * tailLength;

            var line = new Line
            {
                X1              = x1, Y1 = y1,
                X2              = x2, Y2 = y2,
                StrokeThickness    = thickness,
                Stroke             = new SolidColorBrush(color),
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap   = PenLineCap.Round,
                Tag             = tag
            };
            OverlayCanvas.Children.Add(line);
        }

        // ── Helpers ────────────────────────────────────────────────────────────
        private static Color ParseColor(string hex)
        {
            try { return (Color)ColorConverter.ConvertFromString(hex); }
            catch { return Colors.Black; }
        }

        private static bool TryParseColor(string hex, out Color color)
        {
            color = default;
            if (string.IsNullOrWhiteSpace(hex)) return false;
            try { color = (Color)ColorConverter.ConvertFromString(hex.Trim()); return true; }
            catch { return false; }
        }

        // ── Window dragging ────────────────────────────────────────────────────
        private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (IsRinging)
            {
                StopRinging();
                return;
            }
            if (e.ClickCount == 2)
            {
                OpenSettings_Click(sender, e);
                return;
            }
            DragMove();
        }

        protected override void OnLocationChanged(EventArgs e)
        {
            base.OnLocationChanged(e);
            _settings.WindowLeft = Left;
            _settings.WindowTop  = Top;
            _settings.Save();
        }

        // ── Context menu handlers ──────────────────────────────────────────────
        private void OpenSettings_Click(object sender, RoutedEventArgs e)
        {
            _timer.Stop();
            var win = new SettingsWindow(_settings) { Owner = this };
            if (win.ShowDialog() == true)
                ApplySettings();
            _timer.Start();
        }

        private void AlwaysOnTop_Click(object sender, RoutedEventArgs e)
        {
            AlwaysOnTop = !AlwaysOnTop;
        }

        private async void CheckForUpdates_Click(object sender, RoutedEventArgs e)
        {
            if (!Updater.IsAvailable)
            {
                MessageBox.Show(this, "Updates are only available in the installed app.", "Update Check", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                if (await Updater.DownloadLatestAsync() is not { } update)
                {
                    MessageBox.Show(this, "No updates available.", "Update Check", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                if (Updater.IsAnotherCopyRunning())
                {
                    MessageBox.Show(this,
                        $"Version {update.Version} is ready. It installs when you close all open copies of the app.",
                        "Update Available", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var confirm = MessageBox.Show(this,
                    $"Version {update.Version} is ready. Do you want to restart the app and install it now?\n\nIf you choose No, it installs when you close the app.",
                    "Update Available", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (confirm != MessageBoxResult.Yes)
                    return;

                // Installs once the app has closed the normal way, saving the settings
                Updater.RestartAfterInstall();
                Exit_Click(sender, e);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Update failed: {ex.Message}", "Update Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Exit_Click(object sender, RoutedEventArgs e)
        {
            _settings.Save();
            Application.Current.Shutdown();
        }
    }
}

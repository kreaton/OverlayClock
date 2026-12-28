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
    /// <summary>
    /// The clock: a transparent window with the face, ticks and hands. This file has the drawing and the menu;
    /// MainWindow.Alarms.cs has the alarms and MainWindow.Position.cs the place on the screen.
    /// </summary>
    public partial class MainWindow : Window
    {
        // Public GitHub repo whose releases BuildRelease.ps1 uploads to
        internal const string RepoUrl = "https://github.com/kreaton/OverlayClock";

        private ClockSettings _settings = ClockSettings.Load();

        // What the clock draws: _settings, or a copy with the unsaved changes while the Settings window is open
        private ClockSettings _shown;
        private SettingsWindow? _settingsWindow;

        private readonly DispatcherTimer _timer = new();
        private readonly DispatcherTimer _updateTimer = new() { Interval = Updater.CheckInterval };

        // Rendered clock face size (square, in WPF device-independent pixels)
        private double _faceSize = 300;

        // Centre of the clock face
        private double Centre => _faceSize / 2.0;

        public bool AlwaysOnTop
        {
            get => _settings.AlwaysOnTop;
            set
            {
                _settings.AlwaysOnTop = value;
                UpdateTopmost();
                _settings.Save();
            }
        }

        public MainWindow()
        {
            InitializeComponent();

            _shown = _settings;
            ApplySettings();

            _timer.Interval = TimeSpan.FromMilliseconds(200);
            _timer.Tick += (_, _) => DrawHands();
            _timer.Start();

            // The app can run for weeks, so it also looks for a new version while it runs. That one is then ready when the app or Windows closes.
            _updateTimer.Tick += (_, _) => _ = Updater.DownloadLatestAsync();
            _updateTimer.Start();

            StartAlarms();

            SingleInstance.OnShowRequested(() => Dispatcher.BeginInvoke(ShowYourself));

            // By now the window has its final size and place, which decide whether it can be seen
            ContentRendered += (_, _) =>
            {
                BringOnScreen();
                ReportSettingsProblem();
            };
        }

        private void ReportSettingsProblem()
        {
            if (ClockSettings.LoadProblem is { } problem)
                MessageBox.Show(this, problem, "Overlay Clock", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        // ── Settings ───────────────────────────────────────────────────────────
        private void ApplySettings()
        {
            _settings = ClockSettings.Load();
            _loadedFacePath = null;      // the picture may have been changed since
            UpdateTopmost();
            ShowSettingsOnClock(_settings);
        }

        // While the Settings window is open, the clock stays in front of it to show the changes
        private void UpdateTopmost() => Topmost = _settings.AlwaysOnTop || _settingsWindow != null;

        /// <summary>Draws the clock with these settings, without saving them.</summary>
        private void ShowSettingsOnClock(ClockSettings settings)
        {
            _shown  = settings;
            Opacity = settings.WindowOpacity;
            LoadFaceImage();
            RebuildStaticOverlay();
            DrawHands();
            UpdateCountdown();
        }

        // ── Face image ─────────────────────────────────────────────────────────
        private string? _loadedFacePath;      // null = load it again
        private BitmapImage? _faceBitmap;

        private BitmapImage? FaceBitmap()
        {
            // A preview draws the face again on every change, so the picture isn't read each time
            if (_loadedFacePath == _shown.ClockFaceImagePath) return _faceBitmap;

            BitmapImage? bmp = null;

            // Try user-specified image
            if (!string.IsNullOrWhiteSpace(_shown.ClockFaceImagePath) &&
                System.IO.File.Exists(_shown.ClockFaceImagePath))
            {
                bmp = SafeLoadBitmap(_shown.ClockFaceImagePath);
            }

            // Fall back to bundled default
            if (bmp == null)
            {
                var defaultPath = System.IO.Path.Combine(
                    AppContext.BaseDirectory, "Assets", "clockface_default.png");
                if (System.IO.File.Exists(defaultPath))
                    bmp = SafeLoadBitmap(defaultPath);
            }

            _loadedFacePath = _shown.ClockFaceImagePath;
            return _faceBitmap = bmp;
        }

        private void LoadFaceImage()
        {
            var bmp = FaceBitmap();

            // Scale: use image pixel size as native, then apply ScaleFactor
            double nativeSize = 512; // fallback
            if (bmp != null)
            {
                // Use whichever dimension is smaller (face should be square-ish)
                nativeSize = Math.Min(bmp.PixelWidth, bmp.PixelHeight);
            }

            _faceSize = Math.Max(80, nativeSize * _shown.ScaleFactor);

            // Size root canvas & image
            RootCanvas.Width  = _faceSize;
            RootCanvas.Height = _faceSize;
            FaceImage.Width   = _faceSize;
            FaceImage.Height  = _faceSize;
            FaceImage.Source  = bmp;

            OverlayCanvas.Width  = _faceSize;
            OverlayCanvas.Height = _faceSize;

            // Face colour replaces the image with a solid or graded disc; opacity applies to the face only
            bool useColor = TryParseColor(_shown.FaceColor, out var faceColor);
            FaceDisc.Width      = _faceSize;
            FaceDisc.Height     = _faceSize;
            FaceDisc.Fill       = useColor ? FaceBrush(faceColor) : null;
            FaceDisc.Visibility = useColor ? Visibility.Visible : Visibility.Collapsed;
            FaceImage.Visibility = useColor ? Visibility.Collapsed : Visibility.Visible;

            double faceOpacity = Math.Clamp(_shown.FaceOpacity, 0.0, 1.0);
            FaceDisc.Opacity  = faceOpacity;
            FaceImage.Opacity = faceOpacity;

            // Rim: a stroke drawn inside the face edge
            int rimWidth = Math.Clamp(_shown.RimWidth, 0, 9);
            FaceRim.Width           = _faceSize;
            FaceRim.Height          = _faceSize;
            FaceRim.StrokeThickness = rimWidth;
            FaceRim.Stroke          = new SolidColorBrush(ParseColor(_shown.RimColor));
            FaceRim.Visibility      = rimWidth > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        // The face colour alone, or graded into the second colour
        private Brush FaceBrush(Color first)
        {
            if (!TryParseColor(_shown.FaceColor2, out var second))
                return new SolidColorBrush(first);

            // The diagonal ends on the circle's edge; the corners of the square lie outside the face
            const double near = 0.146, far = 0.854;
            return _shown.FaceGradient switch
            {
                FaceGradient.TopToBottom  => new LinearGradientBrush(first, second, new Point(0, 0), new Point(0, 1)),
                FaceGradient.LeftToRight  => new LinearGradientBrush(first, second, new Point(0, 0), new Point(1, 0)),
                FaceGradient.Diagonal     => new LinearGradientBrush(first, second, new Point(near, near), new Point(far, far)),
                FaceGradient.CentreToEdge => new RadialGradientBrush(first, second),
                _                         => new SolidColorBrush(first)
            };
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

        // Number of tick marks at the start of OverlayCanvas; the alarm markers and then the hands come after them
        private int _staticOverlayCount;

        // Where the tick marks start and end, as fractions of the face radius
        private const double TickOuter      = 0.93;
        private const double MajorTickInner = 0.80;
        private const double MinorTickInner = 0.88;

        // ── Static overlay: tick marks ─────────────────────────────────────────
        private void RebuildStaticOverlay()
        {
            OverlayCanvas.Children.Clear();
            _alarmMarkers.Clear();

            var mode         = _shown.ActiveMode();
            var majorColor   = ParseColor(_shown.MajorTickColor);
            var minorColor   = ParseColor(_shown.MinorTickColor);

            double r          = Centre;
            double totalTicks = mode.MajorTicks * (mode.MinorTicksPerSegment + 1);

            for (int i = 0; i < totalTicks; i++)
            {
                bool isMajor = (i % (mode.MinorTicksPerSegment + 1)) == 0;
                if (isMajor && !_shown.ShowMajorTicks) continue;
                if (!isMajor && !_shown.ShowMinorTicks) continue;

                double angle    = 360.0 * i / totalTicks - 90.0; // -90 so 0 is at top
                double rad      = angle * Math.PI / 180.0;

                double outerR   = r * TickOuter;
                double innerR   = r * (isMajor ? MajorTickInner : MinorTickInner);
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
            _staticOverlayCount = OverlayCanvas.Children.Count;

            // Date link on the lower part of the face
            DateHost.Visibility = _shown.ShowDate ? Visibility.Visible : Visibility.Collapsed;
            DateHost.Width      = _faceSize;
            BtnDate.FontSize    = Math.Max(9, r * 0.10);
            BtnDate.Foreground  = new SolidColorBrush(ParseColor(_shown.DateColor));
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
            if (!_shown.ShowDate) return;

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

        // ── Hands ─────────────────────────────────────────────────────────────
        // Tag constants so we can remove old hands before redrawing
        private const string TagHour   = "H";
        private const string TagMinute = "M";
        private const string TagSecond = "S";
        private const string TagDot    = "D";

        private void DrawHands()
        {
            // Remove previous hand elements
            for (int i = OverlayCanvas.Children.Count - 1; i >= 0; i--)
            {
                var el = OverlayCanvas.Children[i];
                var tag = (el as FrameworkElement)?.Tag as string;
                if (tag is TagHour or TagMinute or TagSecond or TagDot)
                    OverlayCanvas.Children.RemoveAt(i);
            }

            var mode    = _shown.ActiveMode();
            var tz      = _shown.ActiveTimeZone();
            var (hourAngle, minuteAngle, secondAngle) = mode.GetAngles(DateTime.UtcNow, tz);

            UpdateDate(tz);
            UpdateAlarmMarkers();

            double r   = Centre;
            double bas = r * 0.010; // base thickness unit

            // Hour hand
            AddHand(hourAngle,
                length: r * 0.52,
                tailLength: r * 0.12,
                thickness: bas * 5.5 * _shown.HourHandThickness,
                color: ParseColor(_shown.HourHandColor),
                tag: TagHour);

            // Minute hand
            AddHand(minuteAngle,
                length: r * 0.76,
                tailLength: r * 0.12,
                thickness: bas * 3.5 * _shown.MinuteHandThickness,
                color: ParseColor(_shown.MinuteHandColor),
                tag: TagMinute);

            // Second hand
            if (_shown.ShowSeconds)
            {
                AddHand(secondAngle,
                    length: r * 0.84,
                    tailLength: r * 0.18,
                    thickness: bas * 1.5 * _shown.SecondHandThickness,
                    color: ParseColor(_shown.SecondHandColor),
                    tag: TagSecond);
            }

            // Centre dot
            double dotR = bas * 4;
            var dot = new Ellipse
            {
                Width  = dotR * 2,
                Height = dotR * 2,
                Fill   = new SolidColorBrush(ParseColor(_shown.CenterDotColor)),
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
            DragMove();          // returns when the button is released
            SavePosition();
        }

        // ── Context menu handlers ──────────────────────────────────────────────
        private void OpenSettings_Click(object sender, RoutedEventArgs e) => ShowSettings();

        private void ShowSettings(bool alarmsTab = false)
        {
            if (_settingsWindow is { } open)
            {
                if (alarmsTab) open.SelectAlarmsTab();
                if (open.WindowState == WindowState.Minimized) open.WindowState = WindowState.Normal;
                open.Activate();
                return;
            }

            // Not owned by the clock, because Windows keeps an owned window in front of its owner.
            // Not modal either, so the clock can be dragged out of the way.
            var win = new SettingsWindow(_settings);
            _settingsWindow = win;
            if (alarmsTab) win.SelectAlarmsTab();
            win.SourceInitialized += (_, _) => PlaceBesideClock(win);
            win.PreviewChanged += ShowSettingsOnClock;
            win.Activated += (_, _) =>
            {
                // Again now that the app is active, because Windows can ignore it for an app in the background
                Topmost = false;
                UpdateTopmost();
            };
            win.Closed += (_, _) =>
            {
                _settingsWindow = null;
                if (win.Applied)
                {
                    ApplySettings();
                    return;
                }
                UpdateTopmost();
                ShowSettingsOnClock(_settings);
            };
            UpdateTopmost();
            win.Show();
        }

        private void AlwaysOnTop_Click(object sender, RoutedEventArgs e)
        {
            AlwaysOnTop = MnuAlwaysOnTop.IsChecked;      // the click has already switched the check mark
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

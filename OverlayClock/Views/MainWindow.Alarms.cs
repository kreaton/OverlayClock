using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using OverlayClock.Models;
using OverlayClock.Services;

namespace OverlayClock.Views
{
    // Alarms: the markers and countdown on the face, the context menu, and ringing with a toast
    public partial class MainWindow
    {
        private readonly DispatcherTimer _alarmTimer = new() { Interval = TimeSpan.FromMilliseconds(500) };
        private readonly DispatcherTimer _ringTimer  = new() { Interval = TimeSpan.FromMilliseconds(400) };
        private readonly AlarmPlayer _player = new();

        private void StartAlarms()
        {
            _alarmTimer.Tick += (_, _) => CheckAlarms();
            _ringTimer.Tick  += (_, _) => RingTick();
            _alarmTimer.Start();
        }

        private void CheckAlarms()
        {
            var now = DateTime.UtcNow;
            var tz  = _settings.ActiveTimeZone();
            bool changed = false;

            foreach (var alarm in _settings.Alarms.ToList())
            {
                if (alarm.Enabled && alarm.DueUtc == null)
                {
                    // Turned on by editing the settings file
                    AlarmScheduler.Arm(alarm, now, tz);
                    changed = true;
                }

                if (AlarmScheduler.Check(alarm, now, tz) is not { } alarmEvent) continue;
                changed = true;
                if (alarm is { Enabled: false, DeleteAfterRing: true })
                    _settings.Alarms.Remove(alarm);
                Announce(alarmEvent);
            }

            if (changed)
            {
                _settings.Save();
                _settingsWindow?.QueuePreview();
                UpdateAlarmMarkers();
            }
            UpdateCountdown();
        }

        // ── Setting and cancelling ─────────────────────────────────────────────
        private void AddCountdown(string name, int minutes, string color, string sound, int ringSeconds, bool showMarker = true)
        {
            var alarm = new Alarm
            {
                Name = name, Kind = AlarmKind.Countdown, Minutes = minutes, Color = color,
                Sound = sound, RingSeconds = ringSeconds, ShowMarker = showMarker, DeleteAfterRing = true
            };
            _settings.Alarms.Add(alarm);
            AlarmScheduler.Arm(alarm, DateTime.UtcNow, _settings.ActiveTimeZone());
            AlarmsChanged();
        }

        private void AddQuickAlarm(int minutes) =>
            AddCountdown($"{minutes}-minute timer", minutes, Alarm.NextColor(_settings.Alarms), AlarmSounds.Default, 60);

        private void SetEnabled(Alarm alarm, bool enabled)
        {
            alarm.Enabled = enabled;
            AlarmScheduler.Arm(alarm, DateTime.UtcNow, _settings.ActiveTimeZone());
            if (!enabled && alarm.DeleteAfterRing)
                _settings.Alarms.Remove(alarm);
            AlarmsChanged();
        }

        private void AlarmsChanged()
        {
            _settings.Save();
            _settingsWindow?.QueuePreview();
            UpdateAlarmMarkers();
            UpdateCountdown();
        }

        // ── Context menu ───────────────────────────────────────────────────────
        private void ContextMenu_Opened(object sender, RoutedEventArgs e)
        {
            MnuAlwaysOnTop.IsChecked = AlwaysOnTop;
            MnuAlwaysOnTop.IsEnabled = _settingsWindow == null;      // it is being edited there
            MnuStopAlarm.Visibility = IsRinging ? Visibility.Visible : Visibility.Collapsed;

            var pomodoro = _settings.Alarms.Find(a => a.Kind == AlarmKind.Pomodoro && a.Enabled);
            MnuPomodoro.Header = pomodoro != null ? "🍅  Stop pomodoro" : "🍅  Start pomodoro";

            MnuAlarms.Items.Clear();
            foreach (var alarm in _settings.Alarms)
            {
                var item = new MenuItem
                {
                    // A TextBlock, because a plain string would turn _ into an access key
                    Header = new TextBlock { Text = $"{alarm.Name}  –  {alarm.Summary}" },
                    IsChecked = alarm.Enabled,
                    Icon = alarm.Enabled ? null : new Ellipse { Width = 9, Height = 9, Fill = new SolidColorBrush(ParseColor(alarm.Color)) },
                    FontFamily = new FontFamily("Segoe UI"),
                    ToolTip = alarm.Enabled ? "Click to turn off" : "Click to turn on"
                };
                item.Click += (_, _) => SetEnabled(alarm, !alarm.Enabled);
                MnuAlarms.Items.Add(item);
            }
            if (_settings.Alarms.Count > 0) MnuAlarms.Items.Add(new Separator());

            var manage = new MenuItem { Header = "Manage alarms…", FontFamily = new FontFamily("Segoe UI") };
            manage.Click += (_, _) => ShowSettings(alarmsTab: true);
            MnuAlarms.Items.Add(manage);
        }

        private void Pomodoro_Click(object sender, RoutedEventArgs e)
        {
            if (_settings.Alarms.Find(a => a.Kind == AlarmKind.Pomodoro && a.Enabled) is { } running)
            {
                SetEnabled(running, false);
                return;
            }

            var pomodoro = _settings.Alarms.Find(a => a.Kind == AlarmKind.Pomodoro);
            if (pomodoro == null)
            {
                pomodoro = Alarm.NewPomodoro(_settings.Alarms);
                _settings.Alarms.Add(pomodoro);
            }
            SetEnabled(pomodoro, true);
        }

        private void SetAlarmPreset_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem { Tag: string tag } && int.TryParse(tag, out int minutes))
                AddQuickAlarm(minutes);
        }

        private int _lastCustomMinutes = 25;

        private void SetAlarmCustom_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new AlarmDialog(_lastCustomMinutes) { Owner = this };
            if (dlg.ShowDialog() != true) return;
            _lastCustomMinutes = dlg.Minutes;
            AddQuickAlarm(dlg.Minutes);
        }

        // ── Countdown on the face ──────────────────────────────────────────────
        private Alarm? _countdownAlarm;

        private void UpdateCountdown()
        {
            // The next one to go off; alarms at a time of day only count down during their last hour
            var now = DateTime.UtcNow;
            _countdownAlarm = !_shown.ShowAlarmCountdown ? null : _shown.Alarms
                .Where(a => a.Enabled && a.DueUtc != null
                            && (a.Kind != AlarmKind.TimeOfDay || a.DueUtc - now <= TimeSpan.FromHours(1)))
                .MinBy(a => a.DueUtc);

            AlarmHost.Visibility = _countdownAlarm != null ? Visibility.Visible : Visibility.Collapsed;
            if (_countdownAlarm is not { DueUtc: { } due } alarm) return;

            string icon = alarm.Kind != AlarmKind.Pomodoro ? "⏰" : alarm.Phase == PomodoroPhase.Focus ? "🍅" : "☕";

            // Whole minutes, rounded up, so "1 min" means under a minute is left
            int minutes = Math.Max(1, (int)Math.Ceiling((due - now).TotalMinutes));
            AlarmText.Text = $"{icon} {minutes} min";
            AlarmBadge.ToolTip = $"{alarm.Name} – click to turn off";
        }

        private void AlarmBadge_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true; // don't start a window drag
            // A preview shows copies of the alarms, and maybe new ones that aren't running yet
            if (_countdownAlarm is not { } shown || _settings.Alarms.Find(a => a.Id == shown.Id) is not { } alarm) return;
            if (MessageBox.Show(this, $"Turn off \"{alarm.Name}\"?", "Overlay Clock",
                                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

            // It may have gone off while the question was open
            if (_settings.Alarms.Contains(alarm) && alarm.Enabled)
                SetEnabled(alarm, false);
        }

        // ── Markers on the face ────────────────────────────────────────────────
        // Kept between redraws, so their tooltips stay open. A dot is a rounded square, a line a narrow rectangle.
        private readonly List<Rectangle> _alarmMarkers = new();

        /// <summary>
        /// Marks each alarm where a hand will be when it goes off: on the tick ring where the minute hand will be
        /// if that is within one turn of it, otherwise smaller and further in, where the hour hand will be.
        /// Those on the tick ring are centred on the nearest minute mark, as an alarm rarely ends on a whole minute.
        /// Markers more than one turn of the hour hand away are faded.
        /// </summary>
        private void UpdateAlarmMarkers()
        {
            var mode = _shown.ActiveMode();
            var tz   = _shown.ActiveTimeZone();
            var now  = DateTime.UtcNow;
            double r = Centre;

            var hourTurn   = TimeSpan.FromDays(1.0 / Math.Max(1, mode.RotationsPerDay));
            var minuteTurn = hourTurn / Math.Max(1, mode.HoursPerDay);

            var marks = !_shown.ShowAlarmDots
                ? []
                : _shown.Alarms
                    .Where(a => a.ShowMarker)
                    .SelectMany(a => AlarmScheduler.Upcoming(a, now + minuteTurn).Select(u => (Alarm: a, u.Utc, u.Color)))
                    .OrderBy(m => m.Utc)
                    .ToList();

            while (_alarmMarkers.Count > marks.Count)
            {
                OverlayCanvas.Children.Remove(_alarmMarkers[^1]);
                _alarmMarkers.RemoveAt(_alarmMarkers.Count - 1);
            }

            bool lines  = _shown.AlarmMarkerStyle == AlarmMarkerStyle.Lines;
            double size = Math.Clamp(_shown.AlarmMarkerSize, 0.5, 2.0);

            var placed = new List<(Point Centre, double Length, double Width)>();
            for (int i = 0; i < marks.Count; i++)
            {
                var (alarm, utc, color) = marks[i];
                var (hourAngle, minuteAngle, _) = mode.GetAngles(utc, tz);
                bool soon = utc - now <= minuteTurn;

                // Width is measured along the rim, length towards the centre
                double width  = lines ? Math.Max(3, r * (soon ? 0.040 : 0.032) * size)
                                      : Math.Max(soon ? 8 : 6, r * (soon ? 0.110 : 0.084)) * size;
                double length = lines ? Math.Max(8, r * (soon ? 0.140 : 0.120) * size) : width;

                double minuteStep = 360.0 / Math.Max(1, mode.MinutesPerHour);
                double onRing     = Math.Round(minuteAngle / minuteStep) * minuteStep;
                double degrees    = (soon ? onRing : hourAngle) - 90;
                var direction  = new Vector(Math.Cos(degrees * Math.PI / 180.0), Math.Sin(degrees * Math.PI / 180.0));

                // Centred on the tick mark (further in if a large marker would leave the face) / just beyond the hour hand
                bool onMajor = Math.Abs(Math.IEEERemainder(onRing, 360.0 / Math.Max(1, mode.MajorTicks))) < 0.01;
                double tickCentre = (TickOuter + (onMajor ? MajorTickInner : MinorTickInner)) / 2;
                double ring = soon ? Math.Min(r * tickCentre, r - length / 2) : r * 0.56;

                // Markers at the same place line up towards the centre
                Point centre;
                while (true)
                {
                    centre = new Point(r, r) + direction * ring;
                    bool overlaps = placed.Exists(p =>
                    {
                        var offset = p.Centre - centre;
                        return Math.Abs(offset * direction) < (p.Length + length) * 0.45
                            && Math.Abs(Vector.CrossProduct(offset, direction)) < (p.Width + width) * 0.45;
                    });
                    if (!overlaps || ring - length < r * 0.2) break;
                    ring -= length;
                }
                placed.Add((centre, length, width));

                if (i == _alarmMarkers.Count)
                {
                    var added = new Rectangle { Stroke = Brushes.White, RenderTransformOrigin = new Point(0.5, 0.5) };
                    _alarmMarkers.Add(added);
                    // Under the hands, which are drawn last
                    OverlayCanvas.Children.Insert(_staticOverlayCount + i, added);
                }

                var marker = _alarmMarkers[i];
                marker.Width   = length;
                marker.Height  = width;
                marker.RadiusX = marker.RadiusY = lines ? width * 0.3 : width / 2;
                marker.RenderTransform = new RotateTransform(degrees);
                marker.StrokeThickness = Math.Max(1, r * 0.008);
                marker.Fill    = new SolidColorBrush(ParseColor(color));
                marker.Opacity = utc - now > hourTurn ? 0.45 : 1;

                var local = TimeZoneInfo.ConvertTimeFromUtc(utc.AddSeconds(30), tz);      // to the nearest minute, like the marker
                bool today = local.Date == TimeZoneInfo.ConvertTimeFromUtc(now, tz).Date;
                string tip = today ? $"{alarm.Name} at {local:HH\\:mm}" : $"{alarm.Name} on {local:ddd d MMM} at {local:HH\\:mm}";
                if (marker.ToolTip as string != tip) marker.ToolTip = tip;

                Canvas.SetLeft(marker, centre.X - length / 2);
                Canvas.SetTop(marker,  centre.Y - width / 2);
            }
        }

        // ── Going off ──────────────────────────────────────────────────────────
        /// <summary>An alarm that went off: rings for a while, and its toast stays until it is dismissed.</summary>
        private sealed class Ring(AlarmEvent alarmEvent, ToastWindow toast)
        {
            public Alarm Alarm { get; } = alarmEvent.Alarm;
            public Color Color { get; } = ParseColor(alarmEvent.Color);
            public ToastWindow Toast { get; } = toast;
            public DateTime EndsUtc { get; } = DateTime.UtcNow.AddSeconds(alarmEvent.Alarm.RingSeconds);
            public bool IsRinging { get; set; } = !alarmEvent.Missed;
        }

        private readonly List<Ring> _rings = new();
        private Ring? _sounding;
        private bool _flashOn;

        private bool IsRinging => _rings.Exists(r => r.IsRinging);

        private void Announce(AlarmEvent alarmEvent)
        {
            // A newer toast replaces the previous one of the same alarm
            foreach (var old in _rings.FindAll(r => r.Alarm.Id == alarmEvent.Alarm.Id)) Dismiss(old);

            bool isPomodoro = alarmEvent.Alarm.Kind == AlarmKind.Pomodoro;
            var toast = new ToastWindow(alarmEvent, ParseColor(alarmEvent.Color),
                secondButton: alarmEvent.Missed ? null
                    : !isPomodoro ? $"Snooze {_settings.SnoozeMinutes} min"
                    : alarmEvent.Alarm.Enabled ? "Stop pomodoro" : null);
            var ring = new Ring(alarmEvent, toast);
            _rings.Add(ring);

            toast.Dismissed += () => Dismiss(ring);
            toast.SecondClicked += () =>
            {
                Dismiss(ring);
                if (!isPomodoro)
                    AddCountdown(ring.Alarm.Name, _settings.SnoozeMinutes, ring.Alarm.Color, ring.Alarm.Sound,
                                 ring.Alarm.RingSeconds, ring.Alarm.ShowMarker);
                else if (_settings.Alarms.Find(a => a.Id == ring.Alarm.Id) is { Enabled: true } running)
                    SetEnabled(running, false);
            };
            toast.SizeChanged += (_, _) => ArrangeToasts();

            // Opens on the main monitor, so it gets that one's scaling
            toast.Left = SystemParameters.WorkArea.Right - toast.Width - 8;
            toast.Top  = SystemParameters.WorkArea.Top;
            toast.Show();

            if (ring.IsRinging && !_ringTimer.IsEnabled)
            {
                _flashOn = false;
                _ringTimer.Start();
            }
            RingTick();
        }

        private void ArrangeToasts()
        {
            // Newest at the bottom right, older ones above it
            var area = SystemParameters.WorkArea;
            double bottom = area.Bottom - 8;
            foreach (var ring in Enumerable.Reverse(_rings))
            {
                ring.Toast.Left = area.Right - ring.Toast.ActualWidth - 8;
                ring.Toast.Top  = bottom - ring.Toast.ActualHeight;
                bottom = ring.Toast.Top;
            }
        }

        private void RingTick()
        {
            var now = DateTime.UtcNow;
            foreach (var ring in _rings) ring.IsRinging &= now < ring.EndsUtc;

            // The latest alarm is the one you hear and see; when it ends, an earlier one that still rings takes over
            var top = _rings.FindLast(r => r.IsRinging);
            if (top != _sounding)
            {
                _sounding = top;
                if (top != null) _player.Play(top.Alarm.Sound, _settings.AlarmVolume);
                else _player.Stop();
            }

            if (top == null) _ringTimer.Stop();
            _flashOn = top != null && !_flashOn && _settings.FlashOnAlarm;
            FlashOverlay.Width      = _faceSize;
            FlashOverlay.Height     = _faceSize;
            FlashOverlay.Visibility = top != null ? Visibility.Visible : Visibility.Collapsed;
            FlashOverlay.Opacity    = _flashOn ? 0.6 : 0;
            if (top != null) FlashOverlay.Fill = new SolidColorBrush(top.Color);
        }

        private void Dismiss(Ring ring)
        {
            if (!_rings.Remove(ring)) return;
            ring.Toast.Close();
            ArrangeToasts();
            RingTick();
        }

        private void StopRinging()
        {
            foreach (var ring in _rings.FindAll(r => r.IsRinging)) Dismiss(ring);
        }

        private void StopAlarm_Click(object sender, RoutedEventArgs e) => StopRinging();
    }
}

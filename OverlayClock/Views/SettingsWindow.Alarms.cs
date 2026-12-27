using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Microsoft.Win32;
using OverlayClock.Models;
using OverlayClock.Services;

namespace OverlayClock.Views
{
    // The Alarms tab. It edits copies; Apply & Close merges them with the running alarms.
    public partial class SettingsWindow
    {
        private const string BrowseSound = "Choose a sound file…";

        private readonly AlarmPlayer _previewPlayer = new();
        private ObservableCollection<Alarm> _alarms = new();
        private List<Alarm> _originalAlarms = new();
        private CheckBox[] _dayBoxes = [];
        private bool _syncingEditor;
        private bool _previewing;

        private Alarm? SelectedAlarm => LstAlarms.SelectedItem as Alarm;

        public void SelectAlarmsTab() => Tabs.SelectedItem = TabAlarms;

        private void PopulateAlarms()
        {
            _originalAlarms = CloneSettings(_settings).Alarms;
            _alarms = new ObservableCollection<Alarm>(_settings.Alarms);

            _dayBoxes = Alarm.SingleDays.Select(day =>
            {
                var box = new CheckBox { Content = day.ToString()[..3], Tag = day, Margin = new Thickness(0, 2, 8, 2) };
                box.Click += (_, _) => DaysChanged();
                PnlDays.Children.Add(box);
                return box;
            }).ToArray();

            TxtAlarmColor.TextChanged += (_, _) => EditColor(TxtAlarmColor, (alarm, color) => alarm.Color = color);
            TxtBreakColor.TextChanged += (_, _) => EditColor(TxtBreakColor, (alarm, color) => alarm.BreakColor = color);

            LstAlarms.ItemsSource = _alarms;
            LstAlarms.SelectedIndex = _alarms.Count > 0 ? 0 : -1;
            SyncEditor();

            SldAlarmVolume.Value        = _settings.AlarmVolume;
            TxtAlarmVolumeVal.Text      = $"{_settings.AlarmVolume:P0}";
            TxtSnooze.Text              = _settings.SnoozeMinutes.ToString();
            ChkShowAlarmDots.IsChecked  = _settings.ShowAlarmDots;
            CmbMarkerStyle.SelectedIndex = (int)_settings.AlarmMarkerStyle;
            SldMarkerSize.Value         = _settings.AlarmMarkerSize;
            TxtMarkerSizeVal.Text       = $"{SldMarkerSize.Value:P0}";
            ChkShowCountdown.IsChecked  = _settings.ShowAlarmCountdown;
            ChkFlashOnAlarm.IsChecked   = _settings.FlashOnAlarm;

            Closed += (_, _) => _previewPlayer.Stop();
        }

        /// <summary>Shows the first invalid number or time and returns false, or returns true if all are fine.</summary>
        private bool ValidateAlarms()
        {
            TextBox[] boxes = [TxtTime, TxtMinutes, TxtFocus, TxtShortBreak, TxtLongBreak, TxtRounds, TxtRingSeconds];
            foreach (var box in boxes)
            {
                // Hidden boxes belong to the other alarm types
                var binding = box.GetBindingExpression(TextBox.TextProperty);
                if (SelectedAlarm == null || box.Tag is AlarmKind kind && kind != SelectedAlarm.Kind) continue;
                binding.UpdateSource();
                if (Validation.GetHasError(box))
                    return Refuse(box, $"{SelectedAlarm.Name}: {Validation.GetErrors(box)[0].ErrorContent}");
            }

            if (!int.TryParse(TxtSnooze.Text, out int snooze) || snooze is < 1 or > 120)
                return Refuse(TxtSnooze, "Snooze: enter a whole number from 1 to 120.");
            return true;

            bool Refuse(TextBox box, string message)
            {
                SelectAlarmsTab();
                MessageBox.Show(this, message, "Overlay Clock", MessageBoxButton.OK, MessageBoxImage.Warning);
                box.Focus();
                box.SelectAll();
                return false;
            }
        }

        private void GatherAlarms(ClockSettings live)
        {
            _settings.AlarmVolume        = SldAlarmVolume.Value;
            _settings.SnoozeMinutes      = ParseInt(TxtSnooze.Text, 5);
            _settings.ShowAlarmDots      = ChkShowAlarmDots.IsChecked == true;
            _settings.AlarmMarkerStyle   = (AlarmMarkerStyle)CmbMarkerStyle.SelectedIndex;
            _settings.AlarmMarkerSize    = SldMarkerSize.Value;
            _settings.ShowAlarmCountdown = ChkShowCountdown.IsChecked == true;
            _settings.FlashOnAlarm       = ChkFlashOnAlarm.IsChecked == true;

            _settings.Alarms = AlarmScheduler.Merge(_alarms, _originalAlarms, live.Alarms, DateTime.UtcNow,
                _settings.ActiveTimeZone(), timeZoneChanged: _settings.TimeZoneId != live.TimeZoneId);
        }

        private void SldMarkerSize_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_loading || TxtMarkerSizeVal == null) return;
            TxtMarkerSizeVal.Text = $"{SldMarkerSize.Value:P0}";
        }

        // ── List ───────────────────────────────────────────────────────────────
        private void AddAlarm(Alarm alarm)
        {
            _alarms.Add(alarm);
            LstAlarms.SelectedItem = alarm;
            LstAlarms.ScrollIntoView(alarm);
            TxtAlarmName.Focus();
            TxtAlarmName.SelectAll();
        }

        private void BtnAddAlarm_Click(object sender, RoutedEventArgs e) =>
            AddAlarm(new Alarm { Name = "Alarm", Kind = AlarmKind.TimeOfDay, Color = Alarm.NextColor(_alarms), Sound = AlarmSounds.Default });

        private void BtnAddCountdown_Click(object sender, RoutedEventArgs e) =>
            AddAlarm(new Alarm { Name = "Timer", Kind = AlarmKind.Countdown, Color = Alarm.NextColor(_alarms), Sound = "Kitchen timer" });

        private void BtnAddPomodoro_Click(object sender, RoutedEventArgs e) => AddAlarm(Alarm.NewPomodoro(_alarms));

        private void BtnDeleteAlarm_Click(object sender, RoutedEventArgs e)
        {
            int index = LstAlarms.SelectedIndex;
            if (index < 0) return;
            _alarms.RemoveAt(index);
            LstAlarms.SelectedIndex = Math.Min(index, _alarms.Count - 1);
        }

        private void LstAlarms_SelectionChanged(object sender, SelectionChangedEventArgs e) => SyncEditor();

        // ── Editor ─────────────────────────────────────────────────────────────
        /// <summary>Fills the fields that aren't data-bound: days, colours and sound.</summary>
        private void SyncEditor()
        {
            StopPreview();
            var alarm = SelectedAlarm;
            PnlEditor.Visibility  = alarm != null ? Visibility.Visible : Visibility.Collapsed;
            TxtNoAlarm.Visibility = alarm == null ? Visibility.Visible : Visibility.Collapsed;
            BtnDeleteAlarm.IsEnabled = alarm != null;
            if (alarm == null) return;

            _syncingEditor = true;
            foreach (var box in _dayBoxes) box.IsChecked = alarm.Days.HasFlag((AlarmDays)box.Tag);
            TxtAlarmColor.Text = alarm.Color;
            TxtBreakColor.Text = alarm.BreakColor;
            FillSounds(alarm.Sound);
            _syncingEditor = false;
        }

        private void DaysChanged()
        {
            if (SelectedAlarm is { } alarm)
                alarm.Days = _dayBoxes.Where(b => b.IsChecked == true).Aggregate(AlarmDays.None, (days, b) => days | (AlarmDays)b.Tag);
        }

        private void EditColor(ColorBox box, Action<Alarm, string> set)
        {
            // While the text isn't a colour yet, the alarm keeps the one it had
            if (!_syncingEditor && SelectedAlarm is { } alarm && ColorBox.TryParse(box.Text, out _))
                set(alarm, box.Text.Trim());
        }

        // ── Sound ──────────────────────────────────────────────────────────────
        private void FillSounds(string selected)
        {
            var names = AlarmSounds.Names.ToList();
            if (AlarmSounds.IsFile(selected)) names.Add(selected);
            else if (!names.Contains(selected)) selected = AlarmSounds.Default;
            names.Add(BrowseSound);
            CmbSound.ItemsSource  = names;
            CmbSound.SelectedItem = selected;
        }

        private void CmbSound_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_syncingEditor || SelectedAlarm is not { } alarm || CmbSound.SelectedItem is not string sound) return;

            if (sound == BrowseSound)
            {
                var dlg = new OpenFileDialog
                {
                    Title  = "Select alarm sound",
                    Filter = "Sound files|*.wav;*.mp3;*.wma;*.m4a;*.aac;*.flac|All files|*.*"
                };
                if (dlg.ShowDialog(this) == true) alarm.Sound = dlg.FileName;

                _syncingEditor = true;
                FillSounds(alarm.Sound);
                _syncingEditor = false;
            }
            else
            {
                alarm.Sound = sound;
            }
            if (_previewing) StartPreview();
        }

        private void BtnPreview_Click(object sender, RoutedEventArgs e)
        {
            if (_previewing) StopPreview();
            else StartPreview();
        }

        private void StartPreview()
        {
            if (SelectedAlarm is not { } alarm) return;
            _previewPlayer.Play(alarm.Sound, SldAlarmVolume.Value);
            _previewing = true;
            BtnPreview.Content = "■  Stop";
        }

        private void StopPreview()
        {
            if (!_previewing) return;
            _previewPlayer.Stop();
            _previewing = false;
            BtnPreview.Content = "▶  Play";
        }

        private void SldAlarmVolume_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_loading || TxtAlarmVolumeVal == null) return;
            TxtAlarmVolumeVal.Text = $"{SldAlarmVolume.Value:P0}";
            if (_previewing) StartPreview();
        }
    }

    /// <summary>Accepts a whole number from Min to Max.</summary>
    public sealed class IntRangeRule : ValidationRule
    {
        public int Min { get; set; }
        public int Max { get; set; }

        public override ValidationResult Validate(object value, CultureInfo cultureInfo) =>
            int.TryParse(value as string, out int number) && number >= Min && number <= Max
                ? ValidationResult.ValidResult
                : new ValidationResult(false, $"Enter a whole number from {Min} to {Max}.");
    }

    /// <summary>Accepts a time such as 7:30, 07.30 or 0730.</summary>
    public sealed class TimeRule : ValidationRule
    {
        internal static bool TryParse(string? text, out TimeOnly time) =>
            TimeOnly.TryParseExact(text?.Trim().Replace('.', ':'), ["H:mm", "HHmm"],
                                   CultureInfo.InvariantCulture, DateTimeStyles.None, out time);

        public override ValidationResult Validate(object value, CultureInfo cultureInfo) =>
            TryParse(value as string, out _)
                ? ValidationResult.ValidResult
                : new ValidationResult(false, "Enter a time from 00:00 to 23:59, such as 07:30.");
    }

    public sealed class TimeConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
            value is TimeOnly time ? time.ToString("HH:mm", CultureInfo.InvariantCulture) : "";

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
            TimeRule.TryParse(value as string, out var time) ? time : DependencyProperty.UnsetValue;
    }

    /// <summary>A colour as text to a brush; grey if it isn't a colour.</summary>
    public sealed class ColorTextConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
            new System.Windows.Media.SolidColorBrush(
                ColorBox.TryParse(value as string ?? "", out var color) ? color : System.Windows.Media.Colors.Gray);

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }
}

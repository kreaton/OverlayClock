using System;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using OverlayClock.Models;
using OverlayClock.Services;

namespace OverlayClock.Views
{
    /// <summary>
    /// Edits a copy of the settings, and saves it on Apply &amp; Close. The Alarms tab is in SettingsWindow.Alarms.cs.
    /// </summary>
    public partial class SettingsWindow : Window
    {
        private readonly ClockSettings _live;      // the settings the clock is running with
        private ClockSettings _settings;           // the copy edited here
        private bool _loading = true;

        public SettingsWindow(ClockSettings settings)
        {
            InitializeComponent();
            _live = settings;
            _settings = CloneSettings(settings);
            PopulateControls();
            PopulateAlarms();
            _loading = false;
        }

        // ── Populate all controls from _settings ───────────────────────────────
        private void PopulateControls()
        {
            // Image path
            TxtImagePath.Text = string.IsNullOrWhiteSpace(_settings.ClockFaceImagePath)
                ? "(using built-in default face)"
                : _settings.ClockFaceImagePath;

            // Clock modes
            var presets = ClockMode.AllPresets();
            CmbMode.ItemsSource   = presets.Select(m => m.Name).ToArray();
            CmbMode.SelectedIndex = Math.Clamp(_settings.ClockModeIndex, 0, presets.Length - 1);
            CmbMode.SelectionChanged += CmbMode_SelectionChanged;
            UpdateModeDescription();

            // Custom mode values
            var custom = _settings.CustomMode ?? ClockMode.Standard12Hour();
            TxtCustomHours.Text      = custom.HoursPerDay.ToString();
            TxtCustomMinutes.Text    = custom.MinutesPerHour.ToString();
            TxtCustomSeconds.Text    = custom.SecondsPerMinute.ToString();
            TxtCustomMajorTicks.Text = custom.MajorTicks.ToString();
            TxtCustomMinorTicks.Text = custom.MinorTicksPerSegment.ToString();
            TxtCustomRotations.Text  = custom.RotationsPerDay.ToString();

            // Expanded means "use the custom system", so without this a custom system would be lost on Apply
            ExpCustom.IsExpanded = _settings.ClockModeIndex < 0 && _settings.CustomMode != null;

            // Time zones
            var zones = TimeZoneInfo.GetSystemTimeZones();
            CmbTimeZone.ItemsSource   = zones.Select(z => z.DisplayName).ToArray();
            var currentZone = _settings.ActiveTimeZone();
            CmbTimeZone.SelectedIndex = zones
                .Select((z, i) => (z, i))
                .FirstOrDefault(t => t.z.Id == currentZone.Id).i;

            // Face opacity, colour and rim
            SldFaceOpacity.Value   = _settings.FaceOpacity;
            TxtFaceOpacityVal.Text = $"{_settings.FaceOpacity:P0}";
            TxtFaceColor.Text      = _settings.FaceColor;
            TxtFaceColor2.Text     = _settings.FaceColor2;
            CmbFaceGradient.SelectedIndex = (int)_settings.FaceGradient;
            TxtRimColor.Text       = _settings.RimColor;
            SldRimWidth.Value      = Math.Clamp(_settings.RimWidth, 0, 9);
            TxtRimWidthVal.Text    = $"{(int)SldRimWidth.Value} px";

            // Scale
            SldScale.Value   = _settings.ScaleFactor;
            TxtScaleVal.Text = $"{_settings.ScaleFactor:P0}";

            // Opacity
            SldOpacity.Value   = _settings.WindowOpacity;
            TxtOpacityVal.Text = $"{_settings.WindowOpacity:P0}";

            // Startup (read from the registry, not the settings file)
            ChkStartWithWindows.IsChecked = StartupManager.IsEnabled();

            // Checkboxes
            ChkAlwaysOnTop.IsChecked = _settings.AlwaysOnTop;
            ChkShowSeconds.IsChecked = _settings.ShowSeconds;
            ChkShowDate.IsChecked    = _settings.ShowDate;
            ChkShowMajor.IsChecked   = _settings.ShowMajorTicks;
            ChkShowMinor.IsChecked   = _settings.ShowMinorTicks;

            // Colours
            TxtHourColor.Text       = _settings.HourHandColor;
            TxtMinuteColor.Text     = _settings.MinuteHandColor;
            TxtSecondColor.Text     = _settings.SecondHandColor;
            TxtMajorTickColor.Text  = _settings.MajorTickColor;
            TxtMinorTickColor.Text  = _settings.MinorTickColor;
            TxtDateColor.Text       = _settings.DateColor;
            TxtCenterDotColor.Text  = _settings.CenterDotColor;

            // About
            // "1.1.0+b200c56e..." - the part after + is the git commit the build was made from
            var version = (Assembly.GetExecutingAssembly()
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0")
                .Split('+', 2);
            var commit = version.Length > 1 ? $" · {version[1][..Math.Min(7, version[1].Length)]}" : "";
            TxtVersion.Text = $"Overlay Clock {version[0]}{commit}";
            TxtRuntime.Text = RuntimeInformation.FrameworkDescription;

            // Thickness sliders
            SldHourThick.Value   = _settings.HourHandThickness;
            SldMinuteThick.Value = _settings.MinuteHandThickness;
            SldSecondThick.Value = _settings.SecondHandThickness;
            TxtHourThick.Text    = $"{_settings.HourHandThickness:F1}×";
            TxtMinuteThick.Text  = $"{_settings.MinuteHandThickness:F1}×";
            TxtSecondThick.Text  = $"{_settings.SecondHandThickness:F1}×";
        }

        private void UpdateModeDescription()
        {
            var presets = ClockMode.AllPresets();
            if (CmbMode.SelectedIndex >= 0 && CmbMode.SelectedIndex < presets.Length)
                TxtModeDesc.Text = presets[CmbMode.SelectedIndex].Description;
        }

        // ── Event handlers ─────────────────────────────────────────────────────
        private void CmbMode_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            UpdateModeDescription();
        }

        private void ExpCustom_Expanded(object sender, RoutedEventArgs e)
        {
            // Auto-select "Custom" slot — if user fills this in we use index -1
        }

        private void SldScale_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_loading || TxtScaleVal == null) return;
            TxtScaleVal.Text = $"{SldScale.Value:P0}";
        }

        private void SldOpacity_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_loading || TxtOpacityVal == null) return;
            TxtOpacityVal.Text = $"{SldOpacity.Value:P0}";
        }

        private void SldFaceOpacity_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_loading || TxtFaceOpacityVal == null) return;
            TxtFaceOpacityVal.Text = $"{SldFaceOpacity.Value:P0}";
        }

        private void CmbFaceGradient_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            bool graded = CmbFaceGradient.SelectedIndex > 0;
            RowFaceColor2.Visibility = graded ? Visibility.Visible : Visibility.Collapsed;

            // A gradient replaces the image, so it needs a colour to start from
            if (!_loading && graded && string.IsNullOrWhiteSpace(TxtFaceColor.Text))
                TxtFaceColor.Text = "#FFFFFF";
        }

        private void SldRimWidth_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_loading || TxtRimWidthVal == null) return;
            TxtRimWidthVal.Text = $"{(int)SldRimWidth.Value} px";
        }

        private void SldThick_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_loading) return;
            if (TxtHourThick   != null) TxtHourThick.Text   = $"{SldHourThick.Value:F1}×";
            if (TxtMinuteThick != null) TxtMinuteThick.Text = $"{SldMinuteThick.Value:F1}×";
            if (TxtSecondThick != null) TxtSecondThick.Text = $"{SldSecondThick.Value:F1}×";
        }

        private void BtnBrowse_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Title  = "Select Clock Face Image",
                Filter = "Image files|*.png;*.jpg;*.jpeg;*.bmp;*.gif|All files|*.*"
            };
            if (dlg.ShowDialog() == true)
            {
                _settings.ClockFaceImagePath = dlg.FileName;
                TxtImagePath.Text = dlg.FileName;
                ClearFaceColor();
            }
        }

        private void BtnClearImage_Click(object sender, RoutedEventArgs e)
        {
            _settings.ClockFaceImagePath = "";
            TxtImagePath.Text = "(using built-in default face)";
            ClearFaceColor();
        }

        // A face colour hides the image, so the image just chosen wouldn't be seen
        private void ClearFaceColor()
        {
            CmbFaceGradient.SelectedIndex = (int)FaceGradient.None;
            TxtFaceColor.Text = "";
        }

        private void BtnOK_Click(object sender, RoutedEventArgs e)
        {
            if (!ValidateCustomMode() || !ValidateAlarms()) return;

            // Gather all control values back into _settings
            _settings.ScaleFactor    = SldScale.Value;
            _settings.WindowOpacity  = SldOpacity.Value;
            _settings.FaceOpacity    = SldFaceOpacity.Value;
            _settings.FaceColor      = TxtFaceColor.Text.Trim();
            _settings.FaceColor2     = TxtFaceColor2.Text.Trim();
            _settings.FaceGradient   = (FaceGradient)CmbFaceGradient.SelectedIndex;
            _settings.RimColor       = TxtRimColor.Text.Trim();
            _settings.RimWidth       = (int)Math.Round(SldRimWidth.Value);
            _settings.AlwaysOnTop    = ChkAlwaysOnTop.IsChecked == true;
            _settings.ShowSeconds    = ChkShowSeconds.IsChecked == true;
            _settings.ShowDate       = ChkShowDate.IsChecked == true;
            _settings.ShowMajorTicks = ChkShowMajor.IsChecked == true;
            _settings.ShowMinorTicks = ChkShowMinor.IsChecked == true;

            _settings.HourHandColor    = TxtHourColor.Text.Trim();
            _settings.MinuteHandColor  = TxtMinuteColor.Text.Trim();
            _settings.SecondHandColor  = TxtSecondColor.Text.Trim();
            _settings.MajorTickColor   = TxtMajorTickColor.Text.Trim();
            _settings.MinorTickColor   = TxtMinorTickColor.Text.Trim();
            _settings.DateColor        = TxtDateColor.Text.Trim();
            _settings.CenterDotColor   = TxtCenterDotColor.Text.Trim();

            _settings.HourHandThickness   = SldHourThick.Value;
            _settings.MinuteHandThickness = SldMinuteThick.Value;
            _settings.SecondHandThickness = SldSecondThick.Value;

            // Clock mode
            _settings.ClockModeIndex = CmbMode.SelectedIndex;

            // Custom mode (only use if expander is expanded and fields have values)
            if (ExpCustom.IsExpanded)
            {
                _settings.ClockModeIndex = -1;
                _settings.CustomMode = new ClockMode
                {
                    Name               = "Custom",
                    Description        = "User-defined",
                    HoursPerDay        = int.Parse(TxtCustomHours.Text),
                    MinutesPerHour     = int.Parse(TxtCustomMinutes.Text),
                    SecondsPerMinute   = int.Parse(TxtCustomSeconds.Text),
                    MajorTicks         = int.Parse(TxtCustomMajorTicks.Text),
                    MinorTicksPerSegment = int.Parse(TxtCustomMinorTicks.Text),
                    RotationsPerDay    = int.Parse(TxtCustomRotations.Text)
                };
            }

            // Time zone
            var zones = TimeZoneInfo.GetSystemTimeZones().ToArray();
            if (CmbTimeZone.SelectedIndex >= 0 && CmbTimeZone.SelectedIndex < zones.Length)
                _settings.TimeZoneId = zones[CmbTimeZone.SelectedIndex].Id;

            GatherAlarms(_live);
            _settings.Save();

            bool startWithWindows = ChkStartWithWindows.IsChecked == true;
            if (startWithWindows != StartupManager.IsEnabled())
            {
                try { StartupManager.SetEnabled(startWithWindows); }
                catch (Exception ex)
                {
                    MessageBox.Show(this, $"Could not change the startup setting: {ex.Message}", "Overlay Clock",
                                    MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }

            DialogResult = true;
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }

        // Links in the About section open in the default browser.
        private void Link_RequestNavigate(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // No browser registered; nothing more to do.
            }
            e.Handled = true;
        }

        // ── Helpers ────────────────────────────────────────────────────────────
        /// <summary>Shows the first invalid number of the custom time system and returns false, or returns true if all are fine.</summary>
        private bool ValidateCustomMode()
        {
            if (!ExpCustom.IsExpanded) return true;      // not used

            (TextBox Box, string Label, ClockMode.Range Range)[] fields =
            [
                (TxtCustomHours,      "Hours per day",           ClockMode.HoursPerDayRange),
                (TxtCustomMinutes,    "Minutes per hour",        ClockMode.MinutesPerHourRange),
                (TxtCustomSeconds,    "Seconds per minute",      ClockMode.SecondsPerMinuteRange),
                (TxtCustomMajorTicks, "Major ticks",             ClockMode.MajorTicksRange),
                (TxtCustomMinorTicks, "Minor ticks per segment", ClockMode.MinorTicksPerSegmentRange),
                (TxtCustomRotations,  "Rotations per day",       ClockMode.RotationsPerDayRange)
            ];
            foreach (var (box, label, range) in fields)
            {
                if (!int.TryParse(box.Text, out int value) || value != range.Clamp(value))
                    return Refuse(TabGeneral, box, $"{label}: enter a whole number from {range.Min} to {range.Max}.");
            }
            return true;
        }

        /// <summary>Shows what is wrong with a field, and goes to it. Always returns false.</summary>
        private bool Refuse(TabItem tab, TextBox box, string message)
        {
            Tabs.SelectedItem = tab;
            MessageBox.Show(this, message, "Overlay Clock", MessageBoxButton.OK, MessageBoxImage.Warning);
            box.Focus();
            box.SelectAll();
            return false;
        }

        private static int ParseInt(string s, int fallback)
        {
            return int.TryParse(s, out var v) && v > 0 ? v : fallback;
        }

        private static ClockSettings CloneSettings(ClockSettings s)
        {
            // Simple JSON round-trip clone
            var json = System.Text.Json.JsonSerializer.Serialize(s);
            return System.Text.Json.JsonSerializer.Deserialize<ClockSettings>(json) ?? new ClockSettings();
        }
    }
}

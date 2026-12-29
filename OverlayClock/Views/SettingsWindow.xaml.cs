using System;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;
using OverlayClock.Models;
using OverlayClock.Services;

namespace OverlayClock.Views
{
    /// <summary>
    /// Edits a copy of the settings, and saves it on Apply &amp; Close. Until then the clock previews the changes. The Alarms tab is in SettingsWindow.Alarms.cs.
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
            WatchForChanges();
        }

        // ── Preview on the clock ───────────────────────────────────────────────
        private ClockSettings? _preview;      // the last one shown
        private bool _previewQueued, _closed;

        /// <summary>Raised with a copy of the settings as they would be if they were applied now.</summary>
        public event Action<ClockSettings>? PreviewChanged;

        /// <summary>True once the user has chosen Apply &amp; Close and the settings are saved.</summary>
        public bool Applied { get; private set; }

        // The events of all controls pass through the window, so a new control is previewed without extra code
        private void WatchForChanges()
        {
            RoutedEventHandler changed = (_, _) => QueuePreview();
            AddHandler(TextBoxBase.TextChangedEvent, new TextChangedEventHandler((_, _) => QueuePreview()));
            AddHandler(RangeBase.ValueChangedEvent, new RoutedPropertyChangedEventHandler<double>((_, _) => QueuePreview()));
            AddHandler(Selector.SelectionChangedEvent, new SelectionChangedEventHandler((_, _) => QueuePreview()));
            AddHandler(ButtonBase.ClickEvent, changed);
            AddHandler(Expander.ExpandedEvent, changed);
            AddHandler(Expander.CollapsedEvent, changed);
            // The alarm's times and numbers are taken over when the cursor leaves the field
            AddHandler(Keyboard.LostKeyboardFocusEvent, new KeyboardFocusChangedEventHandler((_, _) => QueuePreview()));
            Closed += (_, _) => _closed = true;
        }

        /// <summary>Updates the preview soon; many changes at once, as when dragging a slider, give one update.</summary>
        public void QueuePreview()
        {
            if (_previewQueued || _closed) return;
            _previewQueued = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
            {
                _previewQueued = false;
                if (_closed) return;
                var preview = CloneSettings(_settings);
                Gather(preview, previous: _preview ?? _settings);
                GatherAlarms(preview, CloneSettings(new ClockSettings { Alarms = [.. _alarms] }).Alarms);
                _preview = preview;
                PreviewChanged?.Invoke(preview);
            });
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

            // Opacity of the parts
            SldFaceOpacity.Value  = _settings.FaceOpacity;
            SldHandsOpacity.Value = _settings.HandsOpacity;
            SldTicksOpacity.Value = _settings.TicksOpacity;
            ShowPartOpacities();

            // Face colour and rim
            TxtFaceColor.Text      = _settings.FaceColor;
            TxtFaceColor2.Text     = _settings.FaceColor2;
            CmbFaceGradient.SelectedIndex = (int)_settings.FaceGradient;
            TxtRimColor.Text       = _settings.RimColor;
            SldRimWidth.Value      = Math.Clamp(_settings.RimWidth, 0, 9);
            TxtRimWidthVal.Text    = $"{(int)SldRimWidth.Value} px";

            // Size; the text box next to the slider is bound to it
            SldSize.Minimum = ClockSettings.MinClockSize;
            SldSize.Maximum = ClockSettings.MaxClockSize;
            SldSize.Value   = _settings.ClockSize;

            // Overall opacity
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

        // A typed size is used when the cursor leaves the field, or on Enter
        private void TxtSize_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) TxtSize.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
        }

        private void SldOpacity_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_loading || TxtOpacityVal == null) return;
            TxtOpacityVal.Text = $"{SldOpacity.Value:P0}";
        }

        private void SldPartOpacity_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!_loading) ShowPartOpacities();
        }

        private void ShowPartOpacities()
        {
            TxtFaceOpacityVal.Text  = $"{SldFaceOpacity.Value:P0}";
            TxtHandsOpacityVal.Text = $"{SldHandsOpacity.Value:P0}";
            TxtTicksOpacityVal.Text = $"{SldTicksOpacity.Value:P0}";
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

            Gather(_settings);
            GatherAlarms(_settings, _alarms);

            // The clock can be dragged while this window is open
            _settings.WindowLeft = _live.WindowLeft;
            _settings.WindowTop  = _live.WindowTop;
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

            Applied = true;
            Close();
        }

        /// <summary>
        /// Puts the values of all controls except the alarms into <paramref name="target"/>. For a preview, a colour or
        /// custom time system that is only half typed keeps its value from <paramref name="previous"/>.
        /// </summary>
        private void Gather(ClockSettings target, ClockSettings? previous = null)
        {
            target.ClockSize      = (int)Math.Round(SldSize.Value);
            target.WindowOpacity  = SldOpacity.Value;
            target.FaceOpacity    = SldFaceOpacity.Value;
            target.HandsOpacity   = SldHandsOpacity.Value;
            target.TicksOpacity   = SldTicksOpacity.Value;
            target.FaceColor      = string.IsNullOrWhiteSpace(TxtFaceColor.Text) ? "" : ColorText(TxtFaceColor, previous?.FaceColor);
            target.FaceColor2     = ColorText(TxtFaceColor2, previous?.FaceColor2);
            target.FaceGradient   = (FaceGradient)CmbFaceGradient.SelectedIndex;
            target.RimColor       = ColorText(TxtRimColor, previous?.RimColor);
            target.RimWidth       = (int)Math.Round(SldRimWidth.Value);
            target.AlwaysOnTop    = ChkAlwaysOnTop.IsChecked == true;
            target.ShowSeconds    = ChkShowSeconds.IsChecked == true;
            target.ShowDate       = ChkShowDate.IsChecked == true;
            target.ShowMajorTicks = ChkShowMajor.IsChecked == true;
            target.ShowMinorTicks = ChkShowMinor.IsChecked == true;

            target.HourHandColor    = ColorText(TxtHourColor, previous?.HourHandColor);
            target.MinuteHandColor  = ColorText(TxtMinuteColor, previous?.MinuteHandColor);
            target.SecondHandColor  = ColorText(TxtSecondColor, previous?.SecondHandColor);
            target.MajorTickColor   = ColorText(TxtMajorTickColor, previous?.MajorTickColor);
            target.MinorTickColor   = ColorText(TxtMinorTickColor, previous?.MinorTickColor);
            target.DateColor        = ColorText(TxtDateColor, previous?.DateColor);
            target.CenterDotColor   = ColorText(TxtCenterDotColor, previous?.CenterDotColor);

            target.HourHandThickness   = SldHourThick.Value;
            target.MinuteHandThickness = SldMinuteThick.Value;
            target.SecondHandThickness = SldSecondThick.Value;

            // Clock mode
            target.ClockModeIndex = CmbMode.SelectedIndex;

            // Custom mode (only use if expander is expanded and fields have values)
            if (ExpCustom.IsExpanded)
            {
                target.ClockModeIndex = -1;
                if (previous != null && CustomModeError() != null)
                    target.CustomMode = previous.CustomMode;
                else
                    target.CustomMode = new ClockMode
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
                target.TimeZoneId = zones[CmbTimeZone.SelectedIndex].Id;
        }

        private static string ColorText(ColorBox box, string? previous) =>
            previous == null || ColorBox.TryParse(box.Text, out _) ? box.Text.Trim() : previous;

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            Close();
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
            return CustomModeError() is not { } error || Refuse(TabGeneral, error.Box, error.Message);
        }

        /// <summary>The first invalid number of the custom time system, or null if all are fine.</summary>
        private (TextBox Box, string Message)? CustomModeError()
        {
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
                    return (box, $"{label}: enter a whole number from {range.Min} to {range.Max}.");
            }
            return null;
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

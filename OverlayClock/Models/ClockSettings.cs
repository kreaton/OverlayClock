using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OverlayClock.Models
{
    [JsonConverter(typeof(JsonStringEnumConverter<AlarmMarkerStyle>))]
    public enum AlarmMarkerStyle { Dots, Lines }

    // How the face colour blends into the second one; the order matches the list in SettingsWindow
    [JsonConverter(typeof(JsonStringEnumConverter<FaceGradient>))]
    public enum FaceGradient { None, TopToBottom, LeftToRight, Diagonal, CentreToEdge }

    public class ClockSettings
    {
        // Path to the clock face image (PNG/JPG)
        public string ClockFaceImagePath { get; set; } = "";

        // Index into ClockMode.AllPresets(), or -1 for custom
        public int ClockModeIndex { get; set; } = 0;

        // Custom mode (used when ClockModeIndex == -1)
        public ClockMode? CustomMode { get; set; }

        // Window scale factor (1.0 = image native size)
        public double ScaleFactor { get; set; } = 0.5;

        // Always on top
        public bool AlwaysOnTop { get; set; } = true;

        // Show seconds hand
        public bool ShowSeconds { get; set; } = true;

        // Show the date on the lower part of the clock face
        public bool ShowDate { get; set; } = false;

        // Window position
        public double WindowLeft { get; set; } = 100;
        public double WindowTop { get; set; } = 100;

        // Clock hand colours
        public string HourHandColor { get; set; } = "#1A1A1A";
        public string MinuteHandColor { get; set; } = "#1A1A1A";
        public string SecondHandColor { get; set; } = "#CC2222";
        public string MajorTickColor { get; set; } = "#1A1A1A";
        public string MinorTickColor { get; set; } = "#555555";
        public string CenterDotColor { get; set; } = "#CC2222";
        public string DateColor { get; set; } = "#1A1A1A";

        // Hand thickness multipliers (relative to default)
        public double HourHandThickness { get; set; } = 1.0;
        public double MinuteHandThickness { get; set; } = 1.0;
        public double SecondHandThickness { get; set; } = 1.0;

        // Show/hide tick marks (useful if the face image already has them)
        public bool ShowMajorTicks { get; set; } = true;
        public bool ShowMinorTicks { get; set; } = true;

        // Time zone ID
        public string TimeZoneId { get; set; } = TimeZoneInfo.Local.Id;

        // Opacity of the whole window
        public double WindowOpacity { get; set; } = 1.0;

        // Opacity of the clock face only (hands, ticks and date stay as they are)
        public double FaceOpacity { get; set; } = 1.0;

        // Solid face colour (#RRGGBB or #AARRGGBB); empty = use the face image
        public string FaceColor { get; set; } = "";

        // Gradient from the face colour to a second colour; needs a face colour
        public FaceGradient FaceGradient { get; set; } = FaceGradient.None;
        public string FaceColor2 { get; set; } = "#8A8A9A";

        // Rim drawn around the face edge; width in pixels (0 = no rim)
        public string RimColor { get; set; } = "#1A1A1A";
        public int RimWidth { get; set; } = 0;

        // Alarms, and what applies to all of them
        public List<Alarm> Alarms { get; set; } = new();
        public double AlarmVolume { get; set; } = 0.8;
        public int SnoozeMinutes { get; set; } = 5;
        public bool ShowAlarmDots { get; set; } = true;
        public AlarmMarkerStyle AlarmMarkerStyle { get; set; } = AlarmMarkerStyle.Dots;
        public double AlarmMarkerSize { get; set; } = 1.0;      // relative to the default size
        public bool ShowAlarmCountdown { get; set; } = true;
        public bool FlashOnAlarm { get; set; } = true;

        // ── Persistence ────────────────────────────────────────────────────────

        private static string SettingsPath { get; set; } =
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "OverlayClock",
                "settings.json");

        public static ClockSettings Load()
        {
            try
            {
                if (File.Exists(SettingsPath))
                {
                    var json = File.ReadAllText(SettingsPath);
                    var settings = JsonSerializer.Deserialize<ClockSettings>(json) ?? new ClockSettings();
                    settings.Alarms = settings.Alarms?.FindAll(a => a != null) ?? new();
                    settings.SnoozeMinutes = Math.Clamp(settings.SnoozeMinutes, 1, 120);
                    return settings;
                }
            }
            catch { /* fall through to defaults */ }
            return new ClockSettings();
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
                var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(SettingsPath, json);
            }
            catch { /* ignore save errors */ }
        }

        public ClockMode ActiveMode()
        {
            var presets = ClockMode.AllPresets();
            if (ClockModeIndex >= 0 && ClockModeIndex < presets.Length)
                return presets[ClockModeIndex];
            return CustomMode ?? ClockMode.Standard12Hour();
        }

        public TimeZoneInfo ActiveTimeZone()
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId); }
            catch { return TimeZoneInfo.Local; }
        }
    }
}

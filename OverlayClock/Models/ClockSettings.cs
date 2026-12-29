using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;

namespace OverlayClock.Models
{
    /// <summary>How alarms are marked on the clock face.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter<AlarmMarkerStyle>))]
    public enum AlarmMarkerStyle { Dots, Lines }

    /// <summary>How the face colour blends into the second one. The order matches the list in SettingsWindow.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter<FaceGradient>))]
    public enum FaceGradient { None, TopToBottom, LeftToRight, Diagonal, CentreToEdge }

    /// <summary>
    /// All preferences and alarms, saved as one JSON file. The clock draws from one of these; the Settings window
    /// edits a copy. See docs/ARCHITECTURE.md for how the file is saved and recovered.
    /// </summary>
    public class ClockSettings
    {
        // Path to the clock face image (PNG/JPG)
        public string ClockFaceImagePath { get; set; } = "";

        // Index into ClockMode.AllPresets(), or -1 for custom
        public int ClockModeIndex { get; set; } = 0;

        // Custom mode (used when ClockModeIndex == -1)
        public ClockMode? CustomMode { get; set; }

        // Width and height of the clock face in screen pixels, whatever the scaling of the monitor
        public const int MinClockSize = 80, MaxClockSize = 2000;
        public int ClockSize { get; set; } = 256;

        // Size in files from older versions, relative to the image; see ConvertScaleFactor
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public double? ScaleFactor { get; set; }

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

        // Opacity of the whole window, on top of the ones below (0 = invisible, 1 = solid)
        public double WindowOpacity { get; set; } = 1.0;

        // Opacity of each part of the clock; the rim, date and alarms stay as they are
        public double FaceOpacity { get; set; } = 1.0;
        public double HandsOpacity { get; set; } = 1.0;
        public double TicksOpacity { get; set; } = 1.0;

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

        internal static string SettingsPath { get; set; } =
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "OverlayClock",
                "settings.json");

        // The settings before the last save, used if the file turns out to be damaged
        private static string BackupPath => Path.ChangeExtension(SettingsPath, ".backup.json");

        private static readonly JsonSerializerOptions ReadOptions = new()
        {
            // Easy to get wrong when editing by hand
            AllowTrailingCommas = true,
            ReadCommentHandling = JsonCommentHandling.Skip
        };
        private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

        // False while the file on disk is damaged, so that it never replaces the backup
        private static bool _fileIsGood;

        /// <summary>What to tell the user if the settings file was damaged when the app started; otherwise null.</summary>
        public static string? LoadProblem { get; private set; }

        public static ClockSettings Load()
        {
            if (!File.Exists(SettingsPath)) return new ClockSettings();
            if (TryRead(SettingsPath) is { } settings)
            {
                _fileIsGood = true;
                return settings;
            }

            // Keep the damaged file, because the next save overwrites it
            _fileIsGood = false;
            var damagedPath = Path.ChangeExtension(SettingsPath, ".damaged.json");
            bool kept = true;
            try { File.Copy(SettingsPath, damagedPath, overwrite: true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { kept = false; }

            var backup = TryRead(BackupPath);
            LoadProblem = "The settings file couldn't be read. "
                + (backup != null ? "Your previous settings and alarms are used instead." : "The default settings are used instead.")
                + (kept ? $"\n\nThe damaged file was kept as:\n{damagedPath}" : "");
            return backup ?? new ClockSettings();
        }

        private static ClockSettings? TryRead(string path)
        {
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    if (JsonSerializer.Deserialize<ClockSettings>(File.ReadAllText(path), ReadOptions) is not { } settings) return null;
                    settings.Alarms = settings.Alarms?.FindAll(a => a != null) ?? new();
                    settings.SnoozeMinutes = Math.Clamp(settings.SnoozeMinutes, 1, 120);
                    settings.ClockSize = Math.Clamp(settings.ClockSize, MinClockSize, MaxClockSize);
                    return settings;
                }
                catch (IOException) when (attempt < 5 && File.Exists(path))
                {
                    Thread.Sleep(50);      // in use by another program, such as a backup or virus scanner
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
                {
                    return null;
                }
            }
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);

                // Written in full before it replaces the old file, so a crash or power cut can't leave half a file
                var newPath = SettingsPath + ".new";
                using (var stream = File.Create(newPath))
                {
                    JsonSerializer.Serialize(stream, this, WriteOptions);
                    stream.Flush(flushToDisk: true);
                }

                if (_fileIsGood && File.Exists(SettingsPath)) File.Copy(SettingsPath, BackupPath, overwrite: true);
                File.Move(newPath, SettingsPath, overwrite: true);
                _fileIsGood = true;
            }
            catch { /* ignore save errors */ }
        }

        /// <summary>
        /// Turns the scale from an older version's file into the size in pixels it gave, so the clock doesn't change size.
        /// </summary>
        public void ConvertScaleFactor(double imageSize, double pixelsPerUnit)
        {
            if (ScaleFactor is not { } scale) return;
            ClockSize = (int)Math.Round(Math.Clamp(imageSize * scale * pixelsPerUnit, MinClockSize, MaxClockSize));
            ScaleFactor = null;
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

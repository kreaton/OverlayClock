using OverlayClock.Models;

namespace OverlayClock.Tests;

public sealed class ClockSettingsTests : IDisposable
{
    private readonly TempFolder _temp = new();
    private readonly string _realPath = ClockSettings.SettingsPath;
    private string FilePath => ClockSettings.SettingsPath;

    public ClockSettingsTests() => ClockSettings.SettingsPath = _temp.File(@"OverlayClock\settings.json");

    public void Dispose()
    {
        ClockSettings.SettingsPath = _realPath;
        _temp.Dispose();
    }

    [Fact]
    public void Saved_settings_and_running_alarms_come_back()
    {
        var due = new DateTime(2026, 1, 5, 7, 0, 0, DateTimeKind.Utc);
        new ClockSettings
        {
            ClockSize = 333, HandsOpacity = 0.4, TicksOpacity = 0, FaceGradient = FaceGradient.Diagonal,
            Alarms = [new Alarm { Name = "Tea", Kind = AlarmKind.Pomodoro, Days = AlarmDays.Weekend, DueUtc = due, Phase = PomodoroPhase.ShortBreak, Round = 3 }],
        }.Save();

        var loaded = ClockSettings.Load();
        Assert.Equal((333, 0.4, 0.0, FaceGradient.Diagonal), (loaded.ClockSize, loaded.HandsOpacity, loaded.TicksOpacity, loaded.FaceGradient));
        var alarm = Assert.Single(loaded.Alarms);
        Assert.Equal(("Tea", AlarmKind.Pomodoro, AlarmDays.Weekend, due, PomodoroPhase.ShortBreak, 3),
            (alarm.Name, alarm.Kind, alarm.Days, alarm.DueUtc, alarm.Phase, alarm.Round));
        Assert.Equal(DateTimeKind.Utc, alarm.DueUtc!.Value.Kind);
        Assert.False(File.Exists(FilePath + ".new"));
    }

    [Fact]
    public void A_damaged_file_gives_the_previous_settings_and_is_kept()
    {
        new ClockSettings { SnoozeMinutes = 7 }.Save();
        ClockSettings.Load();
        new ClockSettings { SnoozeMinutes = 8 }.Save();        // 7 is now the backup
        File.WriteAllText(FilePath, "{ \"SnoozeMinutes\": 9, ");

        var loaded = ClockSettings.Load();
        Assert.Equal(7, loaded.SnoozeMinutes);
        Assert.Contains("previous settings", ClockSettings.LoadProblem);
        Assert.True(File.Exists(Path.ChangeExtension(FilePath, ".damaged.json")));

        // The damaged file must not become the backup
        loaded.Save();
        File.WriteAllText(FilePath, "damaged again");
        Assert.Equal(7, ClockSettings.Load().SnoozeMinutes);
    }

    [Fact]
    public void A_file_edited_by_hand_may_have_comments_and_odd_values()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, """
            {
              // my clock
              "SnoozeMinutes": 0,
              "Alarms": [ null, { "Name": null, "Minutes": 5000 }, ],
            }
            """);
        var loaded = ClockSettings.Load();
        Assert.Equal(1, loaded.SnoozeMinutes);
        var alarm = Assert.Single(loaded.Alarms);
        Assert.Equal(("", 1440), (alarm.Name, alarm.Minutes));
    }

    [Theory]
    [InlineData("0.4", 1.0, 205)]
    [InlineData("0.4", 1.5, 307)]
    [InlineData("0.01", 1.0, 80)]
    public void The_scale_from_an_older_version_becomes_a_size_in_pixels(string scale, double pixelsPerUnit, int expected)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, $"{{ \"ScaleFactor\": {scale} }}");
        var loaded = ClockSettings.Load();
        loaded.ConvertScaleFactor(512, pixelsPerUnit);
        Assert.Equal(expected, loaded.ClockSize);

        // Only once: the scale is no longer in the file, and a size chosen later stays
        loaded.ClockSize = 400;
        loaded.Save();
        Assert.DoesNotContain("ScaleFactor", File.ReadAllText(FilePath));
        loaded = ClockSettings.Load();
        loaded.ConvertScaleFactor(512, pixelsPerUnit);
        Assert.Equal(400, loaded.ClockSize);
    }

    [Fact]
    public void Without_a_file_the_defaults_are_used() => Assert.Equal(5, ClockSettings.Load().SnoozeMinutes);

    [Fact]
    public void An_unknown_mode_or_time_zone_falls_back()
    {
        var settings = new ClockSettings { ClockModeIndex = 99, TimeZoneId = "Nowhere/None" };
        Assert.Equal("Standard 12-Hour", settings.ActiveMode().Name);
        Assert.Equal(TimeZoneInfo.Local, settings.ActiveTimeZone());
        settings.ClockModeIndex = -1;
        settings.CustomMode = new ClockMode { Name = "Mine" };
        Assert.Equal("Mine", settings.ActiveMode().Name);
    }
}

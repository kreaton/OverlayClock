using System.Windows.Media;
using OverlayClock.Models;
using OverlayClock.Services;
using OverlayClock.Views;

namespace OverlayClock.Tests;

public class ClockModelTests
{
    private static DateTime At(int hour, int minute = 0) => new(2026, 1, 5, hour, minute, 0, DateTimeKind.Utc);

    private static void AssertAngles(ClockMode mode, DateTime utc, double hour, double minute)
    {
        var angles = mode.GetAngles(utc, TimeZoneInfo.Utc);
        Assert.Equal(hour, angles.HourAngle, 6);
        Assert.Equal(minute, angles.MinuteAngle, 6);
    }

    [Fact]
    public void Hands_point_the_right_way()
    {
        AssertAngles(ClockMode.Standard12Hour(), At(6, 30), 195, 180);
        AssertAngles(ClockMode.Standard12Hour(), At(18, 30), 195, 180);
        AssertAngles(ClockMode.Standard24Hour(), At(6, 30), 97.5, 180);
        AssertAngles(ClockMode.Decimal10Hour(), At(12), 180, 0);
        AssertAngles(ClockMode.Industrial6Hour(), At(9), 180, 0);
    }

    [Fact]
    public void Internet_time_ignores_the_time_zone()
    {
        var tokyo = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tokyo");
        Assert.Equal(180, ClockMode.Swatch().GetAngles(At(11), tokyo).HourAngle, 6);     // 12:00 at UTC+1 = @500
    }

    [Fact]
    public void Values_edited_by_hand_are_kept_within_limits()
    {
        var mode = new ClockMode { HoursPerDay = 0, MajorTicks = 99999, MinorTicksPerSegment = -1 };
        Assert.Equal((1, 100, 0), (mode.HoursPerDay, mode.MajorTicks, mode.MinorTicksPerSegment));

        var alarm = new Alarm { Minutes = 0, Rounds = 99, RingSeconds = -5, Days = (AlarmDays)255 };
        Assert.Equal((1, 12, 1, AlarmDays.EveryDay), (alarm.Minutes, alarm.Rounds, alarm.RingSeconds, alarm.Days));
    }

    [Theory]
    [InlineData(AlarmDays.None, "07:05 · once")]
    [InlineData(AlarmDays.Weekdays, "07:05 · weekdays")]
    [InlineData(AlarmDays.Weekend, "07:05 · weekends")]
    [InlineData(AlarmDays.Monday | AlarmDays.Sunday, "07:05 · Mon Sun")]
    public void An_alarm_is_summed_up_in_one_line(AlarmDays days, string summary) =>
        Assert.Equal(summary, new Alarm { Time = new(7, 5), Days = days }.Summary);

    [Fact]
    public void New_alarms_get_a_colour_of_their_own()
    {
        var alarms = new List<Alarm>();
        for (int i = 0; i < 8; i++) alarms.Add(new Alarm { Color = Alarm.NextColor(alarms).ToLowerInvariant() });
        Assert.Equal(8, alarms.Select(a => a.Color).Distinct().Count());
        Assert.NotNull(Alarm.NextColor(alarms));      // starts over when they are used up
    }

    [Fact]
    public void Every_built_in_sound_is_a_valid_wav_that_can_be_heard()
    {
        foreach (var name in AlarmSounds.Names.Where(n => n != AlarmSounds.Silent))
        {
            var wav = AlarmSounds.RenderWav(name, 1);
            Assert.Equal("RIFF"u8.ToArray(), wav[..4]);
            Assert.Equal(wav.Length - 8, BitConverter.ToInt32(wav, 4));
            Assert.Equal(wav.Length - 44, BitConverter.ToInt32(wav, 40));
            Assert.Contains(Enumerable.Range(0, (wav.Length - 44) / 2), i => Math.Abs((int)BitConverter.ToInt16(wav, 44 + i * 2)) > 20_000);
        }
    }

    [Fact]
    public void An_unknown_sound_becomes_the_default_and_volume_zero_is_silent()
    {
        Assert.Equal(AlarmSounds.RenderWav(AlarmSounds.Default, 0.5), AlarmSounds.RenderWav("no such sound", 0.5));
        Assert.All(AlarmSounds.RenderWav(AlarmSounds.Default, 0)[44..], b => Assert.Equal(0, b));
    }

    [Theory]
    [InlineData("\"C:\\Program Files\\Cal\\cal.exe\" \"%1\"", @"C:\Program Files\Cal\cal.exe")]
    [InlineData(@"C:\cal.exe %1", @"C:\cal.exe")]
    [InlineData(@"C:\cal.exe", @"C:\cal.exe")]
    [InlineData("\"broken", null)]
    public void The_program_is_found_in_an_open_command(string command, string? exe) =>
        Assert.Equal(exe, CalendarLauncher.ExecutableFrom(command));

    [Fact]
    public void Colours_are_read_with_and_without_transparency()
    {
        Assert.True(ColorBox.TryParse(" #CC2222 ", out var color));
        Assert.Equal(Color.FromRgb(0xCC, 0x22, 0x22), color);
        Assert.True(ColorBox.TryParse("#80CC2222", out color));
        Assert.Equal(0x80, color.A);
        Assert.False(ColorBox.TryParse("nonsense", out _));
        Assert.False(ColorBox.TryParse("", out _));
    }
}

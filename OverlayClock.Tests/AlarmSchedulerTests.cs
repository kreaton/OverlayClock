using OverlayClock.Models;
using OverlayClock.Services;

namespace OverlayClock.Tests;

public class AlarmSchedulerTests
{
    private static readonly TimeZoneInfo Copenhagen = TimeZoneInfo.FindSystemTimeZoneById("Europe/Copenhagen");

    // Monday 5 January 2026, 08:00 in Copenhagen
    private static readonly DateTime Now = Utc(2026, 1, 5, 7);

    private static DateTime Utc(int y, int m, int d, int h, int min = 0) => new(y, m, d, h, min, 0, DateTimeKind.Utc);

    private static Alarm Armed(Alarm alarm, DateTime? now = null)
    {
        AlarmScheduler.Arm(alarm, now ?? Now, Copenhagen);
        return alarm;
    }

    [Theory]
    [InlineData(9, 5)]      // later today
    [InlineData(8, 6)]      // right now is too late: tomorrow
    [InlineData(7, 6)]
    public void A_time_of_day_is_the_next_one_in_the_clocks_time_zone(int hour, int day) =>
        Assert.Equal(Utc(2026, 1, day, hour - 1), Armed(new Alarm { Time = new(hour, 0) }).DueUtc);

    [Fact]
    public void Repeating_alarms_skip_the_days_that_are_not_chosen()
    {
        var friday = Utc(2026, 1, 9, 12);
        Assert.Equal(Utc(2026, 1, 12, 7), Armed(new Alarm { Time = new(8, 0), Days = AlarmDays.Weekdays }, friday).DueUtc);
        // Only on Fridays, and today's has been: a whole week
        Assert.Equal(Utc(2026, 1, 16, 7), Armed(new Alarm { Time = new(8, 0), Days = AlarmDays.Friday }, friday).DueUtc);
    }

    [Fact]
    public void A_time_that_summer_time_skips_rings_right_after_the_change() =>
        Assert.Equal(Utc(2026, 3, 29, 1), Armed(new Alarm { Time = new(2, 30) }, Utc(2026, 3, 28, 22)).DueUtc);

    [Fact]
    public void An_alarm_that_is_off_is_not_scheduled() =>
        Assert.Null(Armed(new Alarm { Enabled = false, DueUtc = Now }).DueUtc);

    [Fact]
    public void Nothing_happens_before_the_alarm_is_due()
    {
        var alarm = Armed(new Alarm { Kind = AlarmKind.Countdown, Minutes = 10 });
        Assert.Null(AlarmScheduler.Check(alarm, Now.AddMinutes(9), Copenhagen));
        Assert.True(alarm.Enabled);
    }

    [Fact]
    public void A_countdown_rings_once_and_turns_off()
    {
        var alarm = Armed(new Alarm { Kind = AlarmKind.Countdown, Minutes = 10 });
        var rang = AlarmScheduler.Check(alarm, Now.AddMinutes(10), Copenhagen);
        Assert.Equal(("10 min are up.", false), (rang!.Message, rang.Missed));
        Assert.False(alarm.Enabled);
        Assert.Null(AlarmScheduler.Check(alarm, Now.AddMinutes(11), Copenhagen));
    }

    [Fact]
    public void A_repeating_alarm_moves_on_to_its_next_day()
    {
        var alarm = Armed(new Alarm { Time = new(9, 0), Days = AlarmDays.EveryDay });
        Assert.Equal("It's 09:00.", AlarmScheduler.Check(alarm, Utc(2026, 1, 5, 8), Copenhagen)!.Message);
        Assert.Equal(Utc(2026, 1, 6, 8), alarm.DueUtc);
    }

    [Theory]
    [InlineData(5, false)]
    [InlineData(6, true)]
    public void An_alarm_that_is_too_late_is_shown_as_missed(int minutesLate, bool missed)
    {
        var alarm = Armed(new Alarm { Time = new(9, 0) });
        var rang = AlarmScheduler.Check(alarm, Utc(2026, 1, 5, 8, minutesLate), Copenhagen);
        Assert.Equal(missed, rang!.Missed);
        if (missed) Assert.Equal("Missed at 09:00.", rang.Message);
    }

    private static Alarm Pomodoro(bool repeat = false) => Armed(new Alarm
        { Kind = AlarmKind.Pomodoro, FocusMinutes = 25, ShortBreakMinutes = 5, LongBreakMinutes = 15, Rounds = 2, RepeatPomodoro = repeat });

    [Fact]
    public void A_pomodoro_goes_through_its_phases_and_stops()
    {
        var alarm = Pomodoro();
        var phases = new List<(PomodoroPhase, int, double)>();
        while (alarm.DueUtc is { } due)
        {
            Assert.NotNull(AlarmScheduler.Check(alarm, due, Copenhagen));
            if (alarm.DueUtc is { } next) phases.Add((alarm.Phase, alarm.Round, (next - due).TotalMinutes));
        }
        Assert.Equal([(PomodoroPhase.ShortBreak, 1, 5), (PomodoroPhase.Focus, 2, 25), (PomodoroPhase.LongBreak, 2, 15)], phases);
        Assert.False(alarm.Enabled);
    }

    [Fact]
    public void A_missed_pomodoro_stops_instead_of_catching_up()
    {
        var alarm = Pomodoro();
        var rang = AlarmScheduler.Check(alarm, Now.AddHours(3), Copenhagen);
        Assert.True(rang!.Missed);
        Assert.False(alarm.Enabled);
    }

    [Fact]
    public void Coming_phases_are_marked_up_to_the_horizon()
    {
        var alarm = Pomodoro(repeat: true);
        var marks = AlarmScheduler.Upcoming(alarm, Now.AddMinutes(60)).ToList();
        Assert.Equal([25, 30, 55], marks.Select(m => (m.Utc - Now).TotalMinutes));
        Assert.Equal([alarm.Color, alarm.BreakColor, alarm.Color], marks.Select(m => m.Color));
        Assert.Empty(AlarmScheduler.Upcoming(new Alarm { Enabled = false }, Now));
    }

    private static Alarm Copy(Alarm a) => new() { Id = a.Id, Name = a.Name, Kind = a.Kind, Minutes = a.Minutes, Enabled = a.Enabled, DueUtc = a.DueUtc };

    [Fact]
    public void Saving_settings_does_not_restart_alarms_that_were_not_changed()
    {
        var live = Armed(new Alarm { Kind = AlarmKind.Countdown, Minutes = 10 });
        var renamed = Copy(live);
        renamed.Name = "Tea";
        var changed = Copy(live);
        changed.Minutes = 20;
        var later = Now.AddMinutes(4);

        Assert.Equal(live.DueUtc, AlarmScheduler.Merge([renamed], [Copy(live)], [live], later, Copenhagen, false).Single().DueUtc);
        Assert.Equal(later.AddMinutes(20), AlarmScheduler.Merge([changed], [Copy(live)], [live], later, Copenhagen, false).Single().DueUtc);
    }

    [Fact]
    public void Alarms_that_finished_or_appeared_while_settings_was_open_are_respected()
    {
        var gone = Armed(new Alarm { Kind = AlarmKind.Countdown });
        var snoozed = Armed(new Alarm { Kind = AlarmKind.Countdown, Name = "Snoozed" });
        var merged = AlarmScheduler.Merge([Copy(gone)], [gone], [snoozed], Now, Copenhagen, false);
        Assert.Same(snoozed, Assert.Single(merged));
    }
}

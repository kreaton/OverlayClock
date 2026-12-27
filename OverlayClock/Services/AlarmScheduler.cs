using System;
using System.Collections.Generic;
using System.Linq;
using OverlayClock.Models;

namespace OverlayClock.Services
{
    /// <summary>What to tell the user when an alarm goes off.</summary>
    /// <param name="Missed">It was due while the app was closed or the PC asleep: show it, but don't ring.</param>
    public sealed record AlarmEvent(Alarm Alarm, string Color, string Title, string Message, bool Missed);

    /// <summary>Decides when alarms go off. Has no timers or UI of its own: the caller passes in the current time.</summary>
    public static class AlarmScheduler
    {
        /// <summary>An alarm that is later than this was missed, and doesn't ring any more.</summary>
        public static readonly TimeSpan MissedAfter = TimeSpan.FromMinutes(5);

        /// <summary>Schedules the alarm from now, or clears its schedule if it is off.</summary>
        public static void Arm(Alarm alarm, DateTime utcNow, TimeZoneInfo tz)
        {
            alarm.Phase = PomodoroPhase.Focus;
            alarm.Round = 1;
            alarm.DueUtc = !alarm.Enabled ? null : alarm.Kind switch
            {
                AlarmKind.Countdown => utcNow.AddMinutes(alarm.Minutes),
                AlarmKind.Pomodoro => utcNow.AddMinutes(alarm.FocusMinutes),
                _ => NextTimeOfDay(alarm, utcNow, tz)
            };
        }

        /// <summary>If the alarm is due, moves it on to its next time (or turns it off) and returns what to show.</summary>
        public static AlarmEvent? Check(Alarm alarm, DateTime utcNow, TimeZoneInfo tz)
        {
            if (!alarm.Enabled || alarm.DueUtc is not { } due || due > utcNow) return null;

            bool missed = utcNow - due > MissedAfter;
            string at = $"{TimeZoneInfo.ConvertTimeFromUtc(due, tz):HH\\:mm}";

            if (alarm.Kind == AlarmKind.Pomodoro)
            {
                if (missed)
                {
                    TurnOff(alarm);
                    return new AlarmEvent(alarm, alarm.Color, alarm.Name,
                        $"Stopped: the clock was closed or the PC asleep at {at}.", true);
                }
                return AdvancePomodoro(alarm, utcNow, tz);
            }

            if (alarm.Kind == AlarmKind.TimeOfDay && alarm.Days != AlarmDays.None)
                alarm.DueUtc = NextTimeOfDay(alarm, utcNow, tz);
            else
                TurnOff(alarm);

            string message = missed ? $"Missed at {at}."
                : alarm.Kind == AlarmKind.Countdown ? $"{alarm.Minutes} min are up."
                : $"It's {at}.";
            return new AlarmEvent(alarm, alarm.Color, alarm.Name, message, missed);
        }

        public static void TurnOff(Alarm alarm)
        {
            alarm.Enabled = false;
            alarm.DueUtc = null;
            alarm.Phase = PomodoroPhase.Focus;
            alarm.Round = 1;
        }

        /// <summary>
        /// The times to mark on the clock face: one for most alarms; for a pomodoro also the coming
        /// phase changes up to <paramref name="horizon"/>. Each comes with its colour.
        /// </summary>
        public static IEnumerable<(DateTime Utc, string Color)> Upcoming(Alarm alarm, DateTime horizon)
        {
            if (!alarm.Enabled || alarm.DueUtc is not { } due) yield break;

            if (alarm.Kind != AlarmKind.Pomodoro)
            {
                yield return (due, alarm.Color);
                yield break;
            }

            var (phase, round) = (alarm.Phase, alarm.Round);
            yield return (due, PhaseColor(alarm, phase));
            while (Next(alarm, phase, round) is { } next)
            {
                (phase, round) = next;
                due = due.AddMinutes(PhaseMinutes(alarm, phase));
                if (due > horizon) yield break;
                yield return (due, PhaseColor(alarm, phase));
            }
        }

        /// <summary>
        /// Combines alarms edited in Settings with the live ones, which may have gone off or been snoozed meanwhile.
        /// An alarm whose schedule wasn't edited keeps running as it was; the others are scheduled from now.
        /// </summary>
        public static List<Alarm> Merge(IEnumerable<Alarm> edited, IReadOnlyCollection<Alarm> original,
                                        IReadOnlyCollection<Alarm> live, DateTime utcNow, TimeZoneInfo tz, bool timeZoneChanged)
        {
            var result = new List<Alarm>();
            foreach (var alarm in edited)
            {
                var before = original.FirstOrDefault(a => a.Id == alarm.Id);
                bool untouched = before != null && before.ScheduleKey == alarm.ScheduleKey;
                if (untouched)
                {
                    // Went off and removed itself while Settings was open
                    if (live.FirstOrDefault(a => a.Id == alarm.Id) is not { } current) continue;

                    alarm.Enabled = current.Enabled;
                    alarm.DueUtc = current.DueUtc;
                    alarm.Phase = current.Phase;
                    alarm.Round = current.Round;
                }

                if (!untouched || (timeZoneChanged && alarm.Kind == AlarmKind.TimeOfDay))
                    Arm(alarm, utcNow, tz);
                result.Add(alarm);
            }

            // Snoozed while Settings was open
            result.AddRange(live.Where(a => original.All(o => o.Id != a.Id)));
            return result;
        }

        private static AlarmEvent AdvancePomodoro(Alarm alarm, DateTime utcNow, TimeZoneInfo tz)
        {
            var (ended, round) = (alarm.Phase, alarm.Round);
            if (Next(alarm, ended, round) is not { } next)
            {
                TurnOff(alarm);
                return new AlarmEvent(alarm, alarm.BreakColor, $"{alarm.Name}: all done",
                    "The long break is over and the pomodoro has stopped.", false);
            }

            (alarm.Phase, alarm.Round) = next;
            int minutes = PhaseMinutes(alarm, alarm.Phase);
            alarm.DueUtc = utcNow.AddMinutes(minutes);
            string until = $"{minutes} min, until {TimeZoneInfo.ConvertTimeFromUtc(alarm.DueUtc.Value, tz):HH\\:mm}.";

            // The colour is that of the phase that begins now
            return alarm.Phase switch
            {
                PomodoroPhase.Focus => new AlarmEvent(alarm, alarm.Color, $"{alarm.Name}: time to focus",
                    $"Round {alarm.Round} of {alarm.Rounds}: {until}", false),
                PomodoroPhase.LongBreak => new AlarmEvent(alarm, alarm.BreakColor, $"{alarm.Name}: long break",
                    $"All {alarm.Rounds} rounds done. {until}", false),
                _ => new AlarmEvent(alarm, alarm.BreakColor, $"{alarm.Name}: take a break",
                    $"Round {round} of {alarm.Rounds} done. {until}", false)
            };
        }

        /// <summary>The phase after this one, or null if the pomodoro is finished.</summary>
        private static (PomodoroPhase Phase, int Round)? Next(Alarm alarm, PomodoroPhase phase, int round) => phase switch
        {
            PomodoroPhase.Focus => (round >= alarm.Rounds ? PomodoroPhase.LongBreak : PomodoroPhase.ShortBreak, round),
            PomodoroPhase.ShortBreak => (PomodoroPhase.Focus, round + 1),
            _ => alarm.RepeatPomodoro ? (PomodoroPhase.Focus, 1) : null
        };

        private static int PhaseMinutes(Alarm alarm, PomodoroPhase phase) => phase switch
        {
            PomodoroPhase.Focus => alarm.FocusMinutes,
            PomodoroPhase.ShortBreak => alarm.ShortBreakMinutes,
            _ => alarm.LongBreakMinutes
        };

        private static string PhaseColor(Alarm alarm, PomodoroPhase phase) =>
            phase == PomodoroPhase.Focus ? alarm.Color : alarm.BreakColor;

        private static DateTime NextTimeOfDay(Alarm alarm, DateTime utcNow, TimeZoneInfo tz)
        {
            var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utcNow, tz));
            for (int i = 0; i <= 8; i++)
            {
                var date = today.AddDays(i);
                if (alarm.Days != AlarmDays.None && !alarm.Days.HasFlag(DayOf(date))) continue;

                var local = date.ToDateTime(alarm.Time);
                while (tz.IsInvalidTime(local)) local = local.AddMinutes(30);      // skipped when summer time starts
                var utc = TimeZoneInfo.ConvertTimeToUtc(local, tz);
                if (utc > utcNow) return utc;
            }
            throw new InvalidOperationException("An alarm always has a next time within eight days.");
        }

        private static AlarmDays DayOf(DateOnly date) =>
            Alarm.SingleDays[((int)date.DayOfWeek + 6) % 7];      // DayOfWeek starts on Sunday, SingleDays on Monday
    }
}

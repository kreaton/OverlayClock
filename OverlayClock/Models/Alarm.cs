using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace OverlayClock.Models
{
    /// <summary>What decides when an alarm goes off.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter<AlarmKind>))]
    public enum AlarmKind { TimeOfDay, Countdown, Pomodoro }

    /// <summary>The part of a pomodoro that is running.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter<PomodoroPhase>))]
    public enum PomodoroPhase { Focus, ShortBreak, LongBreak }

    /// <summary>The days an alarm repeats on; None = once.</summary>
    [Flags]
    [JsonConverter(typeof(JsonStringEnumConverter<AlarmDays>))]
    public enum AlarmDays
    {
        None = 0,
        Monday = 1, Tuesday = 2, Wednesday = 4, Thursday = 8, Friday = 16, Saturday = 32, Sunday = 64,
        Weekdays = Monday | Tuesday | Wednesday | Thursday | Friday,
        Weekend = Saturday | Sunday,
        EveryDay = Weekdays | Weekend
    }

    /// <summary>
    /// One alarm: a time of day, a countdown, or a pomodoro timer. Holds both what the user chose and where the
    /// alarm is right now (<see cref="DueUtc"/> and the pomodoro phase), so a running alarm survives a restart.
    /// Setters clamp their values because the settings file can be edited by hand.
    /// </summary>
    public sealed class Alarm : INotifyPropertyChanged
    {
        public const string DefaultColor = "#CC2222";

        private string _name = "Alarm";
        private string _color = DefaultColor;
        private string _breakColor = "#2E9E5B";
        private string _sound = "";
        private AlarmKind _kind;
        private bool _enabled = true;
        private TimeOnly _time = new(8, 0);
        private AlarmDays _days;
        private int _minutes = 10;
        private int _focusMinutes = 25;
        private int _shortBreakMinutes = 5;
        private int _longBreakMinutes = 15;
        private int _rounds = 4;
        private int _ringSeconds = 60;

        public Guid Id { get; set; } = Guid.NewGuid();
        public string Name { get => _name; set => Set(ref _name, value ?? ""); }
        public string Color { get => _color; set => Set(ref _color, value ?? DefaultColor); }
        public AlarmKind Kind { get => _kind; set => Set(ref _kind, value); }

        /// <summary>For a countdown or pomodoro this means it is running.</summary>
        public bool Enabled { get => _enabled; set => Set(ref _enabled, value); }

        /// <summary>A built-in sound's name, or the path of a sound file.</summary>
        public string Sound { get => _sound; set => Set(ref _sound, value ?? ""); }
        public int RingSeconds { get => _ringSeconds; set => Set(ref _ringSeconds, Math.Clamp(value, 1, 600)); }

        /// <summary>Marks it on the clock face, if markers are shown at all.</summary>
        public bool ShowMarker { get; set; } = true;

        /// <summary>Removes the alarm from the list once it has gone off (quick alarms and snoozes).</summary>
        public bool DeleteAfterRing { get; set; }

        // ── Time of day, in the clock's time zone ──────────────────────────────
        public TimeOnly Time { get => _time; set => Set(ref _time, value); }

        /// <summary>Days it repeats on; None = once.</summary>
        public AlarmDays Days { get => _days; set => Set(ref _days, value & AlarmDays.EveryDay); }

        // ── Countdown ──────────────────────────────────────────────────────────
        public int Minutes { get => _minutes; set => Set(ref _minutes, Math.Clamp(value, 1, 1440)); }

        // ── Pomodoro ───────────────────────────────────────────────────────────
        public int FocusMinutes { get => _focusMinutes; set => Set(ref _focusMinutes, Math.Clamp(value, 1, 240)); }
        public int ShortBreakMinutes { get => _shortBreakMinutes; set => Set(ref _shortBreakMinutes, Math.Clamp(value, 1, 240)); }
        public int LongBreakMinutes { get => _longBreakMinutes; set => Set(ref _longBreakMinutes, Math.Clamp(value, 1, 240)); }

        /// <summary>Focus rounds before the long break.</summary>
        public int Rounds { get => _rounds; set => Set(ref _rounds, Math.Clamp(value, 1, 12)); }

        /// <summary>Starts over after the long break instead of stopping.</summary>
        public bool RepeatPomodoro { get; set; }
        public string BreakColor { get => _breakColor; set => Set(ref _breakColor, value ?? ""); }

        // ── Where it is now ────────────────────────────────────────────────────
        /// <summary>When it goes off next, or null if it is off or not scheduled yet.</summary>
        public DateTime? DueUtc { get; set; }
        public PomodoroPhase Phase { get; set; }
        public int Round { get; set; } = 1;

        /// <summary>One-line description for lists and menus.</summary>
        [JsonIgnore]
        public string Summary => Kind switch
        {
            AlarmKind.Countdown => $"In {Minutes} min",
            AlarmKind.Pomodoro => $"{FocusMinutes} / {ShortBreakMinutes} min × {Rounds}, then {LongBreakMinutes} min",
            _ => $"{Time:HH\\:mm} · {DaysText(Days)}"
        };

        /// <summary>The choices that decide when it goes off. If these are unchanged, a running alarm can keep running.</summary>
        internal (AlarmKind, bool, TimeOnly, AlarmDays, int, int, int, int, int) ScheduleKey =>
            (Kind, Enabled, Time, Days, Minutes, FocusMinutes, ShortBreakMinutes, LongBreakMinutes, Rounds);

        private static string DaysText(AlarmDays days) => days switch
        {
            AlarmDays.None => "once",
            AlarmDays.EveryDay => "every day",
            AlarmDays.Weekdays => "weekdays",
            AlarmDays.Weekend => "weekends",
            _ => string.Join(" ", SingleDays.Where(d => days.HasFlag(d)).Select(d => d.ToString()[..3]))
        };

        public static IReadOnlyList<AlarmDays> SingleDays { get; } =
        [
            AlarmDays.Monday, AlarmDays.Tuesday, AlarmDays.Wednesday, AlarmDays.Thursday,
            AlarmDays.Friday, AlarmDays.Saturday, AlarmDays.Sunday
        ];

        private static readonly string[] Palette =
            [DefaultColor, "#1E78C8", "#E08A00", "#8E44AD", "#00897B", "#D81B78", "#5C6BC0", "#6D8B00"];

        /// <summary>The first palette colour the other alarms don't use, so new alarms are easy to tell apart.</summary>
        public static string NextColor(IReadOnlyCollection<Alarm> others) =>
            Palette.FirstOrDefault(c => !others.Any(a => string.Equals(a.Color, c, StringComparison.OrdinalIgnoreCase)))
            ?? Palette[others.Count % Palette.Length];

        public static Alarm NewPomodoro(IReadOnlyCollection<Alarm> others) => new()
        {
            Name = "Pomodoro",
            Kind = AlarmKind.Pomodoro,
            Color = NextColor(others),
            Sound = "Chime",
            RingSeconds = 10      // the next phase has already begun, so don't ring for long
        };

        public event PropertyChangedEventHandler? PropertyChanged;

        private void Set<T>(ref T field, T value, [CallerMemberName] string? property = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return;
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Summary)));
        }
    }
}

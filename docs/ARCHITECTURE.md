# How OverlayClock is built

This describes the design, the components and every class. For what the app does and how to use it, see the [README](../README.md).

## Design in short

OverlayClock is a single WPF program on .NET 10. [Velopack](https://velopack.io/), which installs and updates it, is its only library. There is no database, service or network traffic, apart from the update check on GitHub.

The ideas behind it:

- **The clock is a transparent window without a frame.** WPF's `AllowsTransparency` makes everything outside the face see-through.
- **A clock is only angles.** `ClockMode` turns a time into three hand angles from the fraction of the day that has passed. All time systems, including custom ones, use the same calculation.
- **Settings are one object, saved as one file.** The clock draws from `ClockSettings`. The Settings window edits a copy, so Cancel only has to throw the copy away. Until then the clock draws from a second copy with the unsaved changes.
- **The alarm rules know nothing about windows or timers.** `AlarmScheduler` is given the current time by its caller, so any date or time zone can be tested without waiting.
- **Times are kept in UTC.** They are converted to the clock's time zone only to be shown, or to find the next alarm at a time of day.
- **Views are plain code-behind.** With one main window and one settings window, view models would add more than they save. Only the alarm editor uses data binding.

## Components

```mermaid
flowchart TD
    Program["Program<br/>start and exit"] --> SingleInstance
    Program --> Updater
    Program --> App["App<br/>shared styles"]
    App --> MainWindow
    MainWindow --> SettingsWindow
    MainWindow --> ToastWindow
    MainWindow --> AlarmDialog
    SettingsWindow --> ColorBox
    SettingsWindow --> StartupManager
    MainWindow --> CalendarLauncher
    MainWindow --> Updater
    MainWindow --> AlarmScheduler
    SettingsWindow --> AlarmScheduler
    MainWindow --> AlarmPlayer
    SettingsWindow --> AlarmPlayer
    AlarmPlayer --> AlarmSounds
    MainWindow --> ClockSettings
    SettingsWindow --> ClockSettings
    ClockSettings --> ClockMode
    ClockSettings --> Alarm
    AlarmScheduler --> Alarm
```

| Folder | Holds | May use |
|---|---|---|
| `Models` | The data: settings, time systems and alarms | Nothing else in the app |
| `Services` | Work without windows: alarm rules, sound, Windows integration | `Models` |
| `Views` | The windows and controls | `Models`, `Services`, `Updater` |
| (project root) | Start-up and updates | Everything |

## How it works

### Start and exit

1. `Program.Main` lets Velopack handle its install and update steps. This must come first, and may end the process.
2. `SingleInstance` checks whether a clock is already running. If so, that one is asked to show itself, and the new one ends.
3. `Updater` starts looking for a newer version in the background.
4. `App` opens `MainWindow`, which loads the settings, draws the face and starts its timers.
5. When the app has closed, `Updater` installs a version that was downloaded.

### Drawing the clock

The window is a stack of layers. From the back:

1. The face: an ellipse in the face colour or gradient, or else the image
2. The rim
3. `TickCanvas`: the tick marks
4. `MarkerCanvas`: the alarm markers
5. `HandCanvas`: the hands and the centre dot
6. The date, the alarm countdown and the cogwheel
7. The flash of an alarm that is ringing

The face, ticks and hands each have their own opacity, and the window's opacity applies on top. The size (`ClockSize`) is in screen pixels, so it is converted to WPF's units for the monitor the clock is on, and again when that changes. Everything else is sized relative to the face radius, so it scales with the clock. The ticks are drawn once, when the settings change. The hands are drawn again on every tick of a timer.

| Timer | Interval | Does |
|---|---|---|
| `_timer` | 200 ms | Redraws the hands, date and alarm markers |
| `_alarmTimer` | 500 ms | Checks whether an alarm is due, and updates the countdown |
| `_ringTimer` | 400 ms | Flashes the face and stops the sound in time; runs only during an alarm |
| `_updateTimer` | 6 hours | Looks for a newer version |

### Position on the screen

Windows' own pixel positions are used, because WPF's depend on the scaling of the monitor a window is on. The app is per-monitor aware (`app.manifest`), so the clock is drawn sharply on each one.

The position is saved when the user has finished dragging. If the middle of the clock is on no screen, at the start or after a monitor was disconnected, the clock moves to the nearest one. That move isn't saved, so the clock goes back when the monitor returns.

### Previewing settings

The Settings window isn't owned by the clock, because Windows always keeps an owned window in front of its owner. It opens beside the clock, which stays on top of all windows until it closes. It isn't modal, so the clock can be dragged.

`SettingsWindow` listens for the changes of all its controls in one place and raises `PreviewChanged` with a copy of the settings as they would be if applied now. `MainWindow` draws from that copy (`_shown`), while alarms and saving keep using the real settings (`_settings`). A colour or number that is only half typed keeps its last valid value.

### Settings file

Settings are in `%APPDATA%\OverlayClock\`:

| File | Purpose |
|---|---|
| `settings.json` | The settings, the alarms and where running alarms are |
| `settings.backup.json` | The settings before the last save |
| `settings.damaged.json` | A copy of a file that couldn't be read; only there if that has happened |

A save is written in full to a new file, which then replaces the old one, so a crash can't leave half a file. If `settings.json` can't be read, the backup is used and the user is told. A damaged file never replaces the backup.

Settings that are missing from the file get their default values, so files from older versions keep working. Those have a `ScaleFactor` relative to the image instead of a size; `ConvertScaleFactor` turns it into pixels once. `Alarm` and `ClockMode` limit their numbers when they are set, because the file can be edited by hand.

### Alarms

An `Alarm` holds both what the user chose and where it is now: when it is due (`DueUtc`) and, for a pomodoro, the phase and round. That is why a running alarm survives a restart.

1. `Arm` works out when the alarm is due.
2. `Check` runs twice a second. When the alarm is due, it moves on to its next time or is turned off, and an `AlarmEvent` says what to show.
3. `MainWindow` shows a `ToastWindow`, flashes the face and plays the sound. If several alarms ring, the latest is the one you hear.

An alarm that is more than 5 minutes late was missed, because the clock was closed or the PC asleep. It is shown without sound.

Alarms can go off while the Settings window is open. `Merge` therefore combines the edited alarms with the live ones: an alarm whose schedule wasn't edited carries on as it was, and the others start from now.

### Updates

Every push to `main` publishes a release (see [Releases](../README.md#releases)). The app downloads it in the background and installs it after closing, never while it is in use.

## Classes

### Project root

| Class | Responsibility |
|---|---|
| `Program` | Entry point: the order of Velopack, the single-copy check, updates and the app |
| `App` | The WPF application, with the colours and button styles the windows share |
| `Updater` | The only place that checks for, downloads and installs updates |

### Models

| Class | Responsibility |
|---|---|
| `ClockSettings` | All preferences, with loading, saving, backup and recovery. `ActiveMode` and `ActiveTimeZone` give what the clock should use |
| `ClockMode` | A time system: its units, ticks and limits, the built-in ones, and `GetAngles` for the hands |
| `ClockMode.Range` | The lowest and highest value a number in a custom time system can have |
| `Alarm` | One alarm, countdown or pomodoro: the user's choices and its current state |
| `AlarmKind`, `AlarmDays`, `PomodoroPhase` | The type of an alarm, the days it repeats on, and the part of a pomodoro it is in |
| `FaceGradient`, `AlarmMarkerStyle` | The direction of the face gradient, and dots or lines as alarm markers |

### Services

| Class | Responsibility |
|---|---|
| `AlarmScheduler` | The alarm rules: `Arm`, `Check`, `TurnOff`, `Upcoming` (times to mark on the face) and `Merge` |
| `AlarmEvent` | What to tell the user when an alarm goes off, and whether it was missed |
| `AlarmSounds` | The built-in sounds, computed in code as WAV data |
| `AlarmSounds.Note` | One tone in a built-in sound: when it starts, how long it lasts and its waveform |
| `AlarmPlayer` | Plays one sound in a loop, built-in or from a file. A file that can't be played is replaced by the default sound |
| `CalendarLauncher` | Finds and opens the app Windows uses for `.ics` files |
| `SingleInstance` | Keeps a second copy from running, and tells the first one to show itself |
| `StartupManager` | Turns "start with Windows" on and off in the registry |

### Views

| Class | Responsibility |
|---|---|
| `MainWindow` | The clock, in three files: drawing and menu (`MainWindow.xaml.cs`), alarms (`MainWindow.Alarms.cs`) and position (`MainWindow.Position.cs`) |
| `MainWindow.Ring` | An alarm that went off, with its toast, until it is dismissed |
| `SettingsWindow` | All settings, in tabs; the Alarms tab has its own file (`SettingsWindow.Alarms.cs`) |
| `ToastWindow` | The pop-up for an alarm. It is the app's own window, because Do not disturb hides Windows notifications |
| `AlarmDialog` | Asks for the number of minutes of a quick alarm |
| `ColorBox` | A colour field with a button that opens the Windows colour picker |
| `IntRangeRule`, `TimeRule` | Check the numbers and the time typed in the alarm editor |
| `TimeConverter`, `ColorTextConverter` | Convert a time to and from text, and a colour's text to a brush, for data binding |

## Where to make common changes

| To add | Change |
|---|---|
| A setting | A property with a default in `ClockSettings`; a control in `SettingsWindow.xaml`; `PopulateControls` and `Gather` in `SettingsWindow` |
| A time system | A preset in `ClockMode`, at the end of `AllPresets`, because the settings file stores its number |
| A built-in sound | An entry in `AlarmSounds.Sounds` |
| A face gradient | `FaceGradient`, `FaceBrush` in `MainWindow`, and the list in `SettingsWindow.xaml`, in the same order as the enum |

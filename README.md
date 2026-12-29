# OverlayClock

[![Release](https://img.shields.io/github/v/release/kreaton/OverlayClock)](https://github.com/kreaton/OverlayClock/releases/latest)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)
![Windows 10 and 11](https://img.shields.io/badge/Windows-10%20%7C%2011-lightgrey)
![.NET 10](https://img.shields.io/badge/.NET-10-lightgrey)
[![GitHub stars](https://img.shields.io/github/stars/kreaton/OverlayClock?style=flat&logo=github&color=yellow)](https://github.com/kreaton/OverlayClock/stargazers)

⭐ If OverlayClock earns a place on your machine, [star it on GitHub](https://github.com/kreaton/OverlayClock) — it's free, made by one developer, and stars are how other people find it. I'd also be grateful if you <a href="https://www.buymeacoffee.com/phejndorf"><img src="https://img.shields.io/badge/buy%20me%20a%20coffee-FFDD00?style=flat&logo=buymeacoffee&logoColor=black" alt="buy me a coffee ☕" align="top"></a> to show your appreciation.

⬇️ **[Download the installer](https://github.com/kreaton/OverlayClock/releases/latest/download/OverlayClock-win-Setup.exe)** · [How to install](#install)

![OverlayClock: an analog clock that floats above everything on your desktop](images/banner.png)

**A transparent, always-on-top analog clock overlay for Windows.**

OverlayClock puts just the dial and hands on your desktop, with no window frame around them, and keeps them above your other windows. Drag the clock anywhere and set its size and opacity to suit.

The clock face is a **replaceable image file**. Hands and tick marks are drawn on top of it, so you can use any round dial graphic without recompiling. The clock can also run on 24-hour, decimal, shift or Swatch @beats time, or on a time system you define yourself. It's built with WPF on .NET 10.

## Install

**[Download the installer](https://github.com/kreaton/OverlayClock/releases/latest/download/OverlayClock-win-Setup.exe)** and run it. If your PC doesn't have the .NET 10 Desktop Runtime yet, the installer adds it. 

The installer isn't code-signed and not many people have downloaded it yet, so expect warnings along the way.

The [illustrated install guide](https://kreaton.github.io/WindowsApps/#install) shows each step, and also covers [other blockers](https://kreaton.github.io/WindowsApps/#blocked) such as Smart App Control, antivirus and work PCs.

**You only need to install it once: the app updates itself.** It checks for a newer version each time it starts and every 6 hours while it runs, downloads it in the background and installs it when you close the app, or at the next start if it was still running when you signed out.


## Features

| Feature | Detail |
|---|---|
| **Replaceable face** | PNG, JPG, BMP or GIF; it is scaled to the size of the clock |
| **Multiple time systems** | 12-hour, 24-hour, Decimal 10-hour, Industrial 6-hour, Swatch @beats |
| **Custom time system** | Define your own hours/day, minutes/hour, seconds/minute, ticks and rotations/day |
| **Size** | 80 to 2000 screen pixels, set with a slider or typed exactly; the same on every monitor, whatever its scaling |
| **Always findable** | If its monitor is gone, the clock moves to one that is there. Starting the app again shows the clock that is already running |
| **Always on top** | Toggle from the context menu or Settings |
| **Overall opacity** | 10 % to 100 % (solid) for the whole clock |
| **Separate opacity** | 0 % (invisible) to 100 % (solid) for the face, the hands and the tick marks, each on its own; the overall opacity fades them further |
| **Face colour** | A solid hex colour disc instead of the face image (`#AARRGGBB` for a see-through colour); leave empty to use the image |
| **Face gradient** | Blend the face colour into a second colour: top to bottom, left to right, diagonally or from the centre to the edge |
| **Rim** | A ring around the face edge with its own colour and a width of 0 to 9 px (0 = no rim) |
| **Tick marks** | Show or hide major and minor ticks, each with its own colour |
| **Hand colours** | Separate hex colour for each hand |
| **Hand thickness** | Separate multiplier for each hand (0.3× to 3×) |
| **Time zone** | Any system time zone |
| **Date** | Optional weekday, day and month on the lower part of the face, with its own colour; click it to open your calendar |
| **Alarms** | Any number of named, coloured alarms: at a time of day (once or on chosen days) or after a countdown. Each shows as a dot or a line on the face, in a size you choose (50 % to 200 %) |
| **Pomodoro timer** | Focus rounds, short breaks and a long break, with your own lengths; the dots show the coming phase changes |
| **Alarm sounds** | Nine built-in sounds, your own sound file, or silent; with volume, preview and snooze |
| **Alarm toast** | A pop-up with the alarm's name and colour, and buttons to dismiss or snooze it; the face flashes in the same colour |
| **Settings cogwheel** | One click on the cogwheel just below the top of the face opens Settings |
| **Live preview** | The clock stays in front while Settings is open and shows changes as you make them; Cancel undoes them |
| **About** | Version and credits on the About tab in Settings |
| **Persisted settings** | Saved to `%APPDATA%\OverlayClock\settings.json` |

## Building and running

You need Windows 10 or 11 and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). Run these from the repository root, which contains `OverlayClock.slnx`:

```batch
dotnet build OverlayClock.slnx -c Release
dotnet run --project OverlayClock
```

To publish a self-contained build that doesn't need .NET installed:

```batch
dotnet publish OverlayClock -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

The output goes to `OverlayClock\bin\Release\net10.0-windows\win-x64\publish\`. Keep the folder's contents together: the EXE needs the native WPF DLLs beside it, and it loads the default clock face from the `Assets` folder.

## Releases

Every push to `main` builds the app on GitHub Actions and publishes a new release, one patch version higher than the last (`.github/workflows/release.yml`). Installed copies download it the next time they start and install it when they close, or at the start after that. To update right away, right-click → Check for updates…. You can also start a release by hand from the repository's Actions tab.

See [CHANGELOG.md](https://github.com/kreaton/OverlayClock/blob/changelog/CHANGELOG.md) for what changed in each release. It is rebuilt from the commit history after every release (`.github/workflows/changelog.yml`).

## Usage

| Action | How |
|---|---|
| **Move** | Left-click and drag anywhere on the clock |
| **Settings** | Click the cogwheel, double-click the clock, or right-click → Settings… |
| **Show the date** | Settings → Face → Show date on clock face |
| **Open your calendar** | Click the date. This starts the app Windows uses for `.ics` files, which may not open on its calendar view |
| **Set a quick alarm** | Right-click → Set alarm. It is removed again after it goes off |
| **Start or stop a pomodoro** | Right-click → Start pomodoro |
| **Turn an alarm on or off** | Right-click → Alarms, and click the alarm |
| **Add, name and colour alarms** | Settings → Alarms |
| **Stop a ringing alarm** | Click the clock, or Dismiss on the toast |
| **Toggle always on top** | Right-click → Always on Top |
| **Exit** | Right-click → Exit |

## Alarms

Add alarms on the **Alarms** tab in Settings. Each has its own name, colour, sound and ringing time. There are three types:

- **At a time of day**, once or on the weekdays you choose. The time is in the clock's own time zone.
- **Countdown**, from 1 to 1440 minutes. It starts when you click Apply & Close.
- **Pomodoro timer**: focus rounds with short breaks, then a long break. It stops after the long break unless you let it start over.

**Reading the dots:** an alarm within the hour is a dot on the edge, on the minute mark where the minute hand will be when it goes off (rounded to the nearest minute; the alarm itself is exact). A later one is a smaller dot further in, where the hour hand will be, and it is faded if that is more than one turn of the hour hand away. Point at a dot to see its name and time. A pomodoro shows a dot for each phase change in the coming hour, with breaks in their own colour. To leave one alarm off the face, clear **Show its marker on the clock face** for it. To mark alarms with lines instead of dots, or to change the size, use the settings under **All alarms**. (With other time systems, "the hour" is one turn of the minute hand.)

The clock has to be running for an alarm to go off. Alarms are saved, so they carry on after a restart. If one was due more than 5 minutes ago because the clock was closed or the PC asleep, you get a toast that says so, without sound.

## Using a custom clock face

1. Prepare a **square PNG** with a round dial on a **transparent background**. Use at least 256 × 256 px; 512 × 512 or higher gives the best results.
2. Open Settings, choose **Browse…** and select your image.
3. Set the **Size** of the clock in pixels on the General tab. The image is scaled to fit.

Ticks and hands are centred on the image automatically. If your face already has printed tick marks, turn off the major and minor tick marks in Settings.

You don't need an image at all: enter a **Face colour** such as `#2A3B4C` and the face becomes a plain disc in that colour. For a graded face, choose a **Gradient** and a **Second colour** as well. Clear the field to go back to the image. The **Face** slider under **Opacity** fades whichever face is showing, so at 0 % only the hands and ticks float on your desktop. Every colour field has a swatch button next to it that opens the Windows colour picker.

## Time systems

| Mode | Hours/day | Minutes/hour | Seconds/minute | Hour hand rotations/day |
|---|---|---|---|---|
| Standard 12-hour | 12 | 60 | 60 | 2 |
| 24-hour (Military) | 24 | 60 | 60 | 1 |
| Decimal 10-hour (French Revolutionary) | 10 | 100 | 100 | 1 |
| Industrial 6-hour (shift clock) | 6 | 60 | 60 | 4 |
| Swatch @beats | 10 | 100 | 100 | 1 |
| **Custom** | Your choice | Your choice | Your choice | Your choice |

A custom system can have up to 1000 hours a day, minutes an hour and seconds a minute, 100 major ticks with 20 minor ticks between them, and 100 rotations a day. Swatch @beats is the same everywhere, so it doesn't use the clock's time zone.

To use a custom system, expand **Custom time system…** in Settings and leave it expanded when you click **Apply & Close**.

## Settings file

`%APPDATA%\OverlayClock\settings.json` is human-readable JSON. If it can't be read, the app uses the settings from before the last save (`settings.backup.json`) and keeps the damaged file as `settings.damaged.json`. Edit it while the app is closed to set values outside the slider ranges.

## Project structure

[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) describes the design, the components and every class.

```
OverlayClock.slnx
README.md
docs/
└── ARCHITECTURE.md               design, components and classes
images/
└── banner.png                    picture at the top of this README
OverlayClock/
├── Assets/
│   ├── clock.ico                 application icon
│   ├── clockface_default.png     bundled dial
│   └── clockface_spiral.png/.xcf alternative dial and its GIMP source
├── Models/
│   ├── Alarm.cs                  an alarm, countdown or pomodoro
│   ├── ClockMode.cs              time system definitions and angle math
│   └── ClockSettings.cs          persisted preferences
├── Services/
│   ├── AlarmScheduler.cs         when alarms go off, and pomodoro phases
│   ├── AlarmSounds.cs            built-in sounds, computed in code, and playback
│   ├── CalendarLauncher.cs       finds and opens the default calendar app
│   ├── SingleInstance.cs         keeps a second copy from running
│   └── StartupManager.cs         start with Windows
├── Views/
│   ├── MainWindow.xaml/.cs       transparent overlay and rendering
│   ├── MainWindow.Alarms.cs      alarm markers, menu and ringing
│   ├── MainWindow.Position.cs    where the clock is, on one or more monitors
│   ├── SettingsWindow.xaml/.cs   settings, in tabs
│   ├── SettingsWindow.Alarms.cs  the Alarms tab
│   ├── AlarmDialog.cs            asks for the minutes of a quick alarm
│   ├── ColorBox.cs               colour field with a picker
│   └── ToastWindow.xaml/.cs      pop-up for an alarm that went off
├── App.xaml/.cs                  shared colours and styles
├── Program.cs                    entry point
├── Updater.cs                    finds, downloads and installs updates
├── app.manifest                  sharp drawing on every monitor
└── OverlayClock.csproj
```

## License & Authorship

This project is distributed under the terms of the [MIT License](LICENSE).

**AI authorship note:** Most of the source code in this repository was generated with AI coding agents (Claude Code), under my direction and review. Purely AI-generated material may not be eligible for copyright protection in some jurisdictions. To the extent any part of this project is protected by copyright, it is licensed under the MIT License, and the license's warranty and liability disclaimers apply to the project as a whole.

<!-- notices:start -->
### Independent development

OverlayClock is an independent, personal project developed by Per Hejndorf. It is not affiliated with, endorsed by or sponsored by Microsoft or any other rights holder. Product names and logos are trademarks of their respective owners and are used only to identify the services and tools the project works with.

### Third-party notices and asset provenance

[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) lists every third-party library, font and online service the project uses, with version, licence, source and whether it was modified. It also records where the icons, images, audio and video came from and how they are licensed.
<!-- notices:end -->

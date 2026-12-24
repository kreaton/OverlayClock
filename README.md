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
| **Replaceable face** | PNG, JPG, BMP or GIF; the overlay scales to match the image |
| **Multiple time systems** | 12-hour, 24-hour, Decimal 10-hour, Industrial 6-hour, Swatch @beats |
| **Custom time system** | Define your own hours/day, minutes/hour, seconds/minute, ticks and rotations/day |
| **Scalable** | 10 % to 200 % of the image's native resolution |
| **Always on top** | Toggle from the context menu or Settings |
| **Window opacity** | 10 % to 100 % |
| **Face opacity** | 0 % (invisible) to 100 % (solid) for the face only; hands, ticks, rim and date stay solid |
| **Face colour** | A solid hex colour disc instead of the face image (`#AARRGGBB` for a see-through colour); leave empty to use the image |
| **Rim** | A ring around the face edge with its own colour and a width of 0 to 9 px (0 = no rim) |
| **Tick marks** | Show or hide major and minor ticks, each with its own colour |
| **Hand colours** | Separate hex colour for each hand |
| **Hand thickness** | Separate multiplier for each hand (0.3× to 3×) |
| **Time zone** | Any system time zone |
| **Date** | Optional weekday, day and month on the lower part of the face, with its own colour; click it to open your calendar |
| **Settings cogwheel** | One click on the cogwheel just below the top of the face opens Settings |
| **About** | Version and credits at the bottom of the Settings window |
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
| **Show the date** | Settings → Appearance → Show date on clock face |
| **Open your calendar** | Click the date. This starts the app Windows uses for `.ics` files, which may not open on its calendar view |
| **Toggle always on top** | Right-click → Always on Top |
| **Exit** | Right-click → Exit |

## Using a custom clock face

1. Prepare a **square PNG** with a round dial on a **transparent background**. Use at least 256 × 256 px; 512 × 512 or higher gives the best results.
2. Open Settings, choose **Browse…** and select your image.
3. Adjust the **Scale** slider. Scale is relative to the image's pixel size.

Ticks and hands are centred on the image automatically. If your face already has printed tick marks, turn off the major and minor tick marks in Settings.

You don't need an image at all: enter a **Face colour** such as `#2A3B4C` and the face becomes a plain disc in that colour. Clear the field to go back to the image. The **Face opacity** slider fades whichever face is showing, so at 0 % only the hands and ticks float on your desktop. Every colour field has a swatch button next to it that opens the Windows colour picker.

## Time systems

| Mode | Hours/day | Minutes/hour | Seconds/minute | Hour hand rotations/day |
|---|---|---|---|---|
| Standard 12-hour | 12 | 60 | 60 | 2 |
| 24-hour (Military) | 24 | 60 | 60 | 1 |
| Decimal 10-hour (French Revolutionary) | 10 | 100 | 100 | 1 |
| Industrial 6-hour (shift clock) | 6 | 60 | 60 | 4 |
| Swatch @beats | 10 | 100 | 100 | 1 |
| **Custom** | Your choice | Your choice | Your choice | Your choice |

To use a custom system, expand **Custom time system…** in Settings and leave it expanded when you click OK.

## Settings file

`%APPDATA%\OverlayClock\settings.json` is human-readable JSON. Edit it while the app is closed to set values outside the slider ranges, or options that aren't in the Settings window, such as `CenterDotColor`.

## Project structure

```
OverlayClock.slnx
README.md
images/
└── banner.png                    picture at the top of this README
OverlayClock/
├── Assets/
│   ├── clock.ico                 application icon
│   ├── clockface_default.png     bundled dial
│   └── clockface_spiral.png/.xcf alternative dial and its GIMP source
├── Models/
│   ├── ClockMode.cs              time system definitions and angle math
│   └── ClockSettings.cs          persisted preferences
├── Services/
│   └── CalendarLauncher.cs       finds and opens the default calendar app
├── Views/
│   ├── MainWindow.xaml/.cs       transparent overlay and rendering
│   └── SettingsWindow.xaml/.cs   settings panel
├── App.xaml/.cs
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

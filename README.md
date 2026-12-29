# Spicetify Update & Repair

A small Windows companion app for **Spicetify** that keeps the **Spicetify CLI up to date** and **automatically re-patches Spotify after Spotify updates**.

<p>
  <a href="LICENSE"><img alt="License: MIT" src="https://img.shields.io/badge/license-MIT-green.svg"></a>
  <img alt="Platform: Windows 10/11 x64" src="https://img.shields.io/badge/platform-Windows%2010%2F11%20x64-blue.svg">
  <img alt="Requires Spicetify" src="https://img.shields.io/badge/requires-Spicetify-1DB954.svg">
  <img alt="Requires Spotify for Windows" src="https://img.shields.io/badge/requires-Spotify%20for%20Windows-1DB954.svg">
  <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10-512BD4.svg">
</p>

> **This app requires Spicetify.** It is an updater and repair tool for an existing Spicetify setup, not a standalone Spotify mod – **without Spicetify it does not work**. It also requires **Spotify for Windows** (the desktop version from [spotify.com/download](https://www.spotify.com/download/windows/)). If Spicetify is not installed yet, the built-in setup assistant can download and install the official Spicetify CLI for you.

![Spicetify Update & Repair main window](docs/screenshots/main.png)

## Features

- **Automatic update checks** – at startup and every 6 hours, using the official GitHub releases API of [spicetify/cli](https://github.com/spicetify/cli).
- **Update notifications** – a Windows notification and a small popup with **Install now** / **Later**. You are notified once per new version.
- **One-click updates** – runs `spicetify upgrade`, verifies the installed version, re-patches Spotify if needed and restarts Spotify.
- **Automatic Spotify repair** – detects a broken or outdated Spotify patch (for example after a Spotify update) and repairs it automatically.
- **Manual repair button** – **Repair Spotify** for when something goes wrong.
- **First-run setup assistant** – checks for Spotify and Spicetify, installs the official Spicetify CLI from GitHub if it is missing, patches Spotify and verifies the result. It also warns when only the unsupported Microsoft Store version of Spotify is installed.
- **Verified download** – the downloaded Spicetify ZIP archive is checked against the SHA-256 digest published by the GitHub release API before it is extracted.
- **Installer** – a regular English Windows setup wizard with license page, Start Menu/Desktop shortcuts and a clean uninstaller. No admin rights required.
- **Tray icon & autostart** – runs quietly in the background, starts with Windows (can be disabled) and stays reachable from the notification area.
- **Log & error reports** – every action is logged. On errors, a detailed report (exception, command output, versions, paths, last log lines) is written immediately to a file.
- **Single instance, DPI-aware, own icon** – a second launch just brings the existing window to the front; the UI scales properly at 100 %, 125 %, 150 %, ….
- **English interface, logs and error reports** – written so that bug reports can be shared with the international Spicetify community.

## Screenshots

| First-run setup | Update notification |
|---|---|
| ![Setup assistant](docs/screenshots/setup.png) | ![Update popup](docs/screenshots/update-popup.png) |

| Installer | Setup when Spicetify is missing |
|---|---|
| ![Installer](docs/screenshots/installer.png) | ![Setup – Spicetify missing](docs/screenshots/setup-missing.png) |

*(The update popup screenshot uses an example version number.)*

## Installation

1. Download the latest **`Spicetify-Update-Repair-Setup-x.y.z.exe`** from the [Releases](../../releases/latest) page.
2. Run the installer and follow the English wizard (license, destination folder, shortcuts).
3. On the last page, keep **"Launch Spicetify Update & Repair"** checked and click **Finish**.

The app installs per user, so **no administrator rights are needed**:

- Program files: `%LOCALAPPDATA%\Programs\Spicetify Update & Repair\`
- Settings, log and error reports: `%LOCALAPPDATA%\SpicetifyManager\`

> **SmartScreen note:** The installer is not code-signed (code signing certificates cost money). Windows may show *"Windows protected your PC"* / *"Unknown publisher"*. Click **More info → Run anyway**. If you prefer, you can build the installer yourself from source.

New versions can simply be installed over an existing installation – your settings and logs are kept.

### Requirements

- **Spicetify** – **required.** This app only updates and repairs Spicetify; without Spicetify it cannot do anything. If Spicetify is missing, use **Set up…** (or the first-run assistant) and the app will download and install the official Spicetify CLI for you.
- **Spotify for Windows** from [spotify.com/download](https://www.spotify.com/download/windows/) – **required.** The Microsoft Store version of Spotify is not supported by Spicetify.
- Windows 10 or Windows 11 (64-bit)
- Internet access to GitHub (update checks, Spicetify download)

## First run

![Setup assistant](docs/screenshots/setup.png)

On first launch (and whenever you open **Set up…** in the main window) the setup assistant checks three things:

1. **Spotify** – is the desktop version installed?
2. **Spicetify** – is the CLI installed?
3. **Spotify patch** – is the active patch up to date?

The big button at the bottom always shows the next sensible step:

| Situation | Button | What happens |
|---|---|---|
| Spotify missing (or only the Microsoft Store version) | **Download Spotify** | Opens the official download page. Install Spotify from spotify.com, then click **Check again**. |
| Spicetify missing | **Set up now** | Downloads the official Spicetify CLI release from GitHub, verifies its SHA-256 digest, extracts it to `%LOCALAPPDATA%\spicetify`, adds it to your user `PATH`, then patches Spotify. Existing custom apps, extensions and themes are not overwritten. |
| Patch missing / outdated | **Set up now** | Closes Spotify, runs `spicetify backup apply` (falling back to `restore backup apply` if needed), verifies the patch and restarts Spotify. |
| Everything ready | **Finish** | Closes the assistant and starts the app. |

## How it works

### Update check

- Source: `https://api.github.com/repos/spicetify/cli/releases/latest`
- Runs about 0.7 seconds after startup and then every 6 hours (`CheckIntervalHours` in `config.json`).
- If a newer version exists, you get a tray notification and a popup with **Install now** / **Later**. Each new version is announced only once (`LastNotifiedVersion`).

### Updating Spicetify

1. `spicetify upgrade`
2. Read the installed version again and verify the expected version.
3. Re-patch Spotify if the patch is outdated.
4. Restart Spotify if it was running.

### Repairing the Spotify patch

A repair is triggered automatically when:

- `.spa` files exist in Spotify's `Apps` folder (typical sign of a Spotify update), or
- `xpui\index.html` does not contain the Spicetify wrapper, or
- the Spicetify version embedded in the patch does not match the installed Spicetify version.

Repair steps:

1. Close Spotify gracefully, force-close it after a timeout.
2. Run `spicetify backup apply` (when `.spa` files exist or during first-time setup), otherwise `spicetify apply`.
3. If the patch is still not valid and the output contains "outdated" or asks to restore first, run `spicetify restore backup apply`.
4. Verify the patch (wrapper present, no `.spa` files, matching version).
5. Start Spotify again.

The app does not modify your existing themes, extensions or custom apps; the setup assistant extracts the official Spicetify release without overwriting files that already exist in those folders, and Spotify is patched only by the official Spicetify commands.

## Using the app

![Main window](docs/screenshots/main.png)

| Element | Meaning |
|---|---|
| **All up to date** (green) | Spicetify is up to date and Spotify is patched correctly. |
| **Update available** (orange) | A newer Spicetify version exists on GitHub. |
| **Check for updates** | Check GitHub and the Spotify patch again immediately. |
| **Install now** | Runs `spicetify upgrade` and re-patches Spotify. |
| **Repair Spotify** | Closes Spotify, applies the patch again and restarts Spotify. |
| **Set up…** | Opens the setup assistant (prerequisites, first-time setup). |
| **Open log** | Opens `app.log` in Notepad. |
| **Error reports** | Opens the folder with the error reports. |
| **Start with Windows** | Toggles autostart (`HKCU\...\Run`). |

Closing the window with **X** keeps the app running in the notification area (tray). Use right-click on the tray icon → **Exit** to quit it. The tray menu also offers **Open**, **Check for updates**, **Repair Spotify** and **Set up ...**.

## Files and data

| Path | Content |
|---|---|
| `%LOCALAPPDATA%\Programs\Spicetify Update & Repair\` | Installed program (`SpicetifyManager.exe`, `LICENSE`, uninstaller). |
| `%LOCALAPPDATA%\SpicetifyManager\config.json` | Settings (`LastNotifiedVersion`, `LastCheckUtc`, `AutoStart`, `CheckIntervalHours`, `SetupCompleted`). |
| `%LOCALAPPDATA%\SpicetifyManager\app.log` | Log of all actions (English). |
| `%LOCALAPPDATA%\SpicetifyManager\ErrorReports\` | Error reports (`Error_YYYY-MM-DD_HH-MM-SS.txt`). |

Uninstalling via **Settings → Apps** or the Start Menu removes the program and its autostart entry. In the interactive uninstaller you can choose whether settings, logs and error reports should be deleted as well; silent uninstalls keep them.

## Privacy and network access

- **No telemetry, analytics or user accounts.** The app contacts GitHub (`api.github.com` and `github.com`) only to check for and download Spicetify releases. The **Download Spotify** button in the setup assistant opens [spotify.com/download/windows](https://www.spotify.com/download/windows/) in your default browser.
- **Everything stays local.** Settings, logs and error reports are stored in `%LOCALAPPDATA%\SpicetifyManager\`. Error reports contain your Windows user name, computer name, paths, version information and command output – review a report before sharing it publicly.
- **No administrator rights.** The app installs per user. When Spicetify is installed by the setup assistant, `%LOCALAPPDATA%\spicetify` is added to your user `PATH`; autostart is stored in `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.

## Troubleshooting

- **Something failed:** open **Error reports** in the app and share the newest file. It contains the error message, stack trace, command output, Spicetify/Spotify versions, paths, config and the last log lines.
- **"Spicetify not found":** open **Set up…** and let the app install Spicetify. Remember that this app requires Spicetify – it cannot update or repair anything without it.
- **Spotify was installed from the Microsoft Store:** Spicetify does not support that version. Install Spotify from [spotify.com/download](https://www.spotify.com/download/windows/) instead (your account and playlists stay the same).
- **"Update check failed":** GitHub was not reachable (no internet, firewall, proxy). The next check runs automatically after the configured interval.
- **Windows shows "Unknown publisher":** expected for an unsigned open-source build – use *More info → Run anyway*, or build it yourself.

## Building from source

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Inno Setup 6](https://jrsoftware.org/isdl.php) (only for building the installer)
- Git (optional)

### Build

```powershell
# from the repository root
.\scripts\build-release.ps1 -Version 1.0.0
```

The script

1. publishes a **self-contained** single-file `win-x64` EXE (the .NET runtime is bundled, so users do not need .NET installed) to `dist\app\SpicetifyManager.exe`,
2. compiles the Inno Setup script `installer\SpicetifyUpdateRepair.iss` into `dist\Spicetify-Update-Repair-Setup-<version>.exe`,
3. writes `dist\Spicetify-Update-Repair-Setup-<version>.exe.sha256`.

Optional parameters:

```powershell
.\scripts\build-release.ps1 -Version 1.0.0 -Publisher "Your Name" -RepoUrl "https://github.com/you/Spicetify-Update-Repair"
.\scripts\build-release.ps1 -Version 1.0.0 -SkipInstaller   # only the self-contained EXE
```

### GitHub Actions and releases

- `.github/workflows/ci.yml` builds the project on every push and pull request.
- `.github/workflows/release.yml` runs when a tag like `v1.0.0` is pushed: it builds the app and installer and creates a GitHub release with the installer and its SHA-256 checksum attached.

```powershell
git tag v1.0.0
git push origin v1.0.0
```

### Project structure

```
.
├─ .github/workflows/        CI and release automation
├─ docs/screenshots/         Screenshots used in the README
├─ installer/                Inno Setup script
├─ scripts/build-release.ps1 Build script (app + installer + checksum)
├─ src/SpicetifyManager/
│  ├─ Program.cs             App controller, tray icon, update/repair flows, first-run handling
│  ├─ Services.cs            Spicetify calls, GitHub API, Spicetify installer, patch detection, logging, error reports
│  ├─ Forms.cs               Main window, setup assistant, update popup, DPI scaling
│  ├─ app.ico                App icon
│  └─ SpicetifyManager.csproj
├─ CHANGELOG.md
├─ LICENSE                   MIT
└─ README.md
```

## Contributing

Issues and pull requests are welcome. Please include the relevant error report or log lines when reporting a problem.

## License

[MIT](LICENSE)

## Disclaimer

This project is not affiliated with Spotify AB or with the Spicetify project. "Spotify" is a trademark of Spotify AB. Spicetify is an open-source project by its respective authors. Use at your own risk.

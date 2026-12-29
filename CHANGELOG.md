# Changelog

All notable changes to this project are documented in this file.
The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and this project adheres to [Semantic Versioning](https://semver.org/).

## [1.0.0] - 2026-12-29

### Added

- Automatic Spicetify update checks on startup and every 6 hours via the GitHub releases API.
- Windows notification and update popup ("Install now" / "Later"), shown once per new version.
- One-click update: `spicetify upgrade`, version verification, re-patch and Spotify restart.
- Automatic Spotify repair after Spotify updates (`.spa` detection, missing wrapper, version mismatch) including `restore backup apply` fallback and patch verification.
- Manual repair button.
- First-run setup assistant: checks Spotify, Spicetify and the Spotify patch; downloads and installs the official Spicetify CLI from GitHub if missing; verifies the download against the SHA-256 digest published by the GitHub release API; patches Spotify and verifies the result; warns about the unsupported Microsoft Store version of Spotify.
- Clear requirement notice: the app only works together with Spicetify and desktop Spotify for Windows.
- Main window with status, version info, log and error report shortcuts, autostart toggle and setup button.
- Tray icon, autostart with Windows, single-instance handling.
- Detailed error reports (`ErrorReports\Error_YYYY-MM-DD_HH-MM-SS.txt`) written immediately on failure.
- DPI-aware dark UI (100 %, 125 %, 150 %, …) and custom app icon.
- English Inno Setup installer (per-user, no admin rights required) with shortcuts and uninstaller.
- Self-contained single-file Windows build (bundles the .NET runtime).
- MIT license, English README, English screenshots, build script, checksum generation, GitHub Actions CI and release workflows.

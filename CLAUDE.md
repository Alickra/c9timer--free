# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

C9Timer is a boss respawn timer for the game "第九大陆" (Continent of the Ninth Seal / C9). It tracks boss kill times, counts down to respawns, and sends notifications.

## Build & Run

```bash
# Debug build (x64)
dotnet build C9Timer/C9Timer.csproj -c Debug -p:Platform=x64

# Release build (self-contained)
dotnet publish C9Timer/C9Timer.csproj -c Release -r win-x64 --self-contained true -o publish/win-x64

# Build EXE installer (requires Inno Setup 6)
powershell ./build-exe.ps1

# Build MSI installer (requires WiX)
powershell ./build-msi.ps1
```

## Architecture

### WinUI 3 + MVVM (.NET 10, C#)

Services and ViewModels are registered as static singletons on `App` (no DI container). Access them via `App.DataService`, `App.TimerService`, `App.BossListViewModel`, etc.

**Data flow:** User config files live in `%APPDATA%\C9Timer\Data\` (JSON). Default configs are embedded as assembly resources in `Assets/Config/default_*.json` and copied on first run. `DataService` handles all file I/O with a `SemaphoreSlim` file lock.

**Key services:**
- `TimerService` — 1-second tick loop updating boss countdown states (refreshed/warning/waiting)
- `LogWatcherService` — tails the game's log files (GBK-encoded), regex-matches boss kill lines, auto-records kills
- `NotificationService` — Windows Toast notifications via CommunityToolkit
- `TrayIconService` — system tray icon via H.NotifyIcon.WinUI
- `HotkeyService` — global hotkeys via NHotkey.WinUI
- `AuthService` / `RoomService` / `LeaderboardService` / `ForumService` — HTTP + Socket.IO clients for the backend

**Online features:** Auth, multiplayer rooms (real-time boss sync via Socket.IO), leaderboards, and a trading forum. The client uses `SocketIOClient` NuGet package.

## Key Conventions

- Language: UI text and comments are in Chinese (简体中文). Code identifiers are in English.
- The client targets `net10.0-windows10.0.19041.0` with `WindowsPackageType=None` (unpackaged WinUI 3 app, no MSIX).
- `PublishTrimmed` is intentionally disabled — trimming breaks System.Text.Json deserialization of the data models.
- Single-instance enforcement via a named Mutex (`Global\C9Timer_SingleInstance_B7E3A1D0`).
- Win32 interop is used for minimum window size enforcement (WM_GETMINMAXINFO subclassing) and finding existing instances.
- XAML converters in `Helpers/` handle boss status colors, level colors, map names, and visibility toggles.

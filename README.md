# PES 2018 Revived Connect 1.3.0

Windows x64 player launcher built on .NET Framework 4.8 and Microsoft Edge WebView2 Runtime. This release uses a WinForms host window with an embedded WebView2 UI compiled into a single EXE. Web profile and ranking links open in the system browser.

## Upgrading to v1.3

Close the previous launcher. Extract v1.3 into a new user-writable folder and keep the filename `Revived.Connect.exe`. If you use a custom configuration, copy your `Revived.json` alongside the EXE and configure `webApi` (including port, e.g. `http://127.0.0.1:8080/api/web/v1`) as described in the [backend guide](Docs/API.md). Your existing game folder, preferences, and patch records are preserved.

**To play online, the server operator must serve `GET /api/web/v1/launcher`.** The default configuration points to `http://127.0.0.1:8080/api/web/v1`. If the endpoint returns `503` or is unreachable, the launcher applies the last valid version policy cached within the past 24 hours. If no policy is cached or the cache has expired, online Play stays blocked — choose **Check again** or **Play Offline**.

## Getting started

1. Extract the release package. Place `Revived.json` next to `Revived.Connect.exe` and run the launcher. The default configuration targets localhost (`127.0.0.1`).
2. On **Home**, click **Connect**. Select `PES2018.exe` if prompted. Review the server address in the confirmation dialog before approving HOSTS changes and the Windows administrator prompt.
3. The eight domain mappings persist after the launcher closes. **Play** is enabled once the launcher version is supported, required packages are up to date, HOSTS entries match, HTTP health passes, and the Gate server responds. Open **Connection** to inspect HTTP, Gate, and STUN checks. The relay port is shown for reference.
4. To bypass online checks when the server is not ready or HOSTS is not connected, choose **Select folder** and then **Play Offline**. This launches the game without modifying HOSTS. Choose offline mode in-game if prompted.
5. Click **Disconnect** on Home or Settings to restore the launcher's HOSTS backup. If HOSTS was modified externally afterwards, automatic restoration is skipped to protect third-party changes. Backups are stored in `%SystemRoot%\System32\drivers\etc\R18Connect-backups`.

## Downloads and recovery

- **Pause** keeps already-downloaded partial data. **Resume** continues the queue. If the launcher closes during an active transfer, it attempts to resume on next launch. Explicitly paused items stay paused. **Cancel** asks for confirmation before discarding unfinished partial files.
- Transfer speed and estimated remaining time are shown on Home and Downloads while active. If a source does not support byte-range resume, the launcher tries configured mirrors. If all sources only serve full files, the active file restarts from byte 0.
- Open **Downloads → Verify & Repair**. Select missing or modified packages to restore and confirm. Unmanaged CPKs are left untouched. Recovery requires a matching copy in the local cache or the catalog. Close PES before repairing files.
- Optional EXE updates are offered in **Settings**. When the installed launcher falls below the minimum version, **Update Launcher** appears on Home. Upon confirmation, the app verifies the file digest and release signature before swapping and restarting. If startup fails, the helper attempts to restore the previous version.

## Community and additional data

- **Activity** displays lobbies, live matches, results, users, clubs, and players. **Matches** shows tournament schedules. **Rankings** separates Online Divisions, myClub PvP, and myClub VS COM.
- **Download patches** opens the Patch Manager. Choose **Download** then **Install** for new packages. For newer releases, choose **Update** and confirm. Close the game before installing. The launcher downloads, verifies, and replaces its managed CPKs in place without requiring manual uninstall first. Backups are saved in `download\.revived-backups`. When an update is available, **Uninstall** is located inside the package details view.
- After selecting the game folder, **Update** appears on Home whenever required packages or their dependencies need to be installed or updated. Confirm once to run the queue. The progress bar shows package order, size, and current file percentage. Completed packages remain installed. Once all requirements are met, **Play** returns if the connection is ready. The game is never launched automatically.
- **Play Offline** remains available before starting the queue. During installation, wait until completion before opening the game. The catalog is refreshed automatically about every 30 seconds while the launcher is visible, using the `manifest` URL in `Revived.json`. Admin panels are managed separately by the server operator.
- Community feeds and patch catalogs require compatible backend endpoints. When unavailable, the launcher does not populate tables with placeholder numbers. See the [API guide](Docs/API.md) for JSON contracts, server requirements, and running the bundled Node.js preview server.
- Game path, preferences, and download cache are stored under `%LOCALAPPDATA%\Revived\Connect`. Photography, font sources, and licenses are listed in `Credits.txt`.

## Building from source

Requires PowerShell (5.1 or 7) and Visual Studio Build Tools with Roslyn on Windows x64. WebView2 dependencies live in `Client/SDK`. Active source code is in `Client`, tests in `Tests`, and documentation in `Docs`.

```powershell
./build.ps1 -Test
# Additional checks with Node.js and WebView2
./Tests/Views.ps1
./Tests/Resume.ps1
./Tests/UpdateFlow.ps1
```

Build output is written to `Release/1.3.0`. Subsequent builds preserve any existing `Revived.json` there. To change the embedded defaults, edit `Client/Revived.json` before building. Tests use temporary local HTTP servers, a fixture HOSTS file, and a mock game directory.

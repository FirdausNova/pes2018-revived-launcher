<div align="center">
  <img src="Docs/assets/r18-avatar.png" width="80" alt="">
  <h1>PES 2018 Revived Connect</h1>
  <p>The Windows launcher for <a href="https://github.com/FirdausNova/pes2018-revived">PES 2018 Revived</a> on PC.<br>
  Join a community server, manage your patches and follow live matches.</p>
  <p>
    <a href="README.id.md"><strong>Bahasa Indonesia</strong></a> &nbsp; · &nbsp;
    <a href="#quick-start">Quick start</a> &nbsp; · &nbsp;
    <a href="#local-package-checks">Patch Manager</a> &nbsp; · &nbsp;
    <a href="Docs/Server.md">Server setup</a> &nbsp; · &nbsp;
    <a href="Docs/API.md">API contract</a>
  </p>
  <img src="Docs/assets/home-en.png" width="100%" alt="Revived Connect Home with Play, Play Offline and a sample live score">
</div>

## Where to start

**Playing PES 2018?** Start with your own PC copy of the game. Ask your community operator for `Revived.Connect.exe` and its matching `Revived.json`. Version 1.3.0 runs on Windows x64 with .NET Framework 4.8 and Microsoft Edge WebView2 Runtime.

**Running a community?** Follow the [server setup guide](Docs/Server.md) and customize the [example configuration](Docs/examples/Revived.server.json). You can change servers without rebuilding the launcher. The game server and [player website](https://github.com/FirdausNova/pes2018-revived-web) run separately.

**Working on the launcher?** Jump to [building and testing](#developer-setup) or [preview the goal timeline](#match-details) with sample data.

## Quick start

> [!IMPORTANT]
> The default configuration points to `127.0.0.1`, your own PC. For a remote server, check every service URL in `Revived.json`. Changing `server` alone leaves any explicit URLs unchanged.

1. Extract all three files into a writable folder. Back up your existing `Revived.json` before upgrading. For community play, put the operator’s `Revived.json` beside `Revived.Connect.exe` and keep `Credits.txt` in the same folder.
2. Run the launcher. On **Home**, select **Connect** and locate `PES2018.exe` if prompted.
3. Review the server address before approving the Windows administrator prompt. Connect maps eight game domains in Windows HOSTS. The mappings remain active after the launcher closes.
4. Complete any required updates, then choose **Play**. The launcher waits for a supported version, the correct game folder, all eight mappings, HTTP health and Gate connectivity.

**Playing offline** — Choose **Locate game** and then **Play Offline**. Select offline mode in the game if prompted. This path skips the online checks and leaves HOSTS unchanged.

**Disconnecting** — Choose **Disconnect** on Home or in Settings to restore the HOSTS backup. If another program has edited HOSTS since you connected, automatic restoration stops to protect those edits. Backups are in `%SystemRoot%\System32\drivers\etc\R18Connect-backups`.

**Upgrading to 1.3** — Close the previous launcher, extract the new release into a fresh folder and copy over your custom `Revived.json`. Check the [service URLs](Docs/Server.md#2-configure-the-launcher) before reconnecting. Your game folder preference and patch records are preserved.

| View | What you can do |
|---|---|
| **Activity** | Scroll through lobbies, live games and leaderboards. Recent results highlight winners and include the time and mode when available. |
| **Matches** | Follow live scores, tournament schedules and final results. Team names and crests flank the score, with the mode and date below. |
| **Downloads** | Register existing CPKs, review conflicts, manage downloads and repair installed packages. |
| **Rankings** | Compare Online Divisions, myClub PvP and myClub VS COM standings. |
| **Network** | Check HTTP, Gate and STUN. The relay port is shown for reference. |
| **Settings** | Change the game folder or language, check for updates and open your profile. |

## Launcher sign-in

Open **Settings → Profile** to view your account in the default browser. On compatible servers, the launcher requests a [single-use code](Docs/API.md#account-login) and opens the account page with the code in the URL fragment. If automatic sign-in fails, the launcher shows a notice and opens the page for manual sign-in. **Rankings** opens the public standings directly.

The interface supports Indonesian, English, Spanish, Portuguese, Bulgarian and Arabic. In Arabic, the layout reads right to left while the home team stays on the left of the scoreboard and timeline.

## Match details

> **Scorer and assist leaderboards** require [PES 2018 Revived Server v1.2.0](https://github.com/FirdausNova/pes2018-revived/releases/tag/v1.2.0) or later. Match details show an assist only when the server supplies the name for that goal.

Open **Matches → Results** and select a row with a chevron. The timeline shows each scorer on their team's side, including stoppage time (`45+2′`) and extra time (`104′`). When the feed identifies who assisted a goal, their name appears below the scorer. An unnamed scorer appears as **Goal**. Shootout totals appear separately from the timeline.

The recorded score stays unchanged if the event counts disagree. A **Goal details are incomplete** notice flags the mismatch. Rows without valid goal events remain plain and cannot be opened. Press **Esc** or select **×** to return to the list.

<details>
<summary><strong>View a sample match with extra time and a penalty shootout</strong></summary>

![Sample 2–2 match with four goals and a separate 4–3 shootout](Docs/assets/match-en.png)

</details>

## Local package checks

Close PES 2018 and select the game folder before downloading. The launcher checks the game's `download` folder against the catalog, `DpFileList.bin` and its own installation records. It calculates file hashes in the background and reuses them during the session while file size and modification time stay unchanged.

| Status in Downloads | What it means and what to do |
|---|---|
| **Already present** | The name, size and hash match. Choose **Register** to use the existing file without downloading it again. |
| **Conflict** | The same filename contains different data. Choose **Review** and check the exact filename before approving a replacement. The launcher hashes the file again before overwriting it. |
| **Duplicate** | Another filename has the same content. Check the listed names before continuing. The launcher leaves duplicates in place. |
| **Listed · File missing** | The entry exists in `DpFileList.bin`, but the CPK is missing from disk. |
| **Unlisted** | The CPK exists on disk without a matching entry. If it also says **Already present**, choose **Register**. |

**If a required package conflicts**, the queue pauses before downloading it and stays paused across restarts. Choose **Review** to decide whether to replace the file, or use **Play Offline** while the decision is pending. For missing or changed packages already managed by the launcher, use **Verify & Repair**.

### Downloads and recovery

- **Install or update** — Close PES first. In Downloads, choose **Download** and then **Install** for a new package, or **Update** for an existing one. Home can install all required packages and dependencies in one queue. When it finishes, choose **Play** to start the game.
- **Pause or resume** — Pausing keeps partial files. Interrupted transfers resume on the next launch when possible. Manually paused transfers stay paused. If no mirror supports resuming, the current file starts over. **Cancel** asks before discarding partial data.
- **Verify & Repair** — Select missing or changed packages to restore from the local cache or a matching catalog entry. Unmanaged CPKs stay untouched. Package backups are in the game's `download\.revived-backups` folder.
- **Launcher updates** — Optional releases appear in Settings. Required releases appear on Home. The launcher checks the file digest and signature before restarting and attempts to roll back if startup fails.

<details>
<summary><strong>Backup and restore</strong></summary>

Registering a matching CPK preserves the original file when you uninstall the package. If you approve a replacement, uninstalling restores the original CPK and its previous `DpFileList.bin` entry, if one existed. The launcher preserves the contents and relative order of unrelated manual entries and protects `dt80_*` and `LIVE*` files from replacement.

After a successful operation, the launcher keeps up to five backups **per location**, counting protected backups first and filling the remaining slots with the newest ones.

| Location | Always retained |
|---|---|
| `%SystemRoot%\System32\drivers\etc\R18Connect-backups` | The first HOSTS backup and the one referenced by `LastChange.json`. Each `.bak` and its `.bak.json` count as one pair. |
| `download\.revived-backups` in the game folder | Every original file still needed for uninstall, even if that requires more than five folders. |

Cleanup skips unrelated files and unrecognized folders. Locked backups may remain until a later successful operation. A cleanup failure leaves the completed operation in effect.

</details>

<details>
<summary><strong>When Play is unavailable</strong></summary>

Check **Network** first. If HTTP and Gate pass, check the game folder, connection mappings and any pending updates. The launcher also needs a valid [version policy](Docs/API.md#windows-application-updates). If the service is down, a policy cached for the same URL works for less than 24 hours. Choose **Retry** or **Play Offline** if no valid policy is available.

The game path, preferences and download cache are under `%LOCALAPPDATA%\Revived\Connect`.

</details>

## Developer setup

Use PowerShell 5.1 or 7 on Windows x64 with Visual Studio Build Tools and Roslyn. The WinForms host embeds the [WebView2 UI](Client/UI) and uses the SDK in `Client/SDK`. Run from the repository root.

```powershell
.\build.ps1 -Test
```

For the public ZIP, package the freshly built `Release/1.3.0/Revived.Connect.exe` with [Client/Revived.json](Client/Revived.json) and [Client/Credits.txt](Client/Credits.txt). The build preserves local settings in the Release folder, so exclude its configuration. Tests use temporary local services, a HOSTS fixture and a mock game directory.

For additional checks with Node.js and WebView2, run the following scripts.

```powershell
.\Tests\Views.ps1
.\Tests\MatchDetail.ps1
.\Tests\Resume.ps1
.\Tests\UpdateFlow.ps1
```

To work on the UI without a live backend, follow the [local preview instructions](Docs/API.md#previewing-sample-data-without-modifying-the-game-server). In **Matches → Results**, the [sample results](Docs/examples/results.json) demonstrate a complete timeline, a partial timeline and a result without events.

---

[Photo credits and licenses](Client/Credits.txt) · [Web portal](https://github.com/FirdausNova/pes2018-revived-web) · Screenshots from Revived Connect 1.3.0 with sample data

Unofficial fan project. Players supply their own copy of PES 2018.

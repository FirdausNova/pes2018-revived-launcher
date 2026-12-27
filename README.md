# PES 2018 Revived Connect

**Version 1.3.0** · Windows x64 · .NET Framework 4.8 · Microsoft Edge WebView2 Runtime

Revived Connect launches PES 2018, connects the game to a community server and manages CPK patches. You can also follow live scores, check rankings and open your web profile from the launcher.

| I want to… | Start here |
|---|---|
| Play online or offline | [Player setup](#player-setup) |
| Connect players to my server | [Server setup guide](Docs/Server.md) · [Example Revived.json](Docs/examples/Revived.server.json) |
| Implement the backend or portal | [API reference](Docs/API.md) · [Account login](Docs/API.md#account-login) |
| Build and test the launcher | [Developer setup](#developer-setup) |

> **Using the default configuration?** It points to `127.0.0.1`, which means your own PC. To join a community server, use the `Revived.json` supplied by its operator. Hosting a game requires a separate PES 2018 server.

## Player setup

1. Extract the release into a folder where you have write access. Keep `Revived.Connect.exe` and the operator's `Revived.json` together.
2. Run the launcher. On **Home**, select **Connect** and locate `PES2018.exe` if prompted.
3. Review the server address before approving the Windows administrator prompt. Connect maps eight game domains in Windows HOSTS. The mappings remain active after the launcher closes.
4. Complete any required updates, then choose **Play**. The launcher waits for a supported version, the correct game folder, all eight mappings, HTTP health and Gate connectivity.

**Playing offline** — Choose **Locate game** and then **Play Offline**. Select offline mode in the game if prompted. This path skips the online checks and leaves HOSTS unchanged.

**Disconnecting** — Choose **Disconnect** on Home or in Settings to restore the HOSTS backup. If another program has edited HOSTS since you connected, automatic restoration stops to protect those edits. Backups are in `%SystemRoot%\System32\drivers\etc\R18Connect-backups`.

**Upgrading to 1.3** — Close the previous launcher, extract the new release into a fresh folder and copy over your custom `Revived.json`. Check the [service URLs](Docs/Server.md#2-configure-the-launcher) before reconnecting. Your game folder preference and patch records are preserved.

## Inside the launcher

| View | What you can do |
|---|---|
| **Activity** | Browse active lobbies, live games, recent results and player or club leaders. |
| **Matches** | Follow live scores, tournament schedules and final results. |
| **Rankings** | Compare Online Divisions, myClub PvP and myClub VS COM standings. |
| **Network** | Check HTTP, Gate and STUN. The relay port is shown for reference. |
| **Settings** | Change the game folder or language, check for updates and open your profile. |

**Profile** opens the account page in your default browser. On compatible servers, the launcher requests a one-time code to sign you in. If automatic login is unavailable, the page still opens for manual sign-in. **Rankings** opens the public standings directly.

### Downloads and recovery

- **Install or update** — Close PES first. In Downloads, choose **Download** and then **Install** for a new package, or **Update** for an existing one. Home can install all required packages and dependencies in one queue. When it finishes, choose **Play** to start the game.
- **Pause or resume** — Pausing keeps partial files. Interrupted transfers resume on the next launch when possible. Manually paused transfers stay paused. If no mirror supports resuming, the current file starts over. **Cancel** asks before discarding partial data.
- **Verify & Repair** — Select missing or changed packages to restore from the local cache or a matching catalog entry. Unmanaged CPKs stay untouched. Package backups are in the game's `download\.revived-backups` folder.
- **Launcher updates** — Optional releases appear in Settings. Required releases appear on Home. The launcher checks the file digest and signature before restarting and attempts to roll back if startup fails.

### When Play is unavailable

Check **Network** first. If HTTP and Gate pass, check the game folder, connection mappings and any pending updates. The launcher also needs a valid [version policy](Docs/API.md#windows-application-updates). If the service is down, a policy cached for the same URL works for less than 24 hours. Choose **Retry** or **Play Offline** if no valid policy is available.

The game path, preferences and download cache are under `%LOCALAPPDATA%\Revived\Connect`. See [Credits.txt](Client/Credits.txt) for photography, fonts and licenses.

## Developer setup

Use PowerShell 5.1 or 7 on Windows x64 with Visual Studio Build Tools and Roslyn. The WinForms host embeds the [WebView2 UI](Client/UI) and uses the SDK in `Client/SDK`. Run from the repository root.

```powershell
.\build.ps1 -Test
```

The build writes `Release/1.3.0/Revived.Connect.exe` and preserves an existing `Revived.json` in that directory. [Client/Revived.json](Client/Revived.json) supplies embedded defaults. Tests use temporary local services, a HOSTS fixture and a mock game directory.

For additional checks with Node.js and WebView2, run the following scripts.

```powershell
.\Tests\Views.ps1
.\Tests\Resume.ps1
.\Tests\UpdateFlow.ps1
```

To work on the UI without a live backend, follow the [local preview instructions](Docs/API.md#previewing-sample-data-without-modifying-the-game-server).

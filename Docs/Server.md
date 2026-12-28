# Connecting players to your own PES 2018 server

[Launcher README](../README.md) · [Example configuration](examples/Revived.server.json) · [API contracts](API.md)

This repository builds the Windows launcher. You supply a compatible PES 2018 game server, a web API and, for browser features, a web portal. They can share a machine or run on separate hosts. The bundled Node.js preview only serves sample data.

**Already running a server?** Start with [the player configuration](#2-configure-the-launcher), then [test from a player PC](#4-test-from-a-player-pc). You can switch servers without rebuilding the EXE.

## 1. Prepare the services

Use an IPv4 address reachable by players. For a LAN, use the server's LAN address. For Internet players, use the public address and route traffic to the correct host. Check the game server's advertised address (`public_host` where supported). A service bound only to `127.0.0.1` is reachable only from its own machine.

| Service | Default or example address | What players need |
|---|---|---|
| Game HTTP | TCP 8080 | `GET /health` must return HTTP 200 with `{"status":"ok","game":"PES2018"}`. The launcher always uses plain HTTP to the configured IPv4 and port for this check. |
| Gate | TCP 10000 | Run the compatible Gate service. A successful TCP connection passes the launcher's Gate check. |
| STUN | UDP 3478 | Respond to STUN Binding requests. The Network tab reports the result. |
| GameRelay | UDP 15000 | Match the relay port to the game server. The launcher displays the configured port without testing it. |
| Web API | `https://api.example.org` | Serve version policy, feeds and optional login under `/api/web/v1`. The example also serves patches under `/dlc/`. |
| Web portal | `https://play.example.org` | Serve `/id/account/` and `/id/rankings/` for the system browser. |

Match the firewall and any router port forwarding to the services you actually run. Use the correct transport for each port. With an HTTPS reverse proxy, route the API and portal hostnames to their respective services. Keep the separate HTTP health route reachable by IP.

**HOSTS changes only affect name resolution.** Connect maps the [eight game domains](../Client/HostsBackend.ps1#L3) to one IPv4 on each player's PC. If the game uses port 80, the server or proxy must also handle the game's requests on port 80. Changing `httpPort` does not change the ports the game itself uses.

## 2. Configure the launcher

Close the launcher. If moving from a different server, use **Disconnect** before closing it. Back up any existing configuration. Copy [Revived.server.json](examples/Revived.server.json) into the player folder as `Revived.json` and replace the example addresses before launching.

```text
Revived.Connect.exe
Revived.json
Credits.txt
```

| Replace in the example | Where to change it | Use your own value |
|---|---|---|
| `203.0.113.10` | `server` | Game server IPv4 only, without a hostname, scheme, port or path |
| `8080`, `10000`, `3478`, `15000` | `httpPort`, `gatePort`, `stunPort`, `relayPort` | Player-facing ports as integers from 1 through 65535 |
| `play.example.org` | `portal` | Portal base URL, without the account or rankings path |
| `api.example.org` | `webApi`, `news`, `community`, `launcherVersion`, `manifest` | Replace every occurrence. Include a nonstandard port in each URL if needed. |

**Changing only `server` leaves explicit URLs unchanged.** On a player's machine, `127.0.0.1` points back to that player. The following rules help when services are split across machines.

| Setting | How the launcher uses it |
|---|---|
| `webApi` | Base for status, lobbies, results, rankings and login. If empty, defaults to `http://{server}:{httpPort}/api/web/v1`. |
| `news`, `launcherVersion` | Full URLs. Empty values default to `{webApi}/changelog` and `{webApi}/launcher`. |
| `community` | Base for live matches, tournaments, leaderboards and myClub. Set to `""` to disable these sections. Core results and rankings remain available. |
| `manifest` | Full catalog URL. If empty, defaults to `http://{server}:{httpPort}/dlc/patch_manifest.json`, even when `webApi` points elsewhere. |
| `requireCatalogForOnline` | Leave `false` for the initial rollout. Set to `true` when online play must require a successful catalog fetch during the session. |
| `externalHosts` | Keep `[]` for same-origin patch files. For an external HTTPS source, list bare hostnames such as `["cdn.example.org"]` and supply SHA-256 for each package. |

For public releases, package [Client/Revived.json](../Client/Revived.json) directly. The build preserves a local `Release/1.3.0/Revived.json`, which may point to a private server. For a community deployment, give players a configured copy to place beside the EXE. It overrides the embedded defaults without a rebuild.

## 3. Publish the endpoints

### Required for a fresh online client

Serve the health and Gate services above and publish a valid version policy at `launcherVersion`. For a deployment where every player already runs 1.3.0 and no upgrade is offered, the following HTTP 200 JSON response is sufficient.

```json
{
  "ok": true,
  "release": {
    "minimum_version": "1.3.0",
    "latest_version": "1.3.0"
  }
}
```

**Offering an automatic update.** Set `latest_version` to the version you are distributing. Set `minimum_version` to the oldest version you still support. Use [the publishing script](API.md#windows-application-updates) on the final EXE to generate the direct HTTPS `download_url`, byte `size`, `sha256` and `signature`. Supply the changelog and wrap the result in `{"ok":true,"release":{...}}`. The player ZIP is for manual installation. Its hash and the sample metadata in `Docs/examples` cannot validate the EXE. Test the policy on a fresh client because a cached policy may remain valid for 24 hours.

### Optional features

| Feature | What to deploy |
|---|---|
| Activity and matches | Serve the [feed contracts](API.md#endpoint-payload-reference) with real data. Use an empty `items` array for a healthy empty feed. Configure `server.pes_game_dir` or `PES18_GAME_DIR` on a compatible backend for club and player images. |
| Scorers and assists | Run PES 2018 Revived Server v1.2.0 or later. Set `community` to the API base ending in `/api/web/v1` and check `/leaderboards` for the `scorers` and `assists` metrics. [Per-goal assists](API.md#optional-goal-events-for-results) are optional. |
| Profile | Implement [POST /auth/code](API.md#account-login) and portal redemption. The ID supplied by the launcher alone cannot prove ownership. If the server cannot independently verify the player, reject the request and let the player sign in on the website. |
| Rankings | Serve the browser page separately from the JSON ranking feed. |
| Patches | Publish [the catalog and CPKs](API.md#patch-manager). With no packages, serve `{"format":1,"files":[]}`. Test downloads before marking packages required. |

## 4. Test from a player PC

Run these commands in Windows PowerShell from the folder containing the configured EXE. They read the explicit URLs in the example configuration. Replace all placeholders first.

```powershell
$c = Get-Content .\Revived.json -Raw | ConvertFrom-Json
Invoke-RestMethod ("http://{0}:{1}/health" -f $c.server, $c.httpPort)
Test-NetConnection -ComputerName $c.server -Port $c.gatePort -InformationLevel Quiet
(Invoke-RestMethod $c.launcherVersion).release
Invoke-RestMethod "$($c.webApi)/status"
Invoke-RestMethod $c.manifest
```

Expect `ok` and `PES2018` from health, `True` from Gate, two version numbers from the release and `format` equal to 1 from the catalog. The status and catalog checks depend on the optional features deployed.

1. Open **Network** and check HTTP, Gate and STUN. A TCP test cannot validate the UDP services.
2. Select the game folder, choose **Connect** and confirm the correct IPv4. Verify all eight mappings and complete any required updates.
3. Start **Play** and test a real match from another network for an Internet deployment. The launcher checks alone cannot establish that matchmaking and relay traffic work.
4. Check **Profile**, **Rankings** and **Downloads** separately. A successful health check does not exercise those hosts.

## Troubleshooting

| Symptom | First check |
|---|---|
| Works on the server PC only | Search the distributed JSON for loopback addresses. Check service bindings and forwarding from another PC. |
| HTTP works but Play is blocked | Check Gate, the eight mappings, selected game folder, version policy and required packages. Check catalog availability if strict mode is enabled. |
| Old players can play but new players cannot | Verify the live version endpoint and its JSON wrapper. A cached policy can hide an outage. |
| News or version checks still use the old host | Inspect the explicit URLs in the file next to the running EXE, then restart the launcher. |
| Profile opens without signing in | Verify the POST endpoint and portal redemption. Check status codes without recording IDs or codes. |
| A patch is rejected | Check file size, SHA-256, the manifest origin and any external HTTPS hostnames. |

To roll back a server change, disconnect, close the launcher, restore the previous `Revived.json`, reopen it and reconnect. If HOSTS has been edited separately, review the backup before making further changes.

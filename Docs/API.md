# API Reference for PES 2018 Revived Connect 1.3

This document describes the HTTP contracts used by the `Release/1.3.0` executable. The client reads public data with GET and requests a one-time login code with POST when a player selects Profile. The launcher does not access the game database directly or require admin tokens. All names, statistics, and dates inside `examples/` are sample fixtures.

For a deployment checklist, player configuration and connectivity tests, see the [server setup guide](Server.md).

## Starting from three services

| Key in `Revived.json` | Default value | Responsibility |
|---|---|---|
| `server` | `127.0.0.1` | Game server IPv4 address used for HOSTS, HTTP, Gate, and STUN |
| `httpPort` | `8080` | HTTP port on the Python server (used for `/health` and default URLs) |
| `gatePort` | `10000` | Gate TCP port |
| `stunPort` | `3478` | STUN UDP port |
| `relayPort` | `15000` | GameRelay port displayed on the Connection tab |
| `portal` | `http://127.0.0.1:4321` | Astro web portal. Opens `/id/account/` and `/id/rankings/` in the browser |
| `webApi` | `http://127.0.0.1:8080/api/web/v1` | Base for `/status`, `/rankings`, `/results`, `/lobbies`, `/auth/code` and `/auth/link/*`. Also supplies default news and version URLs when those settings are empty. |
| `news` | `http://127.0.0.1:8080/api/web/v1/changelog` | Changelog and announcements feed URL |
| `community` | `http://127.0.0.1:8080/api/web/v1` | Base URL for community feeds and image assets (`/live`, `/leaderboards`, `/competitions`, `/myclub/pvp`, `/myclub/vscom`, `/assets/*`). Empty string disables those sections in the UI |
| `launcherVersion` | `http://127.0.0.1:8080/api/web/v1/launcher` | Launcher version policy and EXE update metadata |
| `manifest` | `http://127.0.0.1:8080/dlc/patch_manifest.json` | CPK patch catalog |
| `requireCatalogForOnline` | `false` | When `true`, online Play requires a successfully fetched catalog for the session |
| `externalHosts` | `[]` | Allowlist of HTTPS hostnames permitted to serve external patch files |

Place `Revived.json` next to the EXE. Close the launcher, edit the configuration, and reopen it. Without this file, the EXE falls back to the embedded defaults. Update each service URL individually when migrating hosts — changing `server` alone does not rewrite explicit `portal`, `webApi`, `news`, `launcherVersion`, `manifest`, or `community` URLs.

**Suggested backend rollout order.** Start with game HTTP health, Gate and the launcher version endpoint. Then enable the public feeds and CPK assets in `pes18_server/http_web_api.py`. Configure `server.pes_game_dir` (or `PES18_GAME_DIR`) on the server to enable club emblems and player portraits. Keep public feeds separate from admin routes.

**Deployment notes.** Always use addresses reachable from players' PCs (`127.0.0.1` resolves to the player's own machine). Check `public_host` in the game server configuration. HOSTS only maps domain names to IP addresses and does not remap HTTP ports. If the game expects port 80, ensure your HTTP server or reverse proxy listens on port 80. The launcher does not modify server configuration.

## Service contracts

All paths are relative to `community` unless marked as a full URL or game server path. Open any file in the Example JSON column to inspect the full payload shape.

| Method & Path | Example JSON | Usage | Availability in backend |
|---|---|---|---|
| `POST /api/web/v1/auth/code` | [Account login](#account-login) | One-time browser sign-in | Requires a compatible backend and portal |
| `POST /api/web/v1/auth/link/preview` | [Account linking](#account-linking) | Identify the active player | Single PC or trusted LAN |
| `POST /api/web/v1/auth/link/confirm` | [Account linking](#account-linking) | Link after explicit approval | Single-use confirmation token |
| `GET /health` on game server | [health](examples/health.json) | HTTP health status | Served by `pes18_server/http_server.py` |
| `GET /api/web/v1/launcher` | [launcher_version](examples/launcher_version.json) | Mandatory or optional EXE updates (`{"ok": true, "release": {...}}`) | Served by `pes18_server/http_web_api.py` (`503` when unconfigured) |
| `GET /api/web/v1/status` | [status](examples/status.json) | Online player, lobby, and live match counts (`{"ok": true, "counts": {...}}`) | Served by `pes18_server/http_web_api.py` |
| `GET /api/web/v1/changelog` | [changelog](examples/changelog.json) | Revived news & release announcements (`{"ok": true, "items": [...], "announcements": [...]}`) | Served by `pes18_server/http_web_api.py` |
| `GET /api/web/v1/rankings` | [rankings](examples/rankings.json) | Online Divisions rankings (`{"ok": true, "items": [...]}`) | Served by `pes18_server/http_web_api.py` |
| `GET /api/web/v1/results` | [results](examples/results.json) | Recent match score history (`{"ok": true, "items": [...]}`) | Served by `pes18_server/http_web_api.py` |
| `GET /api/web/v1/lobbies` | [lobbies](examples/lobbies.json) | Active rooms and capacity (`{"ok": true, "items": [...]}`) | Served by `pes18_server/http_web_api.py` |
| `GET /dlc/patch_manifest.json` | [patch_manifest](examples/patch_manifest.json) | CPK catalog | Served by Python server when published |
| `GET /dlc/<name>.cpk` | CPK binary | Direct patch download | Served by Python server |
| `GET /api/web/v1/live` | [live](examples/live.json) | In-progress matches (`{"ok": true, "items": [...]}`) | Served by `pes18_server/http_web_api.py` |
| `GET /api/web/v1/competitions` | [competitions](examples/competitions.json) | Tours, cups, qualifiers, knockouts (`{"ok": true, "items": [...]}`) | Served by `pes18_server/http_web_api.py` |
| `GET /api/web/v1/leaderboards` | [leaderboards](examples/leaderboards.json) | Top users, clubs, and footballers (`{"ok": true, "items": [...]}`) | Served by `pes18_server/http_web_api.py` |
| `GET /api/web/v1/myclub/pvp` | [PvP](examples/myclub/pvp.json) | myClub PvP rankings (`{"ok": true, "items": [...]}`) | Served by `pes18_server/http_web_api.py` |
| `GET /api/web/v1/myclub/vscom` | [VS COM](examples/myclub/vscom.json) | myClub VS COM rankings (`{"ok": true, "items": [...]}`) | Served by `pes18_server/http_web_api.py` |
| `GET /api/web/v1/assets/(club\|player)/<id>.png` | PNG | Club crests & player portraits from local CPK files | Served by `pes18_server/http_web_api.py` |
| `GET /api/web/v1/assets/avatar/<32-hex>.<ext>` | PNG, JPEG or GIF | Optional account profile picture | 2 MiB maximum |

### HTTP rules

- Return HTTP 200 with UTF-8 JSON, ideally `Content-Type: application/json; charset=utf-8`. Avoid redirects, HTML login pages, cookies, and auth tokens. Public feed requests use GET with no body or required query parameters.
- News and community feeds use the `{"items":[...]}` envelope. Return `{"items":[]}` when the service is healthy but empty. Return HTTP 503 when upstream data is unavailable. Non-200 responses, malformed JSON, or timeouts render as unavailable — never coerce failed requests to `0`.
- Per-endpoint JSON limit is 1 MiB before parsing, with up to 500 items read. Return newest entries first. There is no pagination in 1.3. Serve uncompressed JSON. Timeouts are 3 seconds for health checks and 6 seconds for feeds and manifests. The launcher refreshes community feeds roughly every 30 seconds while active; the patch catalog is polled separately. Always return fresh snapshots and move completed matches out of `live`.
- Follow the field types in the examples. Send numeric values as JSON numbers and timestamps as ISO 8601 strings with timezone (e.g., `2026-12-26T12:00:00Z`). The launcher converts timestamps to local time. Use stable IDs, public display names, and plain text. Never expose player IP addresses, SteamIDs, tokens, or login credentials.
- Health returns `{"status":"ok","game":"PES2018"}`. Gate accepts TCP connections. STUN answers RFC 5389 Binding Requests. Relay status is informational only. Passing HTTP health alone does not guarantee match completion.
- Connect configures the 8 PES 2018 domains listed in `Client/HostsBackend.ps1`. Online Play checks HTTP health, Gate connectivity, game installation, and all 8 HOSTS entries. Community feed outages never block launching the game.

## Account login

Selecting **Profile** reads the `ActiveUser` DWORD under `HKCU\Software\Valve\Steam\ActiveProcess`. For a nonzero value, the launcher adds the unsigned DWORD to `76561197960265728` and sends the resulting 17 decimal digits as a JSON string. The endpoint is relative to `webApi`, independently of `community`.

```http
POST /api/web/v1/auth/code
Content-Type: application/json; charset=utf-8

{"steam_id":"<17 decimal digits>"}
```

Return HTTP 200 with a nonempty one-time code and a positive integer lifetime in seconds. Use `Cache-Control: no-store`.

```json
{"ok":true,"code":"<one-time code>","expires_in":60}
```

The launcher opens `{portal}/id/account/#code=<percent-encoded code>` in the system browser. The portal must read the fragment in client-side code, clear it from browser history and redeem the code once before it expires. The fragment is absent from the initial HTTP request. Never put the code in the query string. Use HTTPS in production and keep identifiers and codes out of logs, files and notifications.

**Server responsibility.** A caller can supply any player ID. Require independent proof of account ownership, such as an existing verified session linked to that ID, before issuing a code. Reject unverified requests with HTTP 403. The launcher sends no additional proof in this request.

If the DWORD is missing, unreadable or zero, the launcher skips the POST. Failed requests, invalid payloads and six-second timeouts fall back to the plain account page with a localized notice. The initial HTTP 403 with `error.code` equal to `CODE_REQUEST_DENIED` offers the linking flow below first. Double clicks share one attempt. Rankings opens `{portal}/id/rankings/` directly. The bundled preview server does not issue login codes.

### Account linking

**Deployment limit.** Enable IP-based linking only on a single PC (`localhost_only`) or a trusted LAN (`active_session_ip`). Several players can share a public IP. Public servers must disable this flow until they can verify ownership independently in the game.

A code denial can also indicate a policy restriction. The launcher lets the player open the regular sign-in page or choose **Link account**. The player must stay signed in to the game throughout the process.

1. After the player chooses linking, POST `{"player_id":"<17 decimal digits>"}` to `auth/link/preview` relative to `webApi`. The server checks for exactly one active account with a player profile at the resolved client IP.
2. If the response has `already_linked: true`, skip confirmation. Otherwise show the returned player name as plain text. Cancel or Esc at this prompt stops the operation.
3. Only **Yes** sends `{"player_id":"<17 decimal digits>","confirm_token":"<single-use token>"}` to `auth/link/confirm`. The server rechecks the active account, IP and ID before linking. Require HTTP 200 with `ok: true` and `linked: true`.
4. After confirmation or an existing link, retry `auth/code` once and use the normal fragment handoff. A second denial opens manual sign-in without another prompt.

Example preview response for a new link

```json
{"ok":true,"already_linked":false,"confirm_token":"<single-use token>","expires_in":120,"player":{"name":"Bima"}}
```

The launcher keeps IDs and confirmation tokens in memory only. It sends neither to the WebView. Error messages come from local translations keyed by known error codes. Unknown errors use a generic sign-in notice. An expired token requires a new preview. For `MULTIPLE_ACTIVE_ACCOUNTS`, keep only one account signed in on the network. For `LINK_CONFLICT` or `ACCOUNT_ALREADY_LINKED`, ask the server operator to review the existing link.

## Endpoint payload reference

### News, activity, and matches

- **`news`** — unique `id`, `category` (`event`, `maintenance`, `data`, or `announcement`). `title`, `summary`, and `body` accept localized objects such as `{"id":"Piala","en":"Cup"}`. `at`, `expires`, and `priority` are optional for the launcher. Only return published articles. Maintenance articles do not override connection status.
- **`status`** — single element in `items`. `state` is `online`, `maintenance`, or `offline`. `checkedAt` is the snapshot timestamp. `onlinePlayers` and `divisionsPlayers` count unique players. Active room and live match totals are derived from `lobbies` and `live`.
- **`lobbies`** — one item per active room. Required fields: `name`, `mode`, `players`, `capacity`, and `locked` (integers and boolean). Never send room passwords. The launcher summarizes the first five lobbies.
- **`live`** — one item per active match (`id`, `mode`, `home`, `away`). `score` is a `[homeGoals, awayGoals]` pair; `minute` is optional. Omit `score` if unknown rather than sending `[0,0]`. Move finished matches to `results`.
- **`results`** — adds `playedAt` and `status` (`final` or `interrupted`). Optional `penalties` (e.g., `[4,3]`) are separate from regular match score. Sort newest first.
- **`competitions`** — `id`, `name`, `startsAt`, and `status` (`upcoming`, `open`, `in_progress`, or `completed`). Optional localized `phase`, `nextMatch`, `qualifiers`, `playoffs`, and `results`. Each playoff stage has `round` and `matches` (`home`, `away`, plus optional `startsAt`, `score`, `penalties`). The Follow toggle stores bookmarks locally in the launcher.

### Optional goal events for results

PES 2018 Revived Server v1.2.0 supplies goal events for recorded matches when available. The launcher reads the optional `events` array on each item in `GET /api/web/v1/results`. Version 1.2.0 exposes aggregate `scorers` and `assists` via `/api/web/v1/leaderboards`. Its public results omit per-goal `assist_name`. The [preview fixture](examples/results.json) demonstrates this optional extension, partial timelines and missing events.

```json
{
  "id": "m12",
  "home": "Garuda FC",
  "away": "Timur FC",
  "mode": "Friendly",
  "playedAt": "2026-12-21T13:45:00Z",
  "status": "final",
  "score": [1, 1],
  "penalties": [4, 3],
  "events": [
    {"type":"goal","side":"home","minute":45,"added":2,"player_name":"A. Pratama","assist_name":"R. Wijaya"},
    {"type":"goal","side":"away","minute":104,"player_name":""}
  ]
}
```

| Event field | Meaning |
|---|---|
| `type` | Only `"goal"` contributes to the timeline. Exclude shootout kicks from goal events. Send the shootout totals in the result's separate `penalties` array. |
| `side` | `"home"` or `"away"`, identifying the scoring team. |
| `minute` | Nonnegative integer match minute, including extra time beyond 90. |
| `added` | Optional nonnegative integer for stoppage time. Minute 45 with 2 added minutes displays as `45+2′` and sorts before minute 46. Omit or use zero for ordinary minutes. |
| `player_name` | Optional plain text. A missing, blank or empty name displays the localized word for “Goal”. |
| `assist_name` | Optional plain text naming the player who assisted this goal. The launcher shows it below the scorer. Omit it when no assist is known. Null, blank and non-string values leave the assist line hidden. |

An assist belongs to its goal and never adds a separate timeline entry or changes the score. Only supply a name when the assist is linked to that specific goal. Aggregate leaderboard totals cannot establish this link.

The UI opens details only for results with at least one valid goal. Missing, empty or unusable events leave a plain result row. Goals are ordered by minute, then added time, preserving feed order for ties. The recorded `score` remains authoritative. If either team's goal count differs from its score, a small “Goal details are incomplete” notice appears. Shootout totals never count toward this comparison. The launcher never generates missing events.

### Rankings

Account rows in `rankings` and the `active`, `goals` and `defence` metrics in `leaderboards` may include `avatarUrl`, for example `/api/web/v1/assets/avatar/0123456789abcdef0123456789abcdef.gif`. The launcher requests only the validated asset path through its internal image handler, using `community` or falling back to `webApi` when community feeds are disabled. The extension must be `.png`, `.jpg` or `.gif` and match the file signature. Missing or unreadable images leave the account initial visible. GIFs show their first frame until hovered or focused and remain still when reduced motion is enabled. Club crests and footballer portraits retain their separate 512 KiB PNG limit.

**`rankings`** uses `rank`, `player`, `division` (1–12), `points`, and `rating`. The launcher displays rows in server-provided rank order; use a deterministic tie-breaker.

**`leaderboards`** uses `metric`, `name`, `detail`, and `value` (plus optional `teamId` / `playerId` for club crests and player portraits). Return all categories in a single array; the launcher displays the top six per category.

| `metric` | `name` | `value` and ordering |
|---|---|---|
| `active` | Username | Completed matches played, highest first |
| `goals` | Username | Goals scored, highest first |
| `defence` | Username | Average goals conceded per match, lowest first (recommended minimum 5 matches) |
| `teams` | Club name | Times selected, highest first |
| `scorers` | Footballer | Goals scored, highest first |
| `assists` | Footballer | Assists, highest first |

**`myclub/pvp` and `myclub/vscom`** share the same schema, but data must be strictly separated on the backend. Return one row per entity and metric, sorted highest value first with deterministic tie-breaking.

| `metric` | `name` | `detail` | `value` |
|---|---|---|---|
| `teamGoals` | Club name | Manager | Team goals from final results |
| `scorers` | Footballer name | Owner club | Goals scored for that club |
| `assists` | Footballer name | Owner club | Assists recorded for that club |
| `wins` | Manager name | Club | Total wins |

**Aggregation guidance.** Deduplicate recorded final matches by match ID and separate modes before aggregating. Key footballer stats by owner identity and squad player ID rather than display name alone. Store team goals from final results directly so selling players does not distort totals. Exclude penalty shootouts from regular goal totals and exclude interrupted matches until ratified. If a category cannot be verified for a mode, omit it rather than copying VS COM numbers into PvP.

## Windows application updates

### `GET /api/web/v1/launcher`

The launcher requests `<webApi>/launcher` (or `launcherVersion` if explicitly overridden in `Revived.json`). Responses MUST be wrapped in the `/api/web/v1/*` envelope: `{"ok": true, "release": { ... }, "patch_catalog": { ... }}`. Serve plain public JSON with no tokens, account data, or cookies.

**Testing v1.3.0 locally:** serve [examples/launcher_version.json](examples/launcher_version.json) or run the bundled Node.js preview server at the bottom of this guide. In production, configure public HTTPS URLs for both `webApi` and `release.download_url`.

| Field inside `release` | Contract |
|---|---|
| `minimum_version` | Version string such as `1.3.0`. Clients below this version must update before playing online. |
| `latest_version` | Highest offered version (must be `>= minimum_version`). Numeric comparison accepts 3 or 4 components. |
| `download_url` | Direct EXE URL (HTTPS, or loopback HTTP for testing), no auth or redirects. |
| `size` | Exact EXE byte length (`4096` to `268435456`). |
| `sha256` | 64-character lowercase hex SHA-256 digest of the final EXE. |
| `signature` | Base64 RSA signature of the EXE bytes generated by the publishing script. |
| `changelog` | Optional array of up to 50 strings (max 500 chars each). The first six entries appear in the update dialog. |

Always publish complete metadata. Whenever `latest_version` exceeds the client version, `download_url`, `size`, `sha256`, and `signature` are mandatory. Serve HTTP 200, UTF-8, and `Cache-Control: no-store`. Timeout is 5 seconds. If the server returns `503 LAUNCHER_META_UNAVAILABLE` or is offline, the launcher applies a cached policy `< 24 hours` old if available; otherwise online Play stays blocked (showing **Check again** and **Play Offline**).

| Condition | Launcher behavior |
|---|---|
| Client version `< minimum_version` | **Update Launcher** takes precedence over CPK updates. Play Offline remains available. |
| Client meets minimum and a newer version exists | **Play** follows normal game/patch checks; optional update is offered in **Settings**. |
| Client is `>= latest_version` | No downgrade is offered. |
| API fails and cached policy for this URL is `< 24 hours` old | Applies the last valid policy; Settings notes cached data is active. |
| No cached policy or cache is `>= 24 hours` old | Shows Check again and Play Offline; online Play waits for a valid response. |

The launcher checks on startup, roughly every 30 seconds while active, before online Play, and before downloading a new EXE. Valid policies are cached per URL under `%LOCALAPPDATA%\Revived\Connect\version-*.json`. Failed checks and restarts do not extend cache age.

### Publishing a new EXE release

1. Build on the publisher's Windows account. Bump assembly version, file version, UI labels, output path, and tests. Build and verify the x64 release named `Revived.Connect.exe`. If you apply Windows Authenticode signing, sign the EXE before generating release metadata.
2. In PowerShell 7, run from the repository root (adjusting path, URL, and minimum version as needed):

```powershell
$release = ./Client/Publish.ps1 -Exe ./Release/1.3.0/Revived.Connect.exe -Minimum 1.3.0 -Url 'https://cdn.example.org/releases/1.3.0/Revived.Connect.exe' -Notes @('Launcher update','Download fixes') | ConvertFrom-Json
@{ ok = $true; release = $release } | ConvertTo-Json -Depth 5 | Set-Content -Encoding utf8 ./launcher_version.json
```

3. The script computes byte size, SHA-256, file version, and an RSA-3072 PKCS#1 v1.5 SHA-256 signature over the EXE bytes. The [public key](Publisher.xml) is embedded in the launcher. The private key is protected with Windows DPAPI for the publisher account at `%LOCALAPPDATA%\Revived\Publisher\connect-signing.dpapi`. Never commit or share the private key, and do not rotate the keypair for updates targeting already-distributed clients.
4. Upload the final EXE and publish the generated JSON at your version endpoint. Verify that the served file size and SHA-256 match the script output. See [.NET RSA.VerifyData](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.rsa.verifydata?view=netframework-4.8) and [ProtectedData](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.protecteddata?view=windowsdesktop-9.0). Always serve the version policy over HTTPS since the EXE signature only covers the binary bytes, not the URL, changelog, or `minimum_version`.
5. Validate the release as an optional update on a test machine before raising `minimum_version`.

When a player confirms an update, the client verifies SHA-256, RSA signature, assembly name, file version, and assembly version. A helper process waits for the running launcher to exit, creates a `Revived.Update-*.bak` backup, swaps the binary, and launches the new version. If startup confirmation fails, the helper attempts to roll back. Updates never overwrite `Revived.json` or the game folder.

## Resumable CPK downloads

Add `mirrors` to any manifest entry to supply fallback locations. See [examples/patch_manifest.json](examples/patch_manifest.json) for an example with an external host (`cdn.example.org`). Allowlist every external HTTPS host in `externalHosts` inside `Revived.json`. All mirrors must serve byte-identical files matching the same digest.

- The launcher tries the primary `url` first, then each mirror in order (up to three rounds with backoff). Active transfers resume automatically after restart; paused items remain paused; Cancel prompts before deleting partial files.
- Partial files are keyed by digest and size under `Packages`. Changing the URL alone preserves progress; distinct releases are never merged. Always use SHA-256 for resumable downloads (MD5 is supported only for legacy single-origin full downloads).
- When resuming a 12,345,678-byte file from byte 9,000,000, the client sends `Range: bytes=9000000-`. Compatible servers reply with:

```http
HTTP/1.1 206 Partial Content
Content-Type: application/octet-stream
Content-Range: bytes 9000000-12345677/12345678
Content-Length: 3345678
Accept-Ranges: bytes
```

See [RFC 9110 Section 14](https://www.rfc-editor.org/rfc/rfc9110.html#section-14) for range request semantics.

If a source responds with full HTTP 200 to a range request, the launcher tries mirrors first before restarting from byte 0. HTTP 416 triggers local file verification and fallback. Invalid ranges or mismatched digests are rejected. Disable HTTP compression and redirects for binary patch files.

Test range support with `curl.exe`:

```powershell
curl.exe -sS -D - -o NUL -H "Range: bytes=9000000-" "http://127.0.0.1:8080/dlc/revived_clubs.cpk"
```

### Verify & Repair

Players open **Downloads → Verify & Repair** to compare installed CPKs against the launcher's package manifest record (including same-size modified files). Selecting missing or altered items and clicking Repair restores only the chosen managed packages without touching valid files or user mods. External manual edits to `DpFileList.bin` halt the operation for safety.

Recovery uses a matching local cache copy or redownloads the exact recorded version from the catalog. If an older version has been removed from the catalog and is no longer cached, its repair button is disabled — the launcher never silently substitutes a newer release. No dedicated repair endpoint is required.

## Patch Manager

Client 1.3 reads **one public catalog** using HTTP GET only. Storage, administration, and publishing remain on your backend.

### Catalog contract

`GET /dlc/patch_manifest.json` returns HTTP 200 with UTF-8 JSON containing `format: 1` and a `files` array. An empty valid catalog is `{"format":1,"files":[]}`. Do not wrap it in `items`. Use `Cache-Control: no-store` on the manifest and serve binaries with HTTP 200 / 206 without redirects or HTTP compression.

| Field in `files[]` | Type and meaning |
|---|---|
| `name` | Required string. Permanent package ID and filename in the game folder (case-insensitive). Renaming creates a distinct package. |
| `title` | Up to 100 characters. Defaults to `name`. |
| `category` | Up to 48 characters. Automatically added to category filters. Defaults to `CPK`. |
| `description` | Up to 500 characters. Two lines in the list; full text in details. |
| `changelog` | Up to 3,000 characters. Plain text with `\n` line breaks (no HTML). |
| `version` | Up to 40 characters (e.g. `"2.1"`). Display label only, not compared semantically. |
| `url` | Relative to the manifest or an allowlisted HTTPS URL (max 2,048 chars). Defaults to `name` in the manifest directory. |
| `size` | Required integer in bytes (`4` to `34,359,738,368`). Must match the file exactly. |
| `sha256` | 64-character hex SHA-256 of the file. Required for CDNs and recommended for all releases. |
| `mirrors` | Optional array of up to 8 URLs (requires `sha256` and follows the same host rules as `url`). |
| `required` | Boolean, default `false`. Marks the package and its transitive dependencies as mandatory for online Play. |
| `requires` | Array of up to 63 prerequisite CPK names present in the catalog. Cycles or missing names invalidate the catalog. |
| `order` | Integer `0`–`99999` (default `0`). Lower numbers load earlier; prerequisites always come first. |
| `dp_ver`, `exe_ver` | Integers (default `0`, ranges `0`–`400` and `0`–`10502`). Checked during install and update. |

### Update button on Home

Set `"required": true` on entries required for online play. The launcher computes per-PC deltas locally from the catalog and install records.

- Once the game folder is set, **Update** replaces **Play** whenever any required package or transitive prerequisite is missing or outdated. Optional packages never block Play.
- The catalog refreshes on startup, every ~30 seconds while visible, on window restore, when opening Downloads, on manual refresh, before required Updates, and before online Play.
- One confirmation runs the sequential queue from Home. Progress displays package index, bytes received (`B`/`KiB`/`MiB`), total size, and percentage for the active file, followed by verification and installation. Cached packages skip straight to verification/install.
- **Pause** saves progress; **Cancel** removes unfinished partial files after confirmation while keeping already-installed packages intact.
- Once all required packages are installed, **Play** returns when HOSTS and the server are ready. Offline mode does not require patches.

### Publishing patch updates

1. Keep the original `name` (e.g., `revived_clubs.cpk`). Upload the new binary first (you may use a versioned URL like `releases/2.1/clubs.cpk`) and leave the previous URL available during transition.
2. Recompute byte size and SHA-256 for the new CPK and publish the updated manifest atomically with updated `version`, `url`, `size`, `sha256`, and `changelog`.
3. Changes to digest, size, `order`, `requires`, `dp_ver`, or `exe_ver` trigger **Update**. Changing only `title`, `version`, `description`, `category`, `required`, `changelog`, `url`, or `mirrors` does not trigger a redownload.
4. Players close the game, click **Update**, and confirm. The launcher reuses matching cache entries or downloads the new file, verifies digests, backs up previous files, and updates `DpFileList.bin`. Manually edited or unmanaged files are never overwritten.
5. To retire a package, remove its entry and any `requires` references from the catalog. Existing installs remain on players' PCs for manual uninstall; the launcher never deletes CPKs via remote command.

**Catalog outages.** With `requireCatalogForOnline: false`, Play uses the last valid catalog from the current session (or skips catalog checks if none was fetched yet). Set `requireCatalogForOnline: true` in production configs if a live catalog must always be verified before Play. **Play Offline** always remains available. Enforce critical competition rules server-side as well, since launcher checks execute on the client.

### Preparing files

[examples/patch_manifest.json](examples/patch_manifest.json) is a template only — replace placeholder sizes, URLs, and digests before publishing.

1. Place distributable CPKs in your server's `dlc/` directory (max 128 catalog entries, max 64 active/saved game slots).
2. Generate `patch_manifest.json` (`format: 1`, `files: [...]`). The Revived server includes `tools/install_patch.py make-manifest`, and the launcher also accepts custom SHA-256 manifests.
3. Compute exact size and SHA-256 locally in PowerShell:

```powershell
Get-Item .\revived_clubs.cpk | Select-Object Name,Length
Get-FileHash .\revived_clubs.cpk -Algorithm SHA256
```

4. Filenames may be up to 35 ASCII characters including `.cpk` (letters, digits, `_`, `-`). Prefixes `dt80_` and `LIVE<digits>` are reserved. For DP 4.00 and EXE 1.05.00 use `dp_ver: 400` and `exe_ver: 10500`.
5. Without `url`, files resolve relative to the manifest location. For external CDNs, supply a direct HTTPS CPK URL, SHA-256 digest, and add the exact hostname to `externalHosts` in `Revived.json` (e.g., `["cdn.example.org"]`). Login pages, redirects, ZIP, RAR, and EXE archives are rejected.
6. Verify GET responses for both the manifest and a sample CPK binary. Do not rename `LiveUpdate` into an add-on package.

The launcher caches downloads in `%LOCALAPPDATA%\Revived\Connect\Packages`, updates the 3080-byte `download\DpFileList.bin`, stores per-operation backups in `download\.revived-backups`, and tracks managed installs in `download\.revived-packages.json` (do not delete this file while packages are installed).

## Previewing sample data without modifying the game server

From the repository root with Node.js installed, start the loopback preview server (no `npm install` needed):

```powershell
node .\Docs\preview-server.cjs
```

In a separate launcher folder, start with a copy of [the default configuration](../Client/Revived.json). Replace the following fields in `Revived.json` and keep the remaining fields intact.

```json
{
  "server": "127.0.0.1",
  "httpPort": 18418,
  "webApi": "http://127.0.0.1:18418/api/web/v1",
  "news": "http://127.0.0.1:18418/api/web/v1/changelog",
  "launcherVersion": "http://127.0.0.1:18418/api/web/v1/launcher",
  "community": "http://127.0.0.1:18418/api/web/v1"
}
```

Launch the EXE from that copy and inspect Activity and Rankings (e.g., C. Ronaldo at Garuda FC shows 24 PvP goals vs. 32 VS COM goals as sample fixtures). The preview server simulates version metadata, news/changelog, and community feeds only; it does not run Gate, STUN, patches, or the game server. Press `Ctrl+C` to stop it.

## Quick checks

```powershell
Invoke-RestMethod http://127.0.0.1:8080/health
Invoke-RestMethod http://127.0.0.1:8080/api/web/v1/launcher
Invoke-RestMethod http://127.0.0.1:8080/api/web/v1/status
Invoke-RestMethod http://127.0.0.1:8080/api/web/v1/changelog
Invoke-RestMethod http://127.0.0.1:8080/api/web/v1/rankings
Invoke-RestMethod http://127.0.0.1:8080/api/web/v1/results
Invoke-RestMethod http://127.0.0.1:8080/api/web/v1/lobbies
```

**Common troubleshooting.** If HTTP is healthy but Gate is down, check TCP port 10000. If news loads but community tables stay unavailable, verify the `community` URL and public read permissions. If `/api/*` returns 401, expose a dedicated public endpoint instead of embedding admin tokens in the EXE or `Revived.json`. If the catalog fails, verify path, JSON syntax, format version, checksums, and `externalHosts`.

# Revived Connect v1.3.0 Verification

Verification was performed on Windows x64. All scenarios below passed against local test servers or fixture files without touching production matches, a live game installation, or the system HOSTS file.

| Check | Evidence |
|---|---|
| Interrupted download | Test aborted response at 75%, requested remaining byte range from a mirror, and compared output against the original payload. Verified full HTTP 200, 206 Partial Content, 416 Range Not Satisfiable, and invalid `Content-Range` handling. |
| Pause and restart | Executed three launcher runs with isolated profiles and a 4 MiB test CPK. Final run requested byte offsets `0`, `589824`, and `2031616`. Paused state survived restarts; active transfers resumed automatically; final SHA-256 matched. Exact byte boundaries vary per run. |
| Verify & Repair | Tested one missing CPK and one same-size modified CPK. Repairing a single selection left the other untouched. Restoring both saved backups and kept `DpFileList.bin` consistent. |
| Mod compatibility | Install and uninstall tested against a local `DpFileList.bin` fixture containing 12 existing entries; restored file matched byte-for-byte. Simulated metadata write failures rolled back cleanly. |
| Version policy | Verified numeric comparison, invalid minimum handling, API outage fallback, 23h 59m cache validity, exact 24h cache expiration, and per-URL cache isolation. |
| EXE self-update | Verified valid signature acceptance, mismatched publisher rejection, downgrade rejection, locked target handling, and rollback on failed startup confirmation. Separate-process tests ran the real updater helper with two test EXEs and ephemeral keys. |
| UI | Automated WebView2 suite checked Home, Patch Manager, Rankings, and other views across all six locales, including Update Launcher, expired version, pause, progress, and repair states using mock data. |
| Services | Verified local HTTP health, Gate TCP, STUN UDP, all 10 feeds, empty collections, and fixture HOSTS conflict detection, reinstall, and 8-domain restoration. |
| Release artifacts | Matched EXE size, detached RSA signature, and SHA-256 against published metadata. Confirmed no private key was packaged. |

## Re-running verification

Extract the source tree and run from the repository root with PowerShell (5.1 or 7), Visual Studio Build Tools (Roslyn), Node.js, and WebView2 Runtime. UI tests require an interactive Windows desktop session.

```powershell
./build.ps1 -Test
./Tests/Views.ps1
./Tests/Resume.ps1
./Tests/UpdateFlow.ps1
```

To test against your own `DpFileList.bin` copy, set the `R18_LIST_FIXTURE` environment variable before running the tests. The suite copies the file into a temporary directory and never modifies the original. Use a copy containing Data Pack 4.00 with at least one free slot, and keep PES 2018 closed during tests.

## Verification boundaries

Production servers, CDN certificates, and public CPK collections are managed separately. Validate connectivity against live endpoints and a distributable test package before public release. Rollback tests simulate startup failure; pause tests use an automated client profile; UI tests run the built distribution EXE. Sudden power loss during file replacement is not simulated.

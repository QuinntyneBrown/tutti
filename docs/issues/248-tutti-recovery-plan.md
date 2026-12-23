# 248 — Tutti recovery plan

**Status:** Completed · **Type:** Operations · **Journey:** Node installation and job delivery

## Goal

Restore reliable delivery from the Mac, M5 and the Windows laptop.

## Requirements

- [L2-058](../specs/L2.md) — Local deployment and version checks.
- L2-025 AC5–6 — lease protection during temporary interruptions.
- L2-030 AC9 and L2-113 AC7 — implementation publication.

## Design

Use the existing installers and verify each running service independently.

## Definition of done

- [x] 1. Fix Mac deployment failures and install matching versions everywhere.
- [x] 2. Prevent active jobs from expiring during temporary network interruptions.
- [x] 3. Verify Git authentication and push permissions on every computer.
- [x] 4. Require verified GitHub commits before marking implementation jobs successful.
- [x] 5. Complete one real issue per computer and independently verify each push.

## Notes

For step one, keep the existing Baton HTTPS gateway on the Mac.
Run `scripts/deploy-local --force --no-https` from the selected clean checkout.
Wait for active jobs to finish before restarting each worker.
Compare the Mac health response and both fresh peer versions.
Record the shared version and source commit before closing step one.

For steps three and five, use each worker’s installed Git CLI.
Record the job, computer, issue and commit verified on Tutti’s main branch.

## Recovery evidence on 2026-12-22

- J16 and L2-058 AC11 cover [Mac deployment recovery](../detailed-designs/service/macos/README.md#recovery-after-an-interrupted-upgrade). No UI change. With the worker idle, a clean install of `c942942` using `--force --no-https` returned version 0.1.159 through Baton. The stale directory lock was empty. A new regression test reproduced recording a deployment against the wrong version and now passes. Set `git config --local tutti.externalGateway true` in checkouts sharing a gateway.
- Mac worker Quinntynes-MacBook-Pro, job `65975b7f-c3a3-4be4-a8b5-8153774bb5b4`, issue 233. Independently fetched and confirmed `4cbb533c2d66cc52cfe997d02e8bb5fcf0212064` on `origin/main`.
- Step 2 follows [246](246-protect-interrupted-work.md) and J14. Lease tests cover isolated observers, delayed heartbeats with fresh announcements, and recovery when a worker actually disappears. A worker silent on both channels for more than 20 seconds remains eligible for recovery.
- Step 4 follows J08 and the [publication design](../detailed-designs/agents/agent-profiles/README.md#verification-before-success). No UI change. Five worker cases failed before the fix. All 120 focused worker, workflow and lease tests passed afterwards. The seven real Git workspace tests include a stale tracking ref, an unpublished local commit, a changed origin URL and a later push on the same branch.
- LAPTOP-C0RT0N4M completed Git identity, fetch and dry-run checks for job `884d5f78-d8a1-4c85-85e2-2a3e379bfb9d` (087). A dry run alone does not establish a published issue.
- Step 3 verified Git permissions on all three computers. The Mac pushed `4cbb533`. M5 job `3263067a-ec66-45ad-a0a3-bb382897f5ef` and LAPTOP-C0RT0N4M job `8dce52bc-4ed1-4991-a21a-3e0dd8cb8ca4` each passed a dry-run push to `main`.

## Reproduce the Windows test run

LAPTOP-C0RT0N4M job `88dd64ec-af87-4a07-bdf6-91fe889f491b` (248) verified Git identity, fetch and a dry-run push to `main` with Git for Windows `2.34.1.windows.1`.

Use a clean `main` checkout in a fresh, non-elevated PowerShell 7. Use the installed Git for Windows, Node.js 24, npm 11, .NET SDK with the .NET 10 runtime, and Python 3.12. Keep tools, test files and the hook’s Issues Viewer copy in an ignored checkout directory. These settings last only for this process.

1. Create `.cache\248\tools`. If jq is missing, download `jq-windows-amd64.exe` and `sha256sum.txt` from [jq 1.8.2](https://github.com/jqlang/jq/releases/tag/jq-1.8.2). Check `Get-FileHash -Algorithm SHA256` against the matching release entry, `a6fc67fedaf9128a3309a1e2ebb8b986aeccf70122ee46d2cb4849e423f0c627`. Only on a match place it at `.cache\248\tools\jq.exe`.
2. For MSYS2 curl, download [msys2-base-x86_64-20261216.tar.zst](https://repo.msys2.org/distrib/x86_64/msys2-base-x86_64-20261216.tar.zst) into `.cache\248`. Verify its [release](https://github.com/msys2/msys2-installer/releases/tag/2026-12-16) SHA-256 `141780c768fa7eaa8c31a50edd48cbcf3190380248423379694d7c0a445dba43`. Extract curl and its DLLs as below. Git Bash and curl must share Git’s `msys-2.0.dll` so curl can read headers from `/dev/fd` in the client examples.
3. Put Git Bash before WSL and the MSYS curl before Windows curl. Run the following from the repository root.

```powershell
$env:TUTTI_NO_DEPLOY = '1'
git config --local core.hooksPath .githooks
$w = Join-Path $PWD '.cache\248'
& "$env:SystemRoot\System32\tar.exe" -xf "$w\msys2-base-x86_64-20261216.tar.zst" -C $w --exclude 'msys64/usr/bin/msys-2.0.dll' 'msys64/usr/bin/curl.exe' 'msys64/usr/bin/*.dll'
$env:MSYS = 'winsymlinks:lnk'
$env:PATH = "$env:ProgramFiles\Git\usr\bin;$env:ProgramFiles\Git\bin;$w\tools;$w\msys64\usr\bin;$env:LOCALAPPDATA\Programs\Python\Python312;$env:PATH"
$env:TEMP = $env:TMP = (New-Item -ItemType Directory -Force "$w\tmp").FullName
$env:TUTTI_ISSUES_SITE_DIR = bash -c 'cygpath -u "$1"' _ "$w\site"
bash -c 'type bash curl jq python && curl --version && jq --version && python --version'
Push-Location frontend
try { npm.cmd ci } finally { Pop-Location }
```

Stop if setup failed or curl does not report `MSYS`. Before running `npm test` from the root, check that `tests/windows-firewall.test.mjs` and `tests/windows-logon-task.test.mjs` set `TUTTI_APP_DIR` to each fixture’s temporary app for `-Uninstall` and stub tray shutdown. Passing `-App` on install alone leaves the live gateway exposed during uninstall. See [208](208-windows-test-isolation.md). Run the full suite, allow the backend tests to finish and remove the temporary tools afterwards.

## Upgrade the Windows worker when idle

1. Select the same clean source SHA and `VERSION` as the Mac and M5. Pause **Accept jobs** in Settings. In the owner session, get the Windows `nodeId` from `GET /api/node`. Wait for `GET /api/jobs?status=running&node=<nodeId>` to report `total` zero, including completion of the recovery job. On the Mac confirm a fresh Windows entry in `GET /api/peers` with `accepting` false and no `runningJobs`. Defer the restart if busy or stale.
2. In a fresh PowerShell as the signed-in user, run [`.\installer\windows\install.ps1`](../../installer/windows/install.ps1) from that checkout with the existing hostname, port and HTTPS settings. It stops the tray, node and gateway before rebuilding and starting the **Tutti Node** logon task. The Mac’s Baton exception applies only on the Mac.
3. Check `/api/health` locally on Windows over loopback (default `http://localhost:7700`) and its configured HTTPS gateway, and through Baton on the Mac. Require HTTP 200, `status` healthy and `version` matching `VERSION`. On the Mac check both Windows and M5 are online in `/api/peers` with advancing `lastSeen` values under seven seconds old and `tutti:<VERSION>` in `capabilities`. Record the shared SHA and version and restore the previous acceptance setting after verification. The following record captures the deployment and peer checks.

## Verification on 22 December 2026

At 19:07 EST, Baton returned healthy storage, mesh and agents on the Mac with two online peers. The installed Mac deployment marker identified `053aef1d8a30d8cd2c7cb79702f95d307bf62d28` (0.1.173). Both idle Windows peers advertised `tutti:0.1.173` with advancing timestamps at 19:07:01 and 19:08:24. This version maps to that single commit on main. Windows evidence comes from peer announcements. The laptop later stopped announcing at 19:12:40. The subsequent test tooling and documentation changes required no service restart.

Each worker published through its installed Git client. A separate fetch on the Mac verified that all three commits are ancestors of or equal to GitHub main at `233a7c2`.

| Worker | Issue | Job | Verified commit |
| --- | --- | --- | --- |
| Quinntynes-MacBook-Pro | 233 | `65975b7f-c3a3-4be4-a8b5-8153774bb5b4` | `4cbb533c2d66cc52cfe997d02e8bb5fcf0212064` |
| LAPTOP-C0RT0N4M | 248 | `88dd64ec-af87-4a07-bdf6-91fe889f491b` | `7c3c27d348be33e208a96f312b404662d3624278` |
| M5 | [253](253-test-runtime-and-count.md) | `c435256a-5621-4442-9eb1-13927bbd86c5` | `233a7c2686e498094f770a80816ec798f4bfa550` |

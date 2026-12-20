# 092 — Windows Firewall hides the other computers

**Status:** Completed · **Type:** Slice · **Journey:** J16 · **Effort:** 0.5 day

## Goal

After installing Tutti on Windows, the other computers on the network show up in the UI. The installer opens the mesh ports in Windows Firewall, asking once for administrator approval if it isn't already elevated.

## Bug

On the Windows install at `https://tutti.local` (088), another computer running Tutti was on the same Wi-Fi, but `/jobs` kept showing "looking for peers…". `GET /api/health` answered `mesh.mode: connected` on `Wi-Fi (10.0.0.73)` with `onlinePeers: 0`, and the node was listening on UDP 47700 and 47701.

The Wi-Fi network's profile was **Public**, and there was no firewall rule for Tutti. On a Public network Windows drops incoming traffic that no rule allows, so the node sent its announcements but never got the other computer's. Windows usually asks "Allow access?" the first time a program listens, but it never asked here: the node runs from a scheduled task, in session 0 at boot, where no prompt can appear. `installer/windows/install.ps1` never added a rule.

## Requirements

- [L2-031](../specs/L2.md) — Run in the user's session (new AC4: the Windows installer opens the mesh ports)

## Design

- [Detailed design](../detailed-designs/service/windows/README.md) — `Install-TuttiFirewallRule`, `Uninstall-TuttiFirewallRule`

## Fix

- `install.ps1` adds the inbound rule `Tutti mesh` after the task: UDP on the mesh ports (47700 and 47701, or `Tutti__Mesh__MulticastPort` and `Tutti__Mesh__UnicastPort`), only for `Tutti.Node.exe`, only from the local subnet, on every profile. It replaces a rule already there.
- Run as administrator, it adds the rule directly. Otherwise it starts an elevated PowerShell for just that command, so Windows asks once for approval. If the user says no, the install still finishes and prints the command to run as administrator.
- `install.ps1 -Uninstall` removes the rule the same way.

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated — L2-031 AC4
- [x] 2. Journeys updated at start — J16 to 16.5 days, 97%, then 100% when done
- [x] 3. Magic Patterns design confirmed (UI) — N/A, no UI change
- [x] 4. HTML mocks match the design (UI) — N/A, no UI change
- [x] 5. Design system updated (UI) — N/A, no UI change
- [x] 6. Detailed design written — service/windows README and the "Open the mesh ports" sequence diagram
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green — `tests/windows-firewall.test.mjs`: all 7 failed because the functions didn't exist, then passed, with the existing installer tests. The full `npm test` run before the push reported one suite failing, not yet identified; pushed at the user's request while it is checked
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

- 2026-12-20: found on the local Windows install. The network profile was Public, and `Get-NetFirewallApplicationFilter` listed no rule for any Tutti program.
- 2026-12-20: on the local install, `Install-TuttiFirewallRule` asked for approval once; the user approved and the rule `Tutti mesh` (Inbound, Allow, Any) was added. Seconds later `GET /api/health` showed `mesh.status: healthy` and `onlinePeers: 1`.
- The other computer needs the rule too: if it runs Windows, rerun its installer or run the printed command. On a Mac with the firewall on, allow incoming connections for `Tutti.Node`.

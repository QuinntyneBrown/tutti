# 401 — Remove the local bot and clear Tutti history

**Status:** Open · **Type:** Slice · **Journey:** n/a · **Effort:** 0.1 day · **OS:** win32

## Goal

Uninstall Tutti Bot while keeping Tutti available with empty Jobs and Activity panels.

## Requirements

Preserve the standalone bot data folder and project files.

## Design

Use the existing Clear job history action. The Activity panel reads the same job list.

## Definition of done

Steps 1–7 of the [definition of done](../definition-of-done.md) are N/A for local maintenance without software changes.

- [x] Stop the host and gateway and remove the bot installation, shortcut and scheduled watchers.
- [x] Verify that Tutti responds and returns zero jobs.
- [ ] Verify removal of the bot-specific trusted certificate and hosts entry.
- [ ] 8. Close the issue and push to main.

## Notes

Windows prompts for confirmation when removing the trusted root and editing the system hosts file.

# Tutti issues

Tutti tracks implementation work as numbered Markdown files in this folder. The
Issues Viewer (`tools/issues-viewer/`) indexes them, computes slice completion,
and renders each issue with the design documents it links to.

## Browsing the issues

| Mode | Command | URL |
| --- | --- | --- |
| Standalone | `npm run issues` | `http://127.0.0.1:4321` |
| Permanent host (macOS) | `./scripts/deploy` | `https://issues.<hostname>` |
| Local folder | open `tools/issues-viewer/index.html` from disk | `file://…` |

See [hosting on macOS](../hosting-macos.md) for the permanent host.

## File conventions

- **File name** — `NNN-short-slug.md`, numbered from `001` without gaps. The
  number is the issue's identity; never reuse one.
- **Title** — the first `# ` heading, written `# NNN — Title`.
- **Meta line** — the first line that contains `**Status:**`, fields separated
  by `·`:

  ```markdown
  **Status:** Open · **Type:** Slice · **Journey:** J01 · **Effort:** 2 days
  ```

  | Field | Values | Effect in the viewer |
  | --- | --- | --- |
  | `Status` | `Open`, `Completed` (also `Done`, `Closed`) | status filter and slice completion |
  | `Type` | `Slice`, `Epic` | an epic tracks other issues; it is excluded from slice metrics and hidden by **Hide epics** |
  | `Journey` | a code from [journeys](../journeys.md), or `n/a` | journey badge |
  | `Effort` | a number of days | effort totals |

- **Checklist** — `- [ ]` and `- [x]` items are counted per issue.
- **Links** — link specs and designs with relative paths, for example
  `[L2-002](../specs/L2.md#l2-002-serve-the-issues-viewer-as-a-loopback-virtual-host)`.
  The viewer opens any `.md` file inside `docs/` in place.

`README.md` is shown as an overview. `TEMPLATE.md` is never listed; copy it to
start a new issue.

## Index

| # | Issue | Status |
| --- | --- | --- |
| 001 | [Issues Viewer](001-issues-viewer.md) | Completed |
| 002 | [Verify the permanent issues host on macOS](002-verify-issues-host-on-macos.md) | Open |

# Tutti

## Issue tracking

Implementation work is tracked as numbered Markdown issues in
[`docs/issues/`](docs/issues/README.md), traced to the requirements in
[`docs/specs/`](docs/specs/) and the designs in
[`docs/detailed-designs/`](docs/detailed-designs/).

```bash
npm ci --prefix src/Tutti.Web   # once, for the Angular tests
npm test            # every suite: tooling, .NET (dotnet test) and Angular (ng test)
node scripts/test.mjs dotnet    # one suite, filtered by name
npm run issues      # Issues Viewer on http://127.0.0.1:4321
./scripts/deploy    # permanent macOS host at https://issues.<hostname>
```

See the [Issues Viewer design](docs/detailed-designs/developer-tooling/issues-viewer/README.md)
and [hosting on macOS](docs/hosting-macos.md).

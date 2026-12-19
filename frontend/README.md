# frontend

The Angular workspace for the UI that each Tutti node serves. See the
[solution layout design](../docs/detailed-designs/node-host/solution-layout/README.md).

| Project | Type | Path | Purpose |
| --- | --- | --- | --- |
| `tutti-web` | application | `projects/tutti-web` | The UI the node serves; builds into `backend/src/Tutti.Node/wwwroot` |
| `components` | library | `projects/components` | Shared components, imported as `@tutti/components` |

```bash
npm ci                      # install
npm start                   # dev server for tutti-web on http://localhost:4200
npm test                    # unit tests for both projects
npm run build               # build tutti-web into ../backend/src/Tutti.Node/wwwroot
npm run build:components    # package the library into dist/components
```

Add a component to the library with
`npx ng generate component <name> --project components`, then export it from
`projects/components/src/public-api.ts`.

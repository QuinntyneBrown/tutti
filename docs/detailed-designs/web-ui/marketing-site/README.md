# Marketing site

Issue [093](../../../issues/093-marketing-site.md). A public, static marketing page for Tutti. It is not part of the node's UI and has no requirements in L1/L2.

## Source of truth

The Magic Patterns file **Tutti Peer Network Branding**, design **Tutti Site**, screen **Landing**, decides look, layout and copy. The page is built in BEM on the shared design tokens. No Tailwind.

## Projects

| Piece | Where |
| --- | --- |
| Page | `frontend/projects/marketing` (Angular application `marketing`) |
| Parts | `@tutti/components`: `site-header`, `hero-ring`, `section-head`, `install-command`, `placeholder-tag`, `site-footer`, exported from `lib/public-marketing.ts` |
| Reused parts | lockup, mark, button, theme toggle, skip link, computers table, job list, status dot, icon |
| Design system | [Marketing parts](../../../design-system/components/marketing-parts.html) |

`marketing/src/app` holds the page composition and data only: the `App` shell, one component per section (`hero`, `how-it-works`, `product` with `app-shot`, `why`, `developers`, `get-started`), the shared layout mixins in `_page.scss`, and the copy and sample data in `content.ts`.

## Behaviour

- **Theme:** the page defaults to light, as in Magic Patterns. With no stored choice, `App` sets light through `ThemeService`; the toggle then works as in the app. The Developers section and the app picture set `data-theme="dark"` on their subtree, and the picture re-derives `--color-brand-ink`, which otherwise resolves at the root.
- **Hero ring:** computers join one at a time (1.5 s, then 1 s each), the ring closes 450 ms after the last one, and then a job hops to a random free computer every 1.8 s. Add your laptop adds up to three computers; Replay restarts. Timers live in signal effects with cleanup. Under reduced motion the finished factory shows at once and nothing moves.
- **App picture:** the real computers table and job list with sample rows, `inert` inside a `figure role="img"`.
- **Copy that is not final** (install command, version, platforms) carries a placeholder tag. Network facts are real (`239.255.77.77:47700`).

## Build and deploy

- `npm run start:marketing` serves it; `npm run build:marketing` builds it to `frontend/dist/marketing`, separate from the node's `wwwroot`. The marketing site is deployed separately from the node.
- **No ATDD:** the marketing site has no acceptance or unit tests (issue 093). `npm test` covers the shared library it uses.

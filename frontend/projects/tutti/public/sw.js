// Tutti's service worker (L2-266). It stores nothing: it only answers a page load that cannot reach the node
// with the offline page below. Everything else, and everything under /api, goes to the network untouched.
self.addEventListener('install', () => self.skipWaiting());
self.addEventListener('activate', (event) => event.waitUntil(self.clients.claim()));

self.addEventListener('fetch', (event) => {
  const { request } = event;
  if (request.method !== 'GET' || request.mode !== 'navigate') return;
  const { origin, pathname } = new URL(request.url);
  if (origin !== self.location.origin || pathname === '/api' || pathname.startsWith('/api/')) return;
  event.respondWith(load(request));
});

async function load(request) {
  try {
    const response = await fetch(request);
    // The gateway answers these while the node is restarting or stopped.
    return [502, 503, 504].includes(response.status) ? offline() : response;
  } catch {
    return offline();
  }
}

function offline() {
  const nonce = btoa(String.fromCharCode(...crypto.getRandomValues(new Uint8Array(16))));
  return new Response(page(nonce), {
    status: 503,
    headers: {
      'Content-Type': 'text/html; charset=utf-8',
      'Cache-Control': 'no-store',
      'Content-Security-Policy':
        `default-src 'none'; style-src 'nonce-${nonce}'; script-src 'nonce-${nonce}'; ` +
        "base-uri 'none'; form-action 'none'; frame-ancestors 'none'",
    },
  });
}

// The design system's offline page, with the token values it uses.
const LIGHT = '--canvas: #f6f3ee; --fg: #16151a; --muted: #625d56;';

const page = (nonce) => `<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Offline · Tutti</title>
<script nonce="${nonce}">
  try {
    const theme = localStorage.getItem('tutti-theme');
    if (theme === 'light' || theme === 'dark') document.documentElement.dataset.theme = theme;
  } catch {}
</script>
<style nonce="${nonce}">
  :root { color-scheme: dark; --canvas: #0e0d12; --fg: #f6f3ee; --muted: #aaa49b; }
  :root[data-theme="light"] { color-scheme: light; ${LIGHT} }
  @media (prefers-color-scheme: light) { :root:not([data-theme="dark"]) { color-scheme: light; ${LIGHT} } }
  *, *::before, *::after { box-sizing: border-box; }
  body { margin: 0; background: var(--canvas); color: var(--fg); font-family: Inter, ui-sans-serif, system-ui, sans-serif; }
  .offline { display: flex; min-height: 100vh; min-height: 100dvh; flex-direction: column; align-items: center; justify-content: center; gap: 1rem; padding: 3rem 1rem; text-align: center; }
  .lockup { height: 2rem; width: auto; margin-bottom: 1rem; }
  .lockup__ring { fill: none; stroke: var(--fg); stroke-width: 5; }
  .lockup__node { fill: #e8432a; stroke: var(--canvas); stroke-width: 3; }
  .lockup__letters { fill: none; stroke: var(--fg); stroke-width: 10; stroke-linecap: round; stroke-linejoin: round; }
  .lockup__dot { fill: #e8432a; }
  .offline__title { margin: 0; font-size: 1.25rem; font-weight: 600; line-height: 1.2; }
  .offline__text { max-width: 24rem; margin: 0; color: var(--muted); font-size: 0.875rem; line-height: 1.5; }
  .offline__retry { display: inline-flex; align-items: center; min-height: 2.25rem; padding: 0 0.875rem; border-radius: 0.5rem; background: #c9381f; color: #fff; font-size: 0.875rem; font-weight: 600; text-decoration: none; }
  .offline__retry:hover { background: #b3301a; }
  .offline__retry:focus-visible { outline: 2px solid #e8432a; outline-offset: 2px; }
</style>
</head>
<body>
<main class="offline">
  <svg class="lockup" viewBox="0 0 290 76" role="img" aria-label="Tutti">
    <svg x="0" y="2" width="72" height="72" viewBox="0 0 64 64">
      <circle class="lockup__ring" cx="32" cy="32" r="20"/>
      <circle class="lockup__node" cx="32" cy="12" r="7.5"/><circle class="lockup__node" cx="51.02" cy="25.82" r="7.5"/><circle class="lockup__node" cx="43.76" cy="48.18" r="7.5"/><circle class="lockup__node" cx="20.24" cy="48.18" r="7.5"/><circle class="lockup__node" cx="12.98" cy="25.82" r="7.5"/>
    </svg>
    <svg x="96" y="0" width="194" height="76" viewBox="-4 12 186 76">
      <g class="lockup__letters"><path d="M10 22 V64 A16 16 0 0 0 26 80"/><path d="M2 40 H26"/><path d="M44 40 V60 A18 18 0 0 0 80 60"/><path d="M80 40 V80"/><path d="M102 22 V64 A16 16 0 0 0 118 80"/><path d="M136 22 V64 A16 16 0 0 0 152 80"/><path d="M94 40 H152"/><path d="M172 40 V80"/></g>
      <circle class="lockup__dot" cx="172" cy="23" r="7"/>
    </svg>
  </svg>
  <h1 class="offline__title">Can't reach Tutti on this computer</h1>
  <p class="offline__text">Tutti may be restarting or stopped. Start it, or wait a moment, then try again.</p>
  <a class="offline__retry" href="">Try again</a>
</main>
</body>
</html>`;

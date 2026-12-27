import type { Page } from '@playwright/test';
import { FACTORY, JOBS, JOIN_CODE, NODE, PEER_ID, SELF_ID, at, detail, job, peer } from '../projects/tutti/src/app/testing/fixtures';

const SETTINGS = {
  name: NODE.name,
  accepting: true,
  slots: 2,
  kinds: ['spec', 'design', 'implement', 'test', 'review'],
  labels: ['gpu'],
  agents: [{ name: 'claude', defaultModel: 'sonnet', timeoutSeconds: null }],
};

const DONE = new Set(['Succeeded', 'Failed', 'Cancelled']);

/** Client tokens of this computer (L2-059, L2-061): one used, one never used, one revoked. */
export const CLIENT_TOKENS = [
  {
    id: '0f8c1c1e-0000-4000-8000-000000000001',
    name: 'Kitchen tablet app with a long name that has to truncate',
    prefix: 'a1d8',
    createdAt: '2025-03-03T12:00:00Z',
    lastUsedAt: '2025-04-19T18:42:00Z',
    allowedOrigins: ['https://kitchen.local:5173', 'http://192.168.1.40:3000'],
  },
  { id: '0f8c1c1e-0000-4000-8000-000000000002', name: 'Release bot', prefix: '0c5a', createdAt: '2025-04-28T12:00:00Z', allowedOrigins: [] },
  {
    id: '0f8c1c1e-0000-4000-8000-000000000003',
    name: 'Old laptop CLI',
    prefix: 'e41f',
    createdAt: '2025-01-09T12:00:00Z',
    lastUsedAt: '2025-04-19T08:00:00Z',
    revokedAt: '2025-04-21T09:00:00Z',
    allowedOrigins: [],
  },
];

const LEDGER = { url: 'git@github.com:harbourlabs/ledger-api.git', ref: 'main' };

/** Jobs that client programs sent (L2-063): one from a command line, one from a web app with a long name. */
export const CLIENT_JOBS = [
  job({
    jobId: 'f6', kind: 'spec', title: 'Write release notes for 2.4', status: 'Queued', createdAt: at(14, 18), repository: LEDGER,
    client: { id: CLIENT_TOKENS[1].id, name: 'Release bot', kind: 'cli' },
  }),
  job({
    jobId: 'g7', kind: 'implement', title: 'Add pantry list sync', status: 'Running', node: PEER_ID, startedAt: at(14, 12), repository: LEDGER,
    client: { id: CLIENT_TOKENS[0].id, name: CLIENT_TOKENS[0].name, kind: 'web' },
  }),
];

/** A job whose JSON output didn't match the schema it asked for (L2-066, MP job 1d90). */
export const SCHEMA_JOB = {
  ...job({
    jobId: 'h8', kind: 'spec', title: 'Spec: team invitations', status: 'Failed', node: PEER_ID, attemptCount: 1,
    startedAt: at(13, 41), completedAt: at(13, 58), repository: LEDGER, outputMismatched: true,
    client: { id: CLIENT_TOKENS[1].id, name: 'Release bot', kind: 'cli' },
  }),
  draft: { output: { format: 'json', schema: { title: 'spec v3', type: 'object' } } },
  result: {
    summary: 'The output does not match the schema', exitCode: 0, output: { title: 'Team invitations', priority: 'urgent' },
    outputErrors: [
      { path: '', message: 'acceptance_criteria is missing; the schema requires it.' },
      { path: '/priority', message: 'priority is "urgent"; the schema allows low, normal or high.' },
    ],
  },
};

/** A job Release bot sent twice with one Idempotency-Key (L2-068, MP job e510). */
export const KEY_JOB = {
  ...job({
    jobId: 'i9', kind: 'test', title: 'Run the nightly sync tests', status: 'Succeeded', node: PEER_ID, attemptCount: 1,
    startedAt: at(14, 18), completedAt: at(14, 24), repository: LEDGER, received: 2,
    client: { id: CLIENT_TOKENS[1].id, name: 'Release bot', kind: 'cli' },
  }),
  idempotencyKey: 'nightly-2026-12-19-flaky-retry',
  receivedAt: [at(14, 17), at(14, 17, 4)],
};

/** A job no computer in Studio can take: none has Xcode (L2-069, MP job b4e0). */
const XCODE_WAITING = {
  reason: 'missing-capabilities' as const, capabilities: ['tool:xcode'],
  message: 'No computer can take this job. None has tool:xcode. It stays queued until a computer with tool:xcode joins Studio, or you cancel it.',
};
export const WAITING_JOB = {
  ...job({
    jobId: 'n4', kind: 'test', title: 'Run iOS snapshot tests', status: 'Queued', node: null, startedAt: null, completedAt: null,
    repository: { url: 'https://github.com/harbourlabs/ledger-ios.git', ref: 'main' },
    client: { id: CLIENT_TOKENS[1].id, name: 'Release bot', kind: 'cli' }, waiting: XCODE_WAITING,
  }),
  requiredCapabilities: ['tool:xcode'],
};

/** A job a client sent with a callback that was delivered (L2-073, MP job a9d4). */
export const CALLBACK_JOB = {
  ...job({
    jobId: 'c7', kind: 'design', title: 'Design the invoice reminders', status: 'Succeeded', node: PEER_ID, attemptCount: 1,
    startedAt: at(13, 41), completedAt: at(13, 58, 11), repository: LEDGER,
    client: { id: CLIENT_TOKENS[0].id, name: CLIENT_TOKENS[0].name, kind: 'cli' },
  }),
  callback: {
    url: 'http://invoices.local:8080/tutti/done',
    state: 'sent',
    attempts: [{ at: at(13, 58, 12), result: '200 OK in 184 ms', status: 200, ms: 184, delivered: true, sent: true }],
    maxAttempts: 1,
  },
};

const NIGHTLY = { id: '0f8c1c1e-0000-4000-8000-000000000004', name: 'nightly-build', kind: 'cli' as const };
const CI_HOOK = 'http://ci.local:8080/tutti/done';

/** A job whose callback is waiting for its third try (L2-074 AC6, MP job f7e2). */
export const RETRYING_CALLBACK_JOB = {
  ...job({
    jobId: 'r8', kind: 'spec', title: 'Write spec for CSV invoice export (nightly)', status: 'Succeeded', node: PEER_ID, attemptCount: 1,
    startedAt: at(13, 31), completedAt: at(13, 41, 9), repository: LEDGER, client: NIGHTLY,
  }),
  callbackState: 'retrying' as const,
  callback: {
    url: CI_HOOK,
    state: 'retrying',
    attempts: [
      { at: at(13, 41, 10), result: '503 Service Unavailable', status: 503, delivered: false, sent: true },
      { at: at(13, 41, 40), result: 'No answer after 10 s', delivered: false, sent: true },
    ],
    maxAttempts: 5,
    nextAt: new Date(Date.now() + 40_000).toISOString(),
  },
};

/** A job this computer took whose callback failed after 5 tries, so it offers Send callback again (L2-074 AC2, AC7, MP job 0b5c). */
export const FAILED_CALLBACK_JOB = {
  ...job({
    jobId: 'f8', kind: 'review', title: 'Review PR #209: webhook retries (nightly)', status: 'Failed', node: PEER_ID, reason: 'exit code 1',
    attemptCount: 1, startedAt: at(12, 8), completedAt: at(12, 15), repository: LEDGER, client: NIGHTLY,
  }),
  createdBy: SELF_ID,
  callbackState: 'failed' as const,
  callback: {
    url: CI_HOOK,
    state: 'failed',
    attempts: [
      { at: at(12, 15, 4), result: '502 Bad Gateway', status: 502, delivered: false, sent: true },
      { at: at(12, 15, 34), result: '502 Bad Gateway', status: 502, delivered: false, sent: true },
      { at: at(12, 16, 34), result: 'Connection refused', delivered: false, sent: true },
      { at: at(12, 18, 34), result: 'Connection refused', delivered: false, sent: true },
      { at: at(12, 22, 34), result: 'No answer after 10 s', delivered: false, sent: true },
    ],
    maxAttempts: 5,
  },
};

/** The Network section (L2-076): this Mac's name and address, the Wi-Fi it is on, and the switch, off until turned on. */
const CERTIFICATE = {
  name: 'Tutti Local CA (ada)',
  file: 'tutti-ca.crt',
  validUntil: '2028-12-19T12:00:00Z',
  fingerprint: '4F:A2:91:0C:7E:D3:58:B6:21:9A:E0:44:C7:1F:83:6D:2B:95:E8:0A:73:CC:16:D9:5F:38:A4:E2:0B:67:C1:9D',
};
export const NETWORK: {
  hostname?: string;
  address?: string;
  port: number;
  wifi?: string;
  homeNetwork: boolean;
  certificate: typeof CERTIFICATE | null;
} = { hostname: 'adas-macbook-pro.local', address: '192.168.1.24', port: 7443, wifi: 'Harbour Labs 5G', homeNetwork: false, certificate: CERTIFICATE };

/** What GET /api/node/tablets says (L2-304). */
export interface Tablets {
  tablets: { id: string; name: string; pairedAt: string; lastUsedAt?: string }[];
  code?: { code: string; expiresAt: string } | null;
}
export const TABLET = { id: '0f8c1c1e-0000-4000-8000-00000000000b', name: 'Android tablet', pairedAt: '2026-12-27T14:00:00Z' };

/** The token POST /api/client-tokens hands out, once. */
export const NEW_TOKEN = 'tutti_4b7e9c21Qm8xV2kR5nL0pZ3aW7yD1sH6jF9tB4cE9xY';

/** Answers the node's API the way a member of Studio with one peer and seven jobs, two from clients, sees it. */
export async function stubApi(
  page: Page,
  options: { jobs?: typeof JOBS; factory?: object | null; clientTokens?: object[]; network?: Partial<typeof NETWORK> | 'error'; tablets?: Tablets | 'error' } = {},
) {
  const tablets = options.tablets ?? { tablets: [] };
  const network = options.network === 'error' ? null : { ...NETWORK, ...options.network };
  const jobs: (typeof JOBS[number] & { draft?: object })[] = options.jobs ?? [...JOBS, ...CLIENT_JOBS, SCHEMA_JOB, KEY_JOB, WAITING_JOB, CALLBACK_JOB, RETRYING_CALLBACK_JOB, FAILED_CALLBACK_JOB];
  await page.route('**/api/**', async (route) => {
    const url = new URL(route.request().url());
    const path = url.pathname;
    const json = (body: unknown) => route.fulfill({ json: body });
    const stream = (events = '') =>
      route.fulfill({ status: 200, headers: { 'content-type': 'text/event-stream', 'cache-control': 'no-cache' }, body: `retry: 600000\n\n${events}` });
    if (path === '/api/factory')
      return options.factory === null
        ? route.fulfill({ status: 404, json: { status: 404, title: 'Not in a factory' } })
        : json(options.factory ?? { ...FACTORY, status: 'member' });
    if (path === '/api/node') return json({ ...NODE, slots: 2, accepting: true, cpu: 69 });
    if (path === '/api/node/settings') return json(SETTINGS);
    // L2-076: the switch takes a moment to save, so "Turning on…" shows.
    // L2-077 AC1: Download certificate saves the authority in DER.
    if (path === '/api/node/network/certificate') {
      return route.fulfill({
        status: 200,
        headers: { 'Content-Type': 'application/x-x509-ca-cert', 'Content-Disposition': 'attachment; filename="tutti-ca.crt"' },
        body: Buffer.from([0x30, 0x82, 0x01, 0x0a, 0x02, 0x01, 0x01]),
      });
    }
    if (path === '/api/node/network') {
      if (!network) return route.fulfill({ status: 503, json: { status: 503, title: 'Service unavailable' } });
      if (route.request().method() === 'PUT') {
        await new Promise((resolve) => setTimeout(resolve, 400));
        network.homeNetwork = route.request().postDataJSON().homeNetwork === true;
      }
      return json(network);
    }
    if (path.startsWith('/api/node/tablets')) {
      if (tablets === 'error') return route.fulfill({ status: 503, json: { status: 503, title: 'Service unavailable' } });
      const method = route.request().method();
      if (method === 'POST') return json((tablets.code = { code: '482913', expiresAt: await page.evaluate(() => new Date(Date.now() + 272_000).toISOString()) }));
      if (method === 'GET') return json(tablets);
      if (path.endsWith('/code')) tablets.code = null;
      else tablets.tablets = tablets.tablets.filter((tablet) => !path.endsWith(tablet.id));
      return route.fulfill({ status: 204 });
    }
    if (path === '/api/factory/join-code') return json({ joinCode: JOIN_CODE });
    if (path === '/api/peers') return json([peer({ cpu: 86, latencyMs: 3 })]);
    if (path === '/api/health') return json({ status: 'Healthy', mesh: { status: 'Healthy', mode: 'connected', onlinePeers: 1, group: '239.255.77.77:47700', wifi: 'Harbour Labs 5G' } });
    if (path === '/api/events') return stream();
    if (path === '/api/client-tokens' && route.request().method() === 'POST') {
      const { name } = route.request().postDataJSON();
      return route.fulfill({ status: 201, json: { id: '0f8c1c1e-0000-4000-8000-000000000009', name, prefix: '4b7e', token: NEW_TOKEN, createdAt: new Date().toISOString() } });
    }
    if (path === '/api/client-tokens') return json(options.clientTokens ?? CLIENT_TOKENS);
    const client = /^\/api\/client-tokens\/([^/]+)$/.exec(path);
    if (client) {
      const token = (options.clientTokens ?? CLIENT_TOKENS).find((t) => (t as { id: string }).id === client[1]);
      if (!token) return route.fulfill({ status: 404, json: { status: 404, title: 'No such client' } });
      if (route.request().method() === 'PATCH') return json({ ...token, ...route.request().postDataJSON() });
      if (route.request().method() === 'DELETE') return json({ ...token, revokedAt: new Date().toISOString() });
    }
    if (path.endsWith('/artifacts')) return json([]);
    if (path === '/api/jobs') {
      const status = url.searchParams.get('status');
      const node = url.searchParams.get('node');
      const place = url.searchParams.get('place');
      const within = Number(url.searchParams.get('within'));
      const scoped = jobs
        .filter((j) => !node || j.node === node)
        .filter((j) => place !== 'others' || (!!j.node && j.node !== SELF_ID))
        .filter((j) => place !== 'local-only' || j.localOnly)
        .filter((j) => !within || Date.parse(j.completedAt ?? '') >= Date.now() - within * 60_000);
      const items =
        status === 'failed'
          ? scoped.filter((j) => j.status === 'Failed')
          : scoped.filter((j) => DONE.has(j.status) === (status === 'done'));
      return json({ items, total: items.length, nextCursor: null });
    }
    // L2-074 AC7: Send callback again gets through, after a moment.
    const resend = /^\/api\/jobs\/([^/]+)\/callback\/retry$/.exec(path);
    if (resend && route.request().method() === 'POST') {
      const failed = jobs.find((j) => j.jobId === resend[1]) as typeof FAILED_CALLBACK_JOB | undefined;
      if (!failed?.callback) return route.fulfill({ status: 409, json: { status: 409, title: 'The job has no callback' } });
      await new Promise((resolve) => setTimeout(resolve, 300));
      const base = detail();
      const sent = { at: new Date().toISOString(), result: '200 OK in 211 ms', status: 200, ms: 211, delivered: true, sent: true, manual: true };
      return json({
        ...base, ...failed, draft: { ...base.draft, kind: failed.kind, title: failed.title, priority: failed.priority },
        callback: { ...failed.callback, state: 'sent', attempts: [...failed.callback.attempts, sent] },
      });
    }
    const one = /^\/api\/jobs\/([^/]+)(\/events|\/output)?$/.exec(path);
    const summary = one && jobs.find((j) => j.jobId === one[1]);
    if (one && !summary) return route.fulfill({ status: 404, json: { status: 404, title: 'Job not found' } });
    if (summary && !one![2]) {
      const base = detail();
      return json({ ...base, ...summary, draft: { ...base.draft, ...summary.draft, kind: summary.kind, title: summary.title, priority: summary.priority } });
    }
    if (summary && one![2] === '/events') return json([]);
    if (summary && one![2] === '/output') {
      const lines = [
        'Cloning harbourlabs/ledger-api',
        'Created src/Ledger.Api/Invoices/InvoiceCsvExporter.cs',
        'Running dotnet test',
        'Passed! 128 tests',
        'Failed WebhookRetryTests.BacksOffExponentially [4 s]',
      ].map((text) => ({ at: detail().startedAt, text }));
      return stream(`event: snapshot\ndata: ${JSON.stringify({ lines })}\n\n`);
    }
    return route.fulfill({ status: 404, json: { status: 404, title: 'Not found' } });
  });
}

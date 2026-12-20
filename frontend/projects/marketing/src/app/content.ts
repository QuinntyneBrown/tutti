import type { ComputerRow, JobRow, SiteLink } from '@tutti/components';

/** Copy and sample data for the marketing page (MP Tutti Site, Landing). */
export const SITE = {
  domain: 'www.tutti.bot',
  factory: 'Studio',
  wifi: 'Harbour Labs 5G',
  multicast: '239.255.77.77:47700',
  version: 'v0.1.0',
  installCommand: 'curl -fsSL https://tutti.bot/install.sh | sh',
} as const;

export const NAV: readonly SiteLink[] = [
  { href: '#how', label: 'How it works' },
  { href: '#product', label: 'Product' },
  { href: '#why', label: 'Why tutti' },
  { href: '#developers', label: 'Developers' },
];

export const FOOTER: readonly SiteLink[] = [
  { href: '#top', label: 'Docs' },
  { href: 'https://github.com/QuinntyneBrown/tutti', label: 'GitHub' },
  { href: '#top', label: 'Changelog' },
  { href: '#top', label: 'Privacy' },
];

export const STEPS = [
  {
    title: 'Join the same Wi‑Fi.',
    body: 'Open Tutti on each computer in the room: laptops, a Mac mini under the desk, the Windows box nobody uses.',
    detail: 'any LAN that passes multicast',
  },
  {
    title: 'They find each other.',
    body: 'Each computer announces itself on the network. The others answer, check the factory’s shared secret and shake hands.',
    detail: 'multicast UDP · peer-to-peer',
  },
  {
    title: 'The factory builds as one.',
    body: 'Queue a spec, design, implement, test or review job from any computer. The first free machine that can run it claims it.',
    detail: 'one queue · no coordinator',
  },
] as const;

export const CALLOUTS = [
  { title: 'Every computer, live', body: 'Who is in, which slots are busy, and how far away each one is on the network.' },
  { title: 'One shared queue', body: 'Jobs queued on any computer appear on all of them, and run on whichever is free.' },
  { title: 'Work waits its turn', body: 'Tests wait for the code they test, reviews for both. Blocked jobs start on their own.' },
] as const;

export const COMPARE = [
  { q: 'Where your code goes', tutti: 'Stays on your network', farm: 'Uploaded to someone else’s machines' },
  { q: 'What you run', tutti: 'Nothing: every computer is a peer', farm: 'A coordinator, runners and tokens' },
  { q: 'Setting it up', tutti: 'Install, then share one join code', farm: 'Accounts, YAML and runner registration' },
  { q: 'Getting faster', tutti: 'Add a laptop', farm: 'Buy more minutes or bigger runners' },
  { q: 'When the internet drops', tutti: 'Keeps building on the LAN', farm: 'Stops' },
] as const;

export const FACTS = [
  { term: 'Transport', value: 'UDP multicast', note: 'Plain datagrams on the local network. Nothing is routed out of it.' },
  { term: 'Discovery', value: SITE.multicast, note: 'Each computer announces itself here; peers answer within a few milliseconds.' },
  { term: 'Topology', value: 'peer-to-peer', note: 'Every computer holds the full queue. Any one can leave without stopping the rest.' },
  { term: 'Trust', value: 'shared factory secret', note: 'A join code admits a computer. Rotate it and the old one stops working.' },
] as const;

/** The Factory screen's sample computers, as the app draws them. */
export const COMPUTERS: readonly ComputerRow[] = [
  { name: 'ada-macbook', state: 'running', self: true, status: 'Running', job: { id: 'j1', title: 'CSV invoice export endpoint' }, busy: 1, slots: 2, cpu: 64, latencyMs: null },
  { name: 'kofi-thinkpad', state: 'running', status: 'Running', job: { id: 'j2', title: 'LedgerSyncTests.Retry' }, busy: 2, slots: 2, cpu: 88, latencyMs: 3 },
  { name: 'mira-mini', state: 'idle', status: 'Idle · macOS 15 · claude 2.1.4', busy: 0, slots: 4, cpu: 6, latencyMs: 4 },
  { name: 'sami-pc', state: 'paused', status: 'Paused · not taking new jobs · Windows 11', busy: 0, slots: 2, cpu: 2, latencyMs: 7 },
  { name: 'lena-air', state: 'offline', status: 'Offline · last seen 2 h ago', busy: 0, slots: null, cpu: null, latencyMs: null },
];

/** Running, queued, blocked and done jobs from the app's sample data. */
export const JOBS: readonly JobRow[] = [
  { id: 'j1', kind: 'implement', title: 'CSV invoice export endpoint', priority: 'high', source: 'ledger-api@main', computer: 'ada-macbook', status: 'Running', time: '04:12' },
  { id: 'j2', kind: 'test', title: 'LedgerSyncTests.Retry', priority: 'normal', source: 'ledger-api@main', computer: 'kofi-thinkpad', status: 'Running', time: '01:47' },
  { id: 'j3', kind: 'design', title: 'Dark mode for settings', priority: 'normal', source: 'web@main', computer: null, status: 'Queued', time: 'waiting', timeTone: 'quiet' },
  { id: 'j4', kind: 'test', title: 'Invoice export end-to-end', priority: 'normal', source: 'ledger-api@main', note: 'Waits for: CSV invoice export endpoint', computer: null, status: 'Blocked', hasDependencies: true, time: 'blocked', timeTone: 'quiet' },
  { id: 'j5', kind: 'review', title: 'PR #214 currency rounding', priority: 'low', source: 'ledger-api@pr-214', note: 'Waits for: Invoice export end-to-end', computer: null, status: 'Blocked', hasDependencies: true, time: 'blocked', timeTone: 'quiet' },
  { id: 'j6', kind: 'spec', title: 'Audit log export to S3', priority: 'normal', source: 'ledger-api@main', computer: 'mira-mini', status: 'Succeeded', time: '13:58', timeTone: 'succeeded' },
];

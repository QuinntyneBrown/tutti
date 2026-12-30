// Traces to: L2-036, L2-039, L2-022 AC2, L2-069, L2-074 (the callback follow-up)
import type { JobWaiting } from './jobs-store';
import { activityOf, computerName, countsOf, jobRowOf, matches, outputLineTone, peerComputerOf, repositoryLabelOf, selfComputerOf } from './job-view';
import { JOBS, NODE, PEER_ID, SELF_ID, at, job, peer } from '../testing/fixtures';

const names = { selfId: SELF_ID, selfName: "Ada's MacBook Pro" };
const now = new Date(at(14, 20)).getTime();

describe('job view', () => {
  // L2-036: title, priority, a status note, the computer, the track and the time.
  it('words a running job with its computer and an m:ss timer', () => {
    const row = jobRowOf(JOBS[1], { names, now, titles: new Map() });
    expect(row).toEqual(
      expect.objectContaining({
        id: 'b2',

        priority: 'high',
        computer: "Ada's MacBook Pro",
        status: 'Running',
        time: '12:47',
        hasDependencies: false,
      }),
    );
  });

  // L2-309 AC2–3. Targets come from the node, including those inferred from the prompt.
  it.each([
    ['acme/api', undefined, undefined, 'acme/api'],
    ['acme/api', 'https://github.com/acme/api.git', 'main', 'acme/api@main'],
    ['org/ui', 'git@github.com:org/ui.git', 'fix/123', 'org/ui@fix/123'],
    ['org/ui', 'https://user:token@github.com/org/ui.git', undefined, 'org/ui'],
    [undefined, 'https://gitlab.com/group/tool.git', 'dev', 'tool@dev'],
    [undefined, undefined, undefined, ''],
  ])('renders the board source for %s, %s and %s', (targetRepository, url, ref, expected) => {
    const item = job({ jobId: 'target', targetRepository, repository: url ? { url, ref } : undefined });
    expect(jobRowOf(item, { names, now, titles: new Map() }).source).toBe(expected);
  });

  // L2-036 AC7 (MP JobRow): repo@ref under the title, the repository named by its last path segment.
  it('shows repo@ref under the title, before the note', () => {
    const titles = new Map<string, string>();
    const repo = (url: string, ref?: string | null) =>
      jobRowOf(job({ jobId: 'r', status: 'Running', startedAt: at(14, 19), repository: { url, ref } }), { names, now, titles }).source;
    expect(repo('git@github.com:harbourlabs/ledger-api.git', 'main')).toBe('ledger-api@main');
    expect(repo('https://github.com/harbourlabs/ledger-web/', 'pr/214')).toBe('ledger-web@pr/214');
    expect(repo('/srv/git/tools', null)).toBe('tools');
    expect(jobRowOf(job({ jobId: 'n' }), { names, now, titles }).source).toBe('');
  });

  it('words blocked, queued and done jobs as the board does', () => {
    const titles = new Map(JOBS.map((j) => [j.jobId, j.title]));
    const [blocked, , queued, succeeded, failed] = JOBS.map((j) => jobRowOf(j, { names, now, titles }));
    expect(blocked).toEqual(
      expect.objectContaining({ note: 'Waits for: Implement CSV invoice export endpoint', time: 'blocked', timeTone: 'quiet', hasDependencies: true, computer: null }),
    );
    expect(queued).toEqual(expect.objectContaining({ note: 'Attempt 2 of 3 · queued 3 min', time: 'waiting', timeTone: 'quiet' }));
    expect(succeeded).toEqual(expect.objectContaining({ time: '13:58', timeTone: 'succeeded' }));
    expect(failed).toEqual(
      expect.objectContaining({ note: 'exit code 1', noteTone: 'failed', time: '12:15', timeTone: 'failed', computer: 'node 22222222' }),
    );
    const chained = { ...job({ jobId: 'chained', status: 'Blocked', dependsOn: [] }), dependsOnWorkflows: ['w1'] };
    expect(jobRowOf(chained, { names, now, titles })).toMatchObject({ note: 'Waits for 1 workflow', hasDependencies: true });
    expect(jobRowOf(job({ jobId: 'x', status: 'Blocked', dependsOn: ['a', 'b'] }), { names, now, titles }).note).toBe('Waits for 2 jobs');
  });

  // L2-066 AC6 (MP Factory row followUp): a job whose output didn't match its schema says so, in Signal ink.
  it("says when a job's output didn't match its schema", () => {
    const row = jobRowOf(job({ jobId: 'm', status: 'Failed', reason: null, completedAt: '2026-01-05T12:15:00Z', outputMismatched: true }), { names, now, titles: new Map() });
    expect(row).toEqual(expect.objectContaining({ note: "output didn't match schema", noteTone: 'failed' }));
    expect(jobRowOf(job({ jobId: 'f', status: 'Failed', reason: null }), { names, now, titles: new Map() }).note).toBeUndefined();
  });

  // L2-074 AC2, AC6 (MP Factory row followUp): a callback that is retrying or failed follows the note, in its own tone.
  it('follows the note with a callback that is retrying or failed', () => {
    const ctx = { names, now, titles: new Map() };
    const done = { status: 'Succeeded' as const, reason: null, completedAt: '2026-01-05T12:15:00Z' };
    expect(jobRowOf(job({ jobId: 'r', ...done, callbackState: 'retrying' }), ctx)).toEqual(
      expect.objectContaining({ followUp: 'callback retrying', followUpTone: 'warning' }),
    );
    expect(jobRowOf(job({ jobId: 'f', status: 'Failed', reason: null, completedAt: '2026-01-05T12:15:00Z', callbackState: 'failed' }), ctx)).toEqual(
      expect.objectContaining({ followUp: 'callback failed', followUpTone: 'failed' }),
    );
    expect(jobRowOf(job({ jobId: 's', ...done, callbackState: 'sent' }), ctx).followUp).toBeUndefined();
    expect(jobRowOf(job({ jobId: 'w', ...done, callbackState: 'waiting' }), ctx).followUp).toBeUndefined();
  });

  // L2-067 AC4 (MP row "Cancelled by Ada"): a job a client cancelled names the client.
  it('names the client that cancelled a job', () => {
    const bot = { id: 'c1', name: 'Invoice bot', kind: 'cli' as const };
    const ctx = { names, now, titles: new Map<string, string>() };
    expect(jobRowOf(job({ jobId: 'k', status: 'Cancelled', reason: 'cancelled', cancelledBy: bot }), ctx).note).toBe('Cancelled by Invoice bot');
    expect(jobRowOf(job({ jobId: 'q', status: 'Cancelled', reason: 'cancelled' }), ctx).note).toBe('Cancelled');
  });

  // L2-068 AC7: a job whose key arrived twice carries "sent 2×".
  it('counts the times one key sent a job', () => {
    const ctx = { names, now, titles: new Map<string, string>() };
    expect(jobRowOf(job({ jobId: 't', received: 2 }), ctx).sentTimes).toBe(2);
    expect(jobRowOf(job({ jobId: 'o' }), ctx).sentTimes).toBeUndefined();
  });

  // L2-022 AC2 (MP job row "Needs os:macos"): after 10 s, a job no online computer can run says what it needs.
  it('says what a queued job needs once it has waited 10 s and no online computer can run it', () => {
    const titles = new Map<string, string>();
    const stuck = (seconds: number) =>
      job({ jobId: 'n', status: 'Queued', createdAt: new Date(now - seconds * 1000).toISOString(), missingCapabilities: ['os:macos', 'label:gpu'] });
    expect(jobRowOf(stuck(120), { names, now, titles }).note).toBe('Needs os:macos, label:gpu · queued 2 min');
    expect(jobRowOf(stuck(5), { names, now, titles }).note).toBe('queued 5 s');
  });

  // L2-069 (MP JobRow stuck): a queued job no computer can take says so in the warning colour; a busy factory does not.
  it('says when no computer can take a queued job', () => {
    const ctx = { names, now, titles: new Map<string, string>() };
    const queued = (reason: JobWaiting['reason']) =>
      job({ jobId: 'w', status: 'Queued', createdAt: new Date(now - 120_000).toISOString(), waiting: { reason, message: '…' }, missingCapabilities: ['os:macos'] });
    for (const reason of ['no-computer-accepting', 'missing-capabilities', 'no-agent'] as const) {
      expect(jobRowOf(queued(reason), ctx)).toMatchObject({ note: 'No computer can take this job', noteTone: 'warning' });
    }
    expect(jobRowOf(queued('update-waiting'), ctx)).toMatchObject({ note: 'This computer is updating', noteTone: 'warning' });
    const busy = jobRowOf(queued('all-busy'), ctx);
    expect(busy.note).toBe('Needs os:macos · queued 2 min');
    expect(busy.noteTone).toBeUndefined();
  });

  it('counts each status tab and filters by status, computer and title', () => {
    expect(countsOf(JOBS)).toEqual({ all: 5, blocked: 1, queued: 1, running: 1, done: 2, failed: 1 });
    expect(JOBS.filter((j) => matches(j, { status: 'done', query: '' })).map((j) => j.jobId)).toEqual(['d4', 'e5']);
    expect(JOBS.filter((j) => matches(j, { status: 'failed', query: '' })).map((j) => j.jobId)).toEqual(['e5']);
    expect(JOBS.filter((j) => matches(j, { status: 'all', node: PEER_ID, query: '' })).map((j) => j.jobId)).toEqual(['e5']);
    expect(JOBS.filter((j) => matches(j, { status: 'all', query: 'csv' })).map((j) => j.jobId)).toEqual(['a1', 'b2', 'd4']);
  });

  // L2-036 AC6: the newest factory events first, with a clock time.
  it('builds the activity feed from the jobs history, newest first', () => {
    const items = activityOf(JOBS, names);
    expect(items.slice(0, 3).map((i) => `${i.time} ${i.who} ${i.text}`)).toEqual([
      '14:17:00 Fix flaky test LedgerSyncTests.Retry queued',
      "14:07:13 Ada's MacBook Pro claimed Implement CSV invoice export endpoint",
      '14:00:00 Acceptance tests for CSV invoice export queued',
    ]);
    const done = items.find((i) => i.who === 'Design CSV invoice export' && i.tone === 'pass');
    expect(done?.text).toBe("succeeded on Ada's MacBook Pro · 17m 02s");
    expect(items.find((i) => i.tone === 'fail')?.text).toBe('failed on node 22222222 · exit code 1');
  });

  // L2-039: this computer, worded for the table and the ring.
  it('describes this computer from /api/node and the jobs it runs', () => {
    const self = selfComputerOf(NODE, JOBS);
    expect(self).toEqual(
      expect.objectContaining({
        name: "Ada's MacBook Pro",
        state: 'running',
        self: true,
        busy: 1,
        slots: null,
        status: 'Running',
        job: { id: 'b2', title: 'Implement CSV invoice export endpoint' },
        cpu: null,
        latencyMs: null,
      }),
    );
    const idle = selfComputerOf(NODE, []);
    expect(idle.state).toBe('idle');
    expect(idle.status).toBe('Idle · claude 2.1.4');
    const none = selfComputerOf({ ...NODE, agents: [{ name: 'claude', installed: false, reason: 'not-found' }] }, []);
    expect(none.status).toBe('Idle · no agent installed');
    expect(none.statusTone).toBe('warning');
    expect(PEER_ID).not.toBe(SELF_ID);
  });

  // L2-039 AC5, AC6 (MP ComputerRow): this computer's slots, pause, and CPU from /api/node; peer CPU and latency from /api/peers.
  it('shows this computer\'s slots, pause and CPU from /api/node, and peer CPU and latency from /api/peers', () => {
    const busy = selfComputerOf({ ...NODE, slots: 2, accepting: true, cpu: 69 }, JOBS);
    expect(busy).toMatchObject({ state: 'running', busy: 1, slots: 2, cpu: 69, latencyMs: null });
    const paused = selfComputerOf({ ...NODE, slots: 2, accepting: false }, []);
    expect(paused).toMatchObject({ state: 'paused', status: 'Paused · not taking new jobs', busy: 0, slots: 2, cpu: null });
    expect(selfComputerOf({ ...NODE, slots: 2, accepting: false }, JOBS)).toMatchObject({ state: 'running', status: 'Running' });

    const onlinePeer = peerComputerOf(peer({ cpu: 86, latencyMs: 3 }), JOBS, now);
    expect(onlinePeer).toMatchObject({ cpu: 86, latencyMs: 3 });
    const offlinePeer = peerComputerOf(peer({ status: 'offline', cpu: 86, latencyMs: 3 }), JOBS, now);
    expect(offlinePeer).toMatchObject({ cpu: null, latencyMs: null });
  });

  // L2-038 AC6 (MP Job Detail): shortens repository URLs to owner/repo @ ref.
  it('formats repository labels as owner/repo @ ref for the job detail page', () => {
    expect(repositoryLabelOf({ url: 'git@github.com:harbourlabs/ledger-api.git', ref: 'main' })).toBe('harbourlabs/ledger-api @ main');
    expect(repositoryLabelOf({ url: 'https://github.com/harbourlabs/ledger-api.git', ref: 'pr/209' })).toBe('harbourlabs/ledger-api @ pr/209');
    expect(repositoryLabelOf({ url: 'https://github.com/harbourlabs/ledger-api/', ref: null })).toBe('harbourlabs/ledger-api @ default branch');
    expect(repositoryLabelOf({ url: '/srv/git/tools', ref: 'main' })).toBe('git/tools @ main');
  });

  // L2-038 AC7 (MP OutputLog): classifies output lines by content tone.
  it('classifies output log lines into strong, ok, failed and default tones', () => {
    expect(outputLineTone('Output truncated')).toBe('strong');
    expect(outputLineTone('Created src/Ledger.Api/Invoices/InvoiceCsvExporter.cs')).toBe('strong');
    expect(outputLineTone('Edited  src/Ledger.Api/Invoices/InvoicesEndpoints.cs (+42 −3)')).toBe('strong');
    expect(outputLineTone('Wrote docs/design/invoice-export.md')).toBe('strong');
    expect(outputLineTone('Committed b81e04d and pushed tutti/a9d4-design-csv-export')).toBe('strong');
    expect(outputLineTone('Passed!  - Failed: 0, Passed: 37, Skipped: 0, Total: 37')).toBe('ok');
    expect(outputLineTone('Done · exit code 0')).toBe('ok');
    expect(outputLineTone('Failed WebhookRetryTests.BacksOffExponentially [4 s]')).toBe('failed');
    expect(outputLineTone('Agent exited with code 1')).toBe('failed');
    expect(outputLineTone('Error: build failed')).toBe('failed');
    expect(outputLineTone('Cloned harbourlabs/ledger-api at main (a41c9e2)')).toBe('default');
    expect(outputLineTone('Running dotnet test tests/Ledger.Api.Tests')).toBe('default');
  });

  // L2-039: a suspect peer keeps its row and says it has gone quiet; a nameless peer reads by its id.
  it('words a suspect peer and a peer with no name', () => {
    const quiet = peerComputerOf(peer({ status: 'suspect', lastSeen: at(14, 19, 51) }), JOBS, now);
    expect(quiet).toMatchObject({ state: 'idle', status: 'Idle · not heard from for 9 s', statusTone: 'warning' });
    const running = peerComputerOf(peer({ runningJobs: ['zz999999'], freeSlots: 1 }), JOBS, now);
    expect(running).toMatchObject({ state: 'running', status: 'Running', job: { id: 'zz999999', title: 'job zz999999' }, busy: 1, slots: 2 });
    expect(peerComputerOf(peer({ name: '' }), JOBS, now).name).toBe('node 22222222');
  });

  it('names peers from the peer list', () => {
    const withPeers = { ...names, peers: new Map([[PEER_ID, "Kofi's ThinkPad"]]) };
    expect(computerName(PEER_ID, withPeers)).toBe("Kofi's ThinkPad");
    expect(computerName('33333333-x', withPeers)).toBe('node 33333333');
  });
});

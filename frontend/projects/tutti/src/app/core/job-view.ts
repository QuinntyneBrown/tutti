import { capabilityName } from './job-access';
import type { ActivityItem, ComputerRow, JobRow, OutputLineTone, Priority } from '@tutti/components';
import type { JobStatus, JobSummary } from './jobs-store';
import type { NodeInfo } from './node-info';
import type { PeerInfo } from './peers-store';

/** Who this computer is, to put names on node ids. */
export interface Names {
  readonly selfId: string | null;
  readonly selfName: string | null;
  /** Peer names by node id, from GET /api/peers (L2-008). */
  readonly peers?: ReadonlyMap<string, string>;
}

/** The names to put on node ids: this computer and the peers it knows. */
export function namesOf(node: NodeInfo | null, peers?: ReadonlyMap<string, string>): Names {
  return { selfId: node?.nodeId ?? null, selfName: node?.name ?? null, peers };
}

/** The four board groups (L2-036): Done groups Succeeded, Failed and Cancelled. */
export type BoardGroup = 'blocked' | 'queued' | 'running' | 'done';

/** The Jobs panel's status tabs (L2-036, L2-262): Done is Succeeded, Failed and Cancelled; Failed is Failed only. */
export type StatusFilter = 'all' | BoardGroup | 'failed';

export interface JobFilter {
  readonly status: StatusFilter;
  readonly query: string;
  /** Which computer claimed it (L2-262): `all`, a node id, or a group (L2-264): `others` or `local-only`. */
  readonly node?: string;
  /** This computer's node id, to tell `others` apart. */
  readonly self?: string | null;
  /** Only jobs that ended at or after this time, in milliseconds (L2-264). */
  readonly since?: number | null;
  /** Who sent it (L2-063 AC4): `all`, `app` for jobs queued in the Tutti app, or a client's id. */
  readonly sender?: string;
}

/** The Failed within choices (L2-264), in minutes. */
export const FAILED_WINDOWS = [
  { minutes: 15, label: '15 min' },
  { minutes: 30, label: '30 min' },
  { minutes: 60, label: 'hour' },
  { minutes: 360, label: '6 hours' },
  { minutes: 1440, label: '24 hours' },
  { minutes: 10_080, label: '7 days' },
] as const;


const pad = (n: number) => String(n).padStart(2, '0');

/** A local clock time: "14:07" or, with seconds, "14:07:13". */
export function clockTime(iso: string | number, seconds = false): string {
  const d = new Date(iso);
  const hm = `${pad(d.getHours())}:${pad(d.getMinutes())}`;
  return seconds ? `${hm}:${pad(d.getSeconds())}` : hm;
}

/** When something resumes: "03:10" today, "Jan 30, 03:10" on another day. */
export function resumeTime(iso: string, now = Date.now()): string {
  const d = new Date(iso);
  return d.toDateString() === new Date(now).toDateString()
    ? clockTime(iso)
    : `${d.toLocaleDateString('en', { month: 'short', day: 'numeric' })}, ${clockTime(iso)}`;
}

const AGENT_NAMES: Record<string, string> = { claude: 'Claude', codex: 'Codex', agy: 'Antigravity', copilot: 'Copilot' };

/** An agent's product name in a sentence; its profile name when the owner added it. */
export function agentName(profile: string | null | undefined): string {
  return AGENT_NAMES[profile ?? ''] ?? profile ?? 'The agent';
}

/** A running timer: "4:12", "1:02:03". */
export function timer(ms: number): string {
  const total = Math.max(0, Math.floor(ms / 1000));
  const h = Math.floor(total / 3600);
  const m = Math.floor((total % 3600) / 60);
  const s = total % 60;
  return h > 0 ? `${h}:${pad(m)}:${pad(s)}` : `${m}:${pad(s)}`;
}

/** How long something took: "45s", "17m 02s", "1h 03m". */
export function duration(ms: number): string {
  const total = Math.max(0, Math.round(ms / 1000));
  const h = Math.floor(total / 3600);
  const m = Math.floor((total % 3600) / 60);
  const s = total % 60;
  if (h > 0) return `${h}h ${pad(m)}m`;
  if (m > 0) return `${m}m ${pad(s)}s`;
  return `${s}s`;
}

/** How long ago, for notes: "30 s", "3 min", "2 h". */
/** A queued job warns that nobody can run it only after it has waited this long (L2-022 AC2). */
export const UNRUNNABLE_AFTER_MS = 10_000;

/** What a queued job needs that no online computer has, once it has waited 10 s; otherwise null. */
export function unrunnableNeeds(job: Pick<JobSummary, 'status' | 'createdAt' | 'missingCapabilities'>, now: number): string | null {
  if (job.status !== 'Queued' || !job.missingCapabilities?.length) return null;
  return now - Date.parse(job.createdAt) >= UNRUNNABLE_AFTER_MS ? job.missingCapabilities.map(capabilityName).join(', ') : null;
}

/**
 * The capabilities in `picked` that no online computer has (L2-037 AC4): this computer and the
 * online peers.
 */
export function unavailableCapabilities(picked: readonly string[], self: readonly string[], peers: readonly PeerInfo[]): string[] {
  const online = new Set([...self, ...peers.filter((p) => p.status === 'online').flatMap((p) => p.capabilities)]);
  return picked.filter((c) => !online.has(c));
}

export function ago(ms: number): string {
  const s = Math.max(0, Math.floor(ms / 1000));
  if (s < 60) return `${s} s`;
  if (s < 3600) return `${Math.floor(s / 60)} min`;
  return `${Math.floor(s / 3600)} h`;
}

/**
 * A node's name: this computer's, or a peer's from GET /api/peers. A node the page has no name
 * for reads as "node" and the first 8 characters of its id.
 */
export function computerName(node: string | null | undefined, names: Names): string | null {
  if (!node) return null;
  if (node === names.selfId && names.selfName) return names.selfName;
  const peer = names.peers?.get(node);
  if (peer) return peer;
  return `node ${node.slice(0, 8)}`;
}

/** Known computers plus any workers still referenced by loaded history. */
export function boardComputers(self: NodeInfo | null, peers: readonly PeerInfo[], peerNames: ReadonlyMap<string, string>, jobs: readonly JobSummary[]) {
  const names = namesOf(self, peerNames);
  const others = new Map<string, string>();
  for (const p of peers) {
    if (p.nodeId !== self?.nodeId) {
      others.set(p.nodeId, p.name || computerName(p.nodeId, names) || p.nodeId);
    }
  }
  for (const j of jobs) {
    if (j.node && j.node !== self?.nodeId && !others.has(j.node)) {
      others.set(j.node, computerName(j.node, names) ?? j.node);
    }
  }
  const sorted = [...others]
    .map(([id, name]) => ({ id, name }))
    .sort((a, b) => a.name.localeCompare(b.name, undefined, { sensitivity: 'base' }));
  return self ? [{ id: self.nodeId, name: self.name }, ...sorted] : sorted;
}

export function statusFilterOf(status: JobStatus): BoardGroup {
  switch (status) {
    case 'Blocked':
      return 'blocked';
    case 'Queued':
      return 'queued';
    case 'Running':
      return 'running';
    default:
      return 'done';
  }
}

export function countsOf(jobs: readonly JobSummary[]): Record<StatusFilter, number> {
  const counts: Record<StatusFilter, number> = { all: jobs.length, blocked: 0, queued: 0, running: 0, done: 0, failed: 0 };
  for (const job of jobs) {
    counts[statusFilterOf(job.status)]++;
    if (job.status === 'Failed') counts.failed++;
  }
  return counts;
}

export function matches(job: JobSummary, filter: JobFilter): boolean {
  if (filter.status === 'running') {
    if (statusFilterOf(job.status) === 'done') return false;
  } else if (filter.status === 'failed') {
    if (job.status !== 'Failed') return false;
  } else if (filter.status !== 'all' && statusFilterOf(job.status) !== filter.status) {
    return false;
  }
  const node = filter.node ?? 'all';
  if (node === 'others') {
    if (!job.node || job.node === filter.self) return false;
  } else if (node === 'local-only') {
    if (!job.localOnly) return false;
  } else if (node === 'external-only') {
    if (!job.externalOnly) return false;
  } else if (node !== 'all' && job.node !== node) {
    return false;
  }
  if (filter.since != null && !(job.completedAt && Date.parse(job.completedAt) >= filter.since)) return false;
  const sender = filter.sender ?? 'all';
  if (sender === 'app' ? !!job.client : sender !== 'all' && job.client?.id !== sender) return false;
  const query = filter.query.trim().toLowerCase();
  return query === '' || job.title.toLowerCase().includes(query);
}

function priorityOf(priority: string): Priority {
  return priority === 'high' || priority === 'low' ? priority : 'normal';
}

function attemptNote(job: JobSummary): string | null {
  return job.attemptCount > 0 ? `Attempt ${job.attemptCount + 1} of ${job.maxAttempts}` : null;
}

/** Why a job ended the way it did, from the ledger's reason ("cancelled", "superseded: …"). */
function reasonNote(job: JobSummary): string | null {
  const reason = job.reason;
  // L2-067 AC4: a job a client cancelled names the client.
  const cancelled = job.cancelledBy ? `Cancelled by ${job.cancelledBy.name}` : 'Cancelled';
  if (!reason) return job.status === 'Cancelled' ? cancelled : null;
  if (reason === 'cancelled') return cancelled;
  if (reason.startsWith('superseded')) return 'Superseded by a duplicate';
  if (reason.startsWith('dependency-failed')) return 'A job it waits for failed';
  return reason;
}

export interface RowContext {
  readonly names: Names;
  readonly now: number;
  /** Job titles by id, to say what a blocked job waits for. */
  readonly titles: ReadonlyMap<string, string>;
}

/** A repository address without the user name, password or token it may hold (L2-308 AC7). */
export function withoutCredentials(url: string): string {
  return url.trim().replace(/^([a-z][a-z0-9+.-]*:\/\/)[^/?#]*@/i, '$1');
}

/** The branch or tag of a job's repository field, as the job page words it (L2-038 AC6). */
export function refLabelOf(ref: string | null | undefined): string {
  return ref?.trim() || 'default branch';
}

/**
 * Where a job runs, as the board shows it (L2-036 AC7, MP JobRow): the resolved GitHub target or the last path
 * segment without `.git`, then `@ref` when a ref is set. Empty when the job has no repository.
 */
export function sourceOf(repository: JobSummary['repository'], target?: string): string {
  if (target) return repository?.ref ? target + '@' + repository.ref : target;
  if (!repository?.url) return '';
  const name = withoutCredentials(repository.url).split(/[?#]/, 1)[0].replace(/\/+$/, '').replace(/\.git$/, '').split(/[/:]/).pop() ?? '';
  return repository.ref ? `${name}@${repository.ref}` : name;
}

/**
 * Shortened repository label for the job detail page (L2-038 AC6, MP Job Detail):
 * `owner/repo @ ref` (or `owner/repo @ default branch` when ref is omitted).
 */
export function repositoryLabelOf(repository: { readonly url: string; readonly ref?: string | null }): string {
  const cleaned = withoutCredentials(repository.url).split(/[?#]/, 1)[0].replace(/\/+$/, '').replace(/\.git$/, '');
  const ref = refLabelOf(repository.ref);
  const ssh = /^[^@\s]+@[^:\s]+:(.+)$/.exec(cleaned);
  let path = ssh ? ssh[1] : cleaned;
  if (!ssh && /^[a-z][a-z0-9+.-]*:\/\//i.test(cleaned)) {
    try {
      path = new URL(cleaned).pathname;
    } catch {
      path = cleaned;
    }
  }
  const parts = path.split('/').filter(Boolean);
  const shortRepo = parts.length >= 2 ? parts.slice(-2).join('/') : (parts[0] ?? cleaned);
  return `${shortRepo} @ ${ref}`;
}

const STRONG_LINE = /^(?:Created|Edited|Updated|Modified|Wrote|Writing|Deleted|Removed|Renamed|Added|Committed)\s+/;
const OK_LINE = /^(?:Passed!|PASS\b|All tests passed\b|Done · exit code 0\b|Succeeded\b|[✓✔]\s+)/;
const FAILED_LINE = /^(?:Failed\b|FAIL\b|Error:|ERR!|fatal:|Unhandled exception\b|Agent exited with code [1-9]\d*\b|[✗✘]\s+)/;

/**
 * Classifies one line of agent output into its display tone (L2-038 AC7, MP OutputLog):
 * truncation marker and file writes in `strong`, passing results in `ok`, failures in `failed`,
 * everything else in `default`.
 */
export function outputLineTone(text: string): OutputLineTone {
  const trimmed = text.trim();
  if (!trimmed) return 'default';
  if (trimmed === 'Output truncated') return 'strong';
  if (OK_LINE.test(trimmed)) return 'ok';
  if (FAILED_LINE.test(trimmed)) return 'failed';
  if (STRONG_LINE.test(trimmed)) return 'strong';
  return 'default';
}

/** One job worded for the board (L2-036): `repo@ref`, then the note, under the title. */
export function jobRowOf(job: JobSummary, ctx: RowContext): JobRow {
  const base = {
    id: job.jobId,
    title: job.title,
    priority: priorityOf(job.priority),
    source: sourceOf(job.repository, job.targetRepository),
    sender: job.client ? { name: job.client.name, kind: job.client.kind } : null,
    computer: computerName(job.node, ctx.names),
    status: job.status,
    hasDependencies: job.dependsOn.length > 0 || !!job.dependsOnWorkflows?.length,
    sentTimes: job.received && job.received > 1 ? job.received : undefined,
    // L2-074 (MP JobRow followUp): a callback that still needs a look follows the note.
    ...(job.callbackState === 'retrying' ? { followUp: 'callback retrying', followUpTone: 'warning' as const } : {}),
    ...(job.callbackState === 'failed' ? { followUp: 'callback failed', followUpTone: 'failed' as const } : {}),
  };
  const join = (...parts: (string | null)[]) => parts.filter(Boolean).join(' · ') || undefined;

  switch (job.status) {
    case 'Blocked': {
      const deps = job.dependsOn;
      const runs = job.dependsOnWorkflows?.length ?? 0;
      if (runs) {
        const jobs = deps.length ? `${deps.length} job${deps.length === 1 ? '' : 's'} and ` : '';
        const note = `Waits for ${jobs}${runs} workflow${runs === 1 ? '' : 's'}`;
        return { ...base, note, time: 'blocked', timeTone: 'quiet' };
      }
      const note =
        deps.length === 1
          ? `Waits for: ${ctx.titles.get(deps[0]) ?? 'another job'}`
          : `Waits for ${deps.length} jobs`;
      return { ...base, note, time: 'blocked', timeTone: 'quiet' };
    }
    case 'Queued':
      // L2-069 (MP JobRow stuck): no computer can take it, so the reason replaces the note, in the warning colour.
      if (job.waiting && job.waiting.reason !== 'all-busy') {
        if (job.waiting.reason === 'update-waiting')
          return { ...base, note: 'This computer is updating', noteTone: 'warning', time: 'waiting', timeTone: 'quiet' };
        // L2-271: only its agent is missing, for now.
        const { reason, agent, until } = job.waiting;
        const note =
          reason === 'agent-limit'
            ? `${agentName(agent)} is at its usage limit${until ? ` · until ${resumeTime(until, ctx.now)}` : ''}`
            : reason === 'agent-signed-out'
              ? `${agentName(agent)} is signed out`
              : reason === 'run-limit'
                ? 'Held · its run reached a limit'
              : 'No computer can take this job';
        return { ...base, note, noteTone: 'warning', time: 'waiting', timeTone: 'quiet' };
      }
      return {
        ...base,
        note: join(
          attemptNote(job),
          (needs => (needs ? `Needs ${needs}` : null))(unrunnableNeeds(job, ctx.now)),
          `queued ${ago(ctx.now - Date.parse(job.createdAt))}`,
        ),
        time: 'waiting',
        timeTone: 'quiet',
      };
    case 'Running':
      return {
        ...base,
        note: join(attemptNote(job), job.cancelRequested ? 'Cancelling…' : null),
        time: job.startedAt ? timer(ctx.now - Date.parse(job.startedAt)) : '0:00',
      };
    default: {
      const failed = job.status === 'Failed';
      return {
        ...base,
        // L2-066 AC6: the row says when the output didn't match its schema.
        note: join(reasonNote(job), job.outputMismatched ? "output didn't match schema" : null),
        noteTone: failed ? 'failed' : undefined,
        time: job.completedAt ? clockTime(job.completedAt) : '',
        timeTone: failed ? 'failed' : job.status === 'Succeeded' ? 'succeeded' : 'quiet',
      };
    }
  }
}

interface Dated extends ActivityItem {
  readonly at: number;
}

/**
 * The Activity feed (L2-036 AC6), newest first, from what the jobs history holds: when each job
 * was queued, claimed and finished. Joins, leaves and pauses come with the mesh (issue 032).
 */
export function activityOf(jobs: readonly JobSummary[], names: Names, limit = 50): ActivityItem[] {
  const items: Dated[] = [];
  for (const job of jobs) {
    const who = computerName(job.node, names);
    items.push({ id: `${job.jobId}:queued`, at: Date.parse(job.createdAt), time: '', tone: 'neutral', who: job.title, text: 'queued' });
    if (job.startedAt && who) {
      items.push({ id: `${job.jobId}:claimed`, at: Date.parse(job.startedAt), time: '', tone: 'claim', who, text: `claimed ${job.title}` });
    }
    if (job.completedAt) {
      const took = job.startedAt ? ` · ${duration(Date.parse(job.completedAt) - Date.parse(job.startedAt))}` : '';
      const on = who ? ` on ${who}` : '';
      const text =
        job.status === 'Succeeded'
          ? `succeeded${on}${took}`
          : job.status === 'Failed'
            ? `failed${on}${job.reason ? ` · ${job.reason}` : ''}`
            : `was cancelled${job.reason?.startsWith('superseded') ? ' · superseded by a duplicate' : ''}`;
      const tone = job.status === 'Succeeded' ? 'pass' : job.status === 'Failed' ? 'fail' : 'info';
      items.push({ id: `${job.jobId}:done`, at: Date.parse(job.completedAt), time: '', tone, who: job.title, text });
    }
  }
  return items
    .map((item, order) => ({ item, order }))
    .sort((a, b) => b.item.at - a.item.at || a.order - b.order)
    .slice(0, limit)
    .map(({ item }) => ({ id: item.id, time: clockTime(item.at, true), tone: item.tone, who: item.who, text: item.text }));
}

/**
 * This computer as the Computers panel shows it (L2-039), from GET /api/node and the jobs it
 * runs: its slots, and paused when its owner stopped taking jobs (AC5). The node does not report
 * CPU yet, so that reads as unknown.
 */
export function selfComputerOf(node: NodeInfo, jobs: readonly JobSummary[]): ComputerRow {
  const running = jobs.filter((j) => j.status === 'Running' && j.node === node.nodeId);
  const installed = (node.agents ?? []).filter((a) => a.installed);
  const agents = installed.map((a) => (a.version ? `${a.name} ${a.version}` : a.name)).join(', ');
  const first = running[0];
  const paused = running.length === 0 && node.accepting === false;
  return {
    name: node.name,
    state: running.length > 0 ? 'running' : paused ? 'paused' : 'idle',
    self: true,
    status: running.length > 0 ? 'Running' : paused ? 'Paused · not taking new jobs' : `Idle · ${agents || 'no agent installed'}`,
    statusTone: running.length === 0 && !paused && installed.length === 0 ? 'warning' : undefined,
    job: first ? { id: first.jobId, title: first.title } : undefined,
    busy: running.length,
    slots: node.slots && node.slots > 0 ? node.slots : null,
    cpu: node.cpu ?? null,
    latencyMs: null,
  };
}

/**
 * A peer as the Computers panel shows it (L2-039, MP ComputerRow): incompatible, offline with
 * when it was last seen, paused, running a job (its title from the jobs list) or idle. A suspect
 * peer keeps its row and says it has not been heard from. Carries CPU and latency when reported (AC6).
 */
export function peerComputerOf(peer: PeerInfo, jobs: readonly JobSummary[], now: number): ComputerRow {
  const name = peer.name || `node ${peer.nodeId.slice(0, 8)}`;
  const seen = `${ago(now - Date.parse(peer.lastSeen))} ago`;
  const slots = peer.totalSlots > 0 ? peer.totalSlots : null;
  const busy = Math.max(0, peer.totalSlots - peer.freeSlots);
  const base = {
    name,
    busy,
    slots,
    cpu: peer.status === 'offline' ? null : (peer.cpu ?? null),
    latencyMs: peer.status === 'offline' ? null : (peer.latencyMs ?? null),
  };
  if (peer.status === 'incompatible') {
    return { ...base, busy: 0, slots: null, state: 'incompatible', statusTone: 'warning', status: `Incompatible version ${peer.protocolVersion} - update Tutti on this computer` };
  }
  if (peer.status === 'offline') {
    return { ...base, busy: 0, state: 'offline', status: `Offline · last seen ${seen}` };
  }
  const first = peer.runningJobs[0];
  const job = first ? { id: first, title: jobs.find((j) => j.jobId === first)?.title ?? `job ${first.slice(0, 8)}` } : undefined;
  const suspect = peer.status === 'suspect' ? ` · not heard from for ${seen.replace(' ago', '')}` : '';
  if (job) return { ...base, busy: Math.max(busy, peer.runningJobs.length), state: 'running', status: `Running${suspect}`, job, statusTone: suspect ? 'warning' : undefined };
  if (!peer.accepting) return { ...base, state: 'paused', status: `Paused · not taking new jobs${suspect}`, statusTone: suspect ? 'warning' : undefined };
  return { ...base, state: 'idle', status: `Idle${suspect}`, statusTone: suspect ? 'warning' : undefined };
}

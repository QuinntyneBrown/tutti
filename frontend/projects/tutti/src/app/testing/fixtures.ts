import type { JobSummary } from '../core/jobs-store';
import type { NodeInfo } from '../core/node-info';
import type { JobDetail } from '../core/job-detail-store';
import type { PeerInfo } from '../core/peers-store';

export const SELF_ID = '11111111-1111-4111-8111-111111111111';
export const PEER_ID = '22222222-2222-4222-8222-222222222222';

/** A local time today as ISO, so clock times read the same in any time zone. */
export function at(h: number, m: number, s = 0): string {
  return new Date(2026, 11, 19, h, m, s).toISOString();
}

export const NODE: NodeInfo = {
  nodeId: SELF_ID,
  name: "Ada's MacBook Pro",
  agents: [
    {
      name: 'claude',
      installed: true,
      path: '/opt/homebrew/bin/claude',
      version: '2.1.4',
      checkedAt: at(14, 2),
    },
  ],
};

export function job(over: Partial<JobSummary> & { jobId: string }): JobSummary {
  return {
    kind: 'implement',
    title: `Job ${over.jobId}`,
    priority: 'normal',
    status: 'Queued',
    node: null,
    attemptCount: 0,
    maxAttempts: 3,
    cancelRequested: false,
    reason: null,
    createdAt: at(14, 0),
    startedAt: null,
    completedAt: null,
    dependsOn: [],
    ...over,
  };
}

export const JOBS: JobSummary[] = [
  job({ jobId: 'a1', kind: 'test', title: 'Acceptance tests for CSV invoice export', status: 'Blocked', dependsOn: ['b2'] }),
  job({ jobId: 'b2', kind: 'implement', title: 'Implement CSV invoice export endpoint', status: 'Running', node: SELF_ID, priority: 'high', startedAt: at(14, 7, 13) }),
  job({ jobId: 'c3', kind: 'test', title: 'Fix flaky test LedgerSyncTests.Retry', status: 'Queued', attemptCount: 1, createdAt: at(14, 17) }),
  job({ jobId: 'd4', kind: 'design', title: 'Design CSV invoice export', status: 'Succeeded', node: SELF_ID, startedAt: at(13, 41), completedAt: at(13, 58, 2) }),
  job({ jobId: 'e5', kind: 'review', title: 'Review PR #209: webhook retries', status: 'Failed', node: PEER_ID, reason: 'exit code 1', startedAt: at(12, 8), completedAt: at(12, 15) }),
];

export function detail(over: Partial<JobDetail> = {}): JobDetail {
  return {
    jobId: 'b2',
    draft: {
      kind: 'implement',
      title: 'Implement CSV invoice export endpoint',
      prompt: 'Implement GET /api/invoices/export.csv.',
      repository: { url: 'git@github.com:harbourlabs/ledger-api.git', ref: 'main' },
      requiredCapabilities: [],
      priority: 'high',
      dependsOn: [],
      maxAttempts: 3,
      pushBranch: false,
    },
    status: 'Running',
    createdBy: SELF_ID,
    node: SELF_ID,
    attemptCount: 0,
    cancelRequested: false,
    createdAt: at(14, 6),
    startedAt: at(14, 7),
    ...over,
  };
}

/** GET /api/factory for a member of "Studio" (L2-004). */
export const FACTORY = { factoryId: '0f0e0d0c0b0a09080706050403020100', name: 'Studio' };

export const JOIN_CODE = 'STUD-IO7K-9XQ2-M4RT-HB8C-WJ3N-PF6Q-YA1E-KQ5V-ZG2S-T8LC-0N4H-X7RD';

/** A peer as GET /api/peers lists it (L2-008). */
export function peer(over: Partial<PeerInfo> = {}): PeerInfo {
  return {
    nodeId: PEER_ID,
    name: "Kofi's ThinkPad",
    status: 'online',
    address: '192.168.1.24',
    port: 47321,
    protocolVersion: 1,
    capabilities: ['agent:claude', 'os:windows'],
    totalSlots: 2,
    freeSlots: 2,
    accepting: true,
    runningJobs: [],
    lastSeen: at(14, 19, 58),
    clockSkew: false,
    ...over,
  };
}

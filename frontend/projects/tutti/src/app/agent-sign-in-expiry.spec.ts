import { describe, expect, it } from 'vitest';
import { peerAgentSignIns, type PeerInfo } from './core/peers-store';

function peer(capabilities: string[]): PeerInfo {
  return {
    nodeId: '11111111-1111-1111-1111-111111111111',
    name: 'Studio Mac',
    status: 'online',
    address: '10.0.0.2',
    port: 47700,
    protocolVersion: 1,
    capabilities,
    totalSlots: 2,
    freeSlots: 2,
    accepting: true,
    runningJobs: [],
    lastSeen: new Date().toISOString(),
    clockSkew: false,
  };
}

describe('peerAgentSignIns (L2-337)', () => {
  it('parses announced sign-in expiry timestamps and signed-out suspensions', () => {
    const at = Math.floor(Date.UTC(2027, 0, 9, 22, 21, 50) / 1000);
    const list = peerAgentSignIns(
      peer([`tutti:signin-exp:claude:${at}`, 'tutti:suspended:codex:signed-out:0', 'agent:claude']),
    );
    expect(list).toEqual([
      {
        peerName: 'Studio Mac',
        agent: 'claude',
        signedOut: false,
        expiresAt: new Date(at * 1000).toISOString(),
      },
      {
        peerName: 'Studio Mac',
        agent: 'codex',
        signedOut: true,
      },
    ]);
  });

  it('ignores malformed expiry entries and returns nothing when absent', () => {
    expect(peerAgentSignIns(peer(['agent:codex', 'tutti:signin-exp:bad', 'tutti:signin-exp:claude:abc']))).toEqual([]);
  });
});

import { TestBed } from '@angular/core/testing';
import { SyncPill, SyncState } from './sync-pill';

async function render(state: SyncState, peers = 3) {
  const fixture = TestBed.createComponent(SyncPill);
  fixture.componentRef.setInput('state', state);
  fixture.componentRef.setInput('multicast', '239.42.0.7:5310');
  fixture.componentRef.setInput('peers', peers);
  await fixture.whenStable();
  const host = fixture.nativeElement as HTMLElement;
  const dot = host.querySelector('.sync-pill__dot')!;
  return { host, dot, text: host.textContent?.replace(/\s+/g, ' ').trim() };
}

describe('SyncPill', () => {
  it('in sync: a pinging green dot, the multicast group and the peers in sync', async () => {
    const { host, dot, text } = await render('in-sync');
    expect(host.classList).toContain('sync-pill');
    expect(dot.classList).toContain('sync-pill__dot--live');
    expect(dot.classList).not.toContain('sync-pill__dot--warning');
    expect(dot.getAttribute('aria-hidden')).toBe('true');
    expect(text).toBe('multicast 239.42.0.7:5310 · 3 peers in sync');
    expect(host.querySelector('.sync-pill__value')?.textContent).toBe('3 peers in sync');
  });

  it('says "1 peer" in the singular', async () => {
    expect((await render('in-sync', 1)).text).toBe('multicast 239.42.0.7:5310 · 1 peer in sync');
  });

  it('looking for peers: an amber pinging dot', async () => {
    const { dot, text } = await render('searching');
    expect(dot.classList).toContain('sync-pill__dot--warning');
    expect(dot.classList).toContain('sync-pill__dot--live');
    expect(text).toBe('multicast 239.42.0.7:5310 · looking for peers…');
  });

  it('isolated: an amber dot without the ping', async () => {
    const { dot, text } = await render('isolated');
    expect(dot.classList).toContain('sync-pill__dot--warning');
    expect(dot.classList).not.toContain('sync-pill__dot--live');
    expect(text).toBe('isolated · jobs run here');
  });
});

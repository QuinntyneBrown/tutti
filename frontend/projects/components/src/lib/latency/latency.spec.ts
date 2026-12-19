import { TestBed } from '@angular/core/testing';
import { Latency } from './latency';

async function render(ms: number | null, local = false) {
  const fixture = TestBed.createComponent(Latency);
  fixture.componentRef.setInput('ms', ms);
  fixture.componentRef.setInput('local', local);
  await fixture.whenStable();
  const host = fixture.nativeElement as HTMLElement;
  const lit = host.querySelectorAll('.latency__bar--on').length;
  return { host, lit, bars: host.querySelectorAll('.latency__bar').length };
}

describe('Latency', () => {
  it('lights three bars under 5 ms, two under 10 ms, otherwise one', async () => {
    expect((await render(3)).lit).toBe(3);
    expect((await render(7)).lit).toBe(2);
    const slow = await render(11);
    expect(slow.lit).toBe(1);
    expect(slow.bars).toBe(3);
    expect(slow.host.classList).toContain('latency');
    expect(slow.host.textContent?.trim()).toBe('11ms');
    expect(slow.host.querySelector('.latency__bars')?.getAttribute('aria-hidden')).toBe('true');
  });

  it('says "local" for this computer and an em dash when offline, without bars', async () => {
    const local = await render(null, true);
    expect(local.host.textContent?.trim()).toBe('local');
    expect(local.bars).toBe(0);
    const offline = await render(null);
    expect(offline.host.textContent?.trim()).toBe('—');
    expect(offline.bars).toBe(0);
  });
});

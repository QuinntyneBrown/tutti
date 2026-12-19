// Traces to: L2-024 (agent probe), L2-040, the design system's Settings parts page
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { AgentCheck } from './agent-check';

@Component({
  imports: [AgentCheck],
  templateUrl: './agent-check.spec.host.html',
})
class Host {
  readonly checking = signal(false);
  checks = 0;
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const row = fixture.nativeElement.querySelector('tutti-agent-check') as HTMLElement;
  const button = row.querySelector('button') as HTMLButtonElement;
  return { fixture, host: fixture.componentInstance, row, button };
}

describe('AgentCheck', () => {
  it('shows the agent, Installed with an icon, and the version, path and time', async () => {
    const { row } = await render();
    expect(row.classList).toContain('agent-check');
    expect(row.querySelector('.agent-check__name')?.textContent?.trim()).toBe('claude');
    const status = row.querySelector('.agent-check__status') as HTMLElement;
    expect(status.textContent?.trim()).toBe('Installed');
    expect(status.querySelector('tutti-icon')).not.toBeNull();
    expect(row.querySelector('.agent-check__detail')?.textContent?.trim()).toBe(
      '2.1.4 · /opt/homebrew/bin/claude · checked 14:02',
    );
  });

  it('asks to check again with a small ghost button, busy while checking', async () => {
    const { fixture, host, button } = await render();
    expect(button.textContent?.trim()).toBe('Check again');
    expect(button.classList).toContain('button--ghost');
    expect(button.classList).toContain('button--sm');
    button.click();
    expect(host.checks).toBe(1);

    host.checking.set(true);
    await fixture.whenStable();
    expect(button.getAttribute('aria-busy')).toBe('true');
    button.click();
    expect(host.checks).toBe(1);
  });

  // L2-028: a profile whose probe failed reads its reason with a warning icon, not a check.
  it('shows a missing agent with a warning icon and its reason', async () => {
    const fixture = TestBed.createComponent(AgentCheck);
    fixture.componentRef.setInput('name', 'codex');
    fixture.componentRef.setInput('installed', false);
    fixture.componentRef.setInput('status', 'Not found');
    await fixture.whenStable();
    const status = (fixture.nativeElement as HTMLElement).querySelector('.agent-check__status')!;
    expect(status.classList).toContain('agent-check__status--missing');
    expect(status.textContent?.trim()).toBe('Not found');
    expect(status.querySelector('tutti-icon.agent-check__status-icon--missing')).not.toBeNull();
  });
});

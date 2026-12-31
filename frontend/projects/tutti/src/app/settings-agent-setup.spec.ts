// Traces to: L2-352
import { TestBed } from '@angular/core/testing';
import { ToastService } from '@tutti/components';
import { control, dialogTitled, text, type } from './testing/dom';
import { FACTORY, JOIN_CODE } from './testing/fixtures';
import { buttonNamed, renderApp } from './testing/render-app';
import { agentSetup } from './settings/settings-drawer/agent-setup';

describe('Agent setup guidance', () => {
  it.each([
    ['not-probed', 'Not checked yet'],
    ['not-found', 'Not found'],
    ['signed-out', 'Signed out'],
    ['login-unknown', 'Account unverified'],
    ['probe-failed', 'Check failed'],
    ['probe-timeout', 'Check timed out'],
    ['account-mismatch', 'Wrong computer account'],
    ['invalid-override', 'Invalid path'],
    ['usage-limit', 'Usage limit'],
    ['future-fault', 'Check needed'],
  ])('explains %s without claiming readiness', (reason, label) => {
    const info = agentSetup({ name: 'claude', installed: false, reason });
    expect(info.status).toBe(label);
    expect(info.ready).toBe(false);
    expect(info.hint).toBeTruthy();
    expect(info.guide).toBeNull();
  });
});

describe('Checking an agent in Settings', () => {
  afterEach(() => {
    TestBed.inject(ToastService).clear();
    document.body.replaceChildren();
  });

  // L2-352 AC1–3
  it('keeps edits while checking, distinguishes unknown from ready and recovers from a failed check', async () => {
    const app = await renderApp('/settings', { factory: FACTORY });
    await app.node();
    await app.jobs();
    await app.peers([]);
    app.pending('/api/node/settings').forEach(r => r.flush({
      name: 'Studio', accepting: false, slots: 1, labels: [], agents: [{ name: 'claude' }],
    }));
    app.pending('/api/factory/join-code').forEach(r => r.flush({ joinCode: JOIN_CODE }));
    await app.stable();
    const drawer = dialogTitled('This computer')!;
    const status = () => text(drawer.querySelector('.agent-check__status'));
    expect(status()).toContain('unverified');
    type(control(drawer, 'Computer name'), 'Workshop');
    const check = () => buttonNamed(drawer, 'Check again').click();
    check();
    await app.stable();
    app.pending('/api/node/agents/probe', 'POST')[0].flush(null, { status: 503, statusText: 'Unavailable' });
    await app.stable();
    expect(text(drawer)).toContain('previous results');
    check();
    await app.stable();
    app.pending('/api/node/agents/probe', 'POST')[0].flush([
      { name: 'claude', installed: true, readiness: 'ready', setupProvider: 'claude' },
    ]);
    await app.stable();
    expect(status()).toBe('Ready');
    expect(text(drawer)).not.toContain('previous results');
    expect(control(drawer, 'Computer name').value).toBe('Workshop');
    expect(app.pending('/api/node/settings', 'PUT')).toHaveLength(0);
  });
});

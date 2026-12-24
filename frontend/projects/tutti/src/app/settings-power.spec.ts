// Traces to: L2-280 AC3, AC4, AC5, L2-279 AC5
import { TestBed } from '@angular/core/testing';
import { ToastService } from '@tutti/components';
import { NodeInfoStore } from './core/node-info';
import { buttonNamed, renderApp } from './testing/render-app';
import { FACTORY, JOIN_CODE } from './testing/fixtures';
import { control, dialogTitled, field, text, type } from './testing/dom';

const SETTINGS = {
  name: 'Studio Mac', accepting: true, slots: 1, kinds: ['spec'], labels: [], agents: [], stayAwake: true, stayAwakeAbove: 30,
};
const NODE = { nodeId: '11111111-1111-4111-8111-111111111111', name: 'Studio Mac', agents: [], capabilities: [] };

async function open(awake?: object, settings: object = SETTINGS) {
  const app = await renderApp('/settings', { factory: FACTORY });
  app.pending('/api/node').forEach((r) => r.flush({ ...NODE, awake }));
  await app.jobs();
  await app.peers([]);
  app.pending('/api/node/settings').forEach((r) => r.flush(settings));
  app.pending('/api/factory/join-code').forEach((r) => r.flush({ joinCode: JOIN_CODE }));
  await app.stable();
  const drawer = dialogTitled('This computer')!;
  const toggle = drawer.querySelector<HTMLButtonElement>('button[aria-label="Stay awake while work remains"]')!;
  return { app, drawer, toggle };
}

describe('Power in Settings', () => {
  afterEach(() => {
    TestBed.inject(ToastService).clear();
    document.body.replaceChildren();
  });

  it('says what sleep is held for, and saves only what changed', async () => {
    const { app, drawer } = await open({ held: true, jobs: 2, workflows: 1 });
    expect(text(drawer)).toContain('Holding sleep now for 2 running jobs and 1 workflow. The display can still turn off.');
    type(control(drawer, 'On battery, only above (%)'), '50');
    buttonNamed(drawer, 'Save').click();
    await app.stable();
    const body = app.pending('/api/node/settings', 'PUT')[0].request.body as Record<string, unknown>;
    expect(body['stayAwakeAbove']).toBe(50);
    expect('stayAwake' in body).toBe(false);
  });

  // L2-279 AC5
  it('shows the update that waits, its jobs and Update now', async () => {
    const { app, drawer } = await open();
    app.pending('/api/node');
    TestBed.inject(NodeInfoStore).node.update((n) => ({ ...n!, update: { version: '9.9.9', jobs: [{ jobId: 'j1', title: 'Export' }] } }));
    await app.stable();
    expect(text(drawer)).toContain('Update 9.9.9 waits for 1 job to finish.');
    expect(text(app.el)).toContain('An update is waiting for 1 job. New work goes to other computers until it is installed.');
    expect(drawer.querySelector('a[href="/jobs/j1"]')!.textContent).toBe('Export');
    buttonNamed(drawer, 'Update now').click();
    await app.stable();
    expect(app.pending('/api/node/update/now', 'POST')).toHaveLength(1);
  });

  it('hides the battery limit when the hold is off', async () => {
    const { app, drawer, toggle } = await open({ held: false, jobs: 1, workflows: 0, reason: 'battery', charge: 22 });
    expect(text(drawer)).toContain('Not holding sleep. The battery is at 22 %.');
    toggle.click();
    await app.stable();
    expect(text(drawer)).not.toContain('On battery');
    buttonNamed(drawer, 'Save').click();
    await app.stable();
    expect(app.pending('/api/node/settings', 'PUT')[0].request.body).toMatchObject({ stayAwake: false });
  });

  it('refuses a charge outside 5 to 100', async () => {
    const { app, drawer } = await open();
    type(control(drawer, 'On battery, only above (%)'), '3');
    buttonNamed(drawer, 'Save').click();
    await app.stable();
    expect(app.pending('/api/node/settings', 'PUT')).toEqual([]);
    expect(text(field(drawer, 'On battery, only above (%)').querySelector('.field__error'))).toBe('Enter a whole number from 5 to 100.');
  });
});

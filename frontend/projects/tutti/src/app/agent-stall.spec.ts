// Traces to: L2-273 AC4
import { TestBed } from '@angular/core/testing';
import { ToastService } from '@tutti/components';
import { buttonNamed, renderApp } from './testing/render-app';
import { FACTORY, JOIN_CODE, NODE } from './testing/fixtures';
import { control, dialogTitled, field, text, type } from './testing/dom';

const SETTINGS = { name: 'Studio Mac', accepting: false, slots: 2, kinds: ['review'], labels: [] };
const agent = (name: string, more = {}) => ({ name, defaultModel: null, timeoutSeconds: null, stallMinutes: 15, toolStallMinutes: 60, ...more });

async function open() {
  const app = await renderApp('/settings', { factory: FACTORY });
  await app.node({
    ...NODE,
    agents: [
      { name: 'claude', installed: true, reportsActivity: true },
      { name: 'copilot', installed: true },
    ],
  });
  await app.jobs();
  await app.peers([]);
  app.pending('/api/node/settings').forEach((r) => r.flush({ ...SETTINGS, agents: [agent('claude'), agent('copilot')] }));
  app.pending('/api/factory/join-code').forEach((r) => r.flush({ joinCode: JOIN_CODE }));
  await app.stable();
  const drawer = dialogTitled('This computer')!;
  const save = async () => {
    buttonNamed(drawer, 'Save').click();
    await app.stable();
    return app.pending('/api/node/settings', 'PUT')[0];
  };
  return { app, drawer, save };
}

describe('Restart after no activity, in Settings', () => {
  afterEach(() => {
    TestBed.inject(ToastService).clear();
    document.body.replaceChildren();
  });

  it('is offered only for agents that report activity, and saves only what changed', async () => {
    const { app, drawer, save } = await open();
    const toggles = [...drawer.querySelectorAll('button[role="switch"]')].map((s) => s.getAttribute('aria-label'));
    expect(toggles.filter((t) => t?.endsWith('no activity'))).toEqual(['Restart claude after no activity']);

    type(control(drawer, 'During a build or test (min)'), '90');
    await app.stable();
    const request = await save();
    expect(request.request.body.agents).toEqual([
      { name: 'claude', defaultModel: null, timeoutSeconds: null, toolStallMinutes: 90 },
      { name: 'copilot', defaultModel: null, timeoutSeconds: null },
    ]);
  });

  it('can be turned off, and refuses a limit that is not a whole number of minutes', async () => {
    const { app, drawer, save } = await open();
    type(control(drawer, 'No activity for (min)'), '0');
    await app.stable();
    expect(await save()).toBeUndefined();
    expect(text(field(drawer, 'No activity for (min)'))).toContain('Enter a whole number from 1 to 1,440.');

    drawer.querySelector<HTMLButtonElement>('[aria-label="Restart claude after no activity"]')!.click();
    await app.stable();
    expect((await save()).request.body.agents[0]).toEqual({ name: 'claude', defaultModel: null, timeoutSeconds: null, stallMinutes: 0 });
  });
});

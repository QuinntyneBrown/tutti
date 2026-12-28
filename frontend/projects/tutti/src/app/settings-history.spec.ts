// Traces to: L2-310 AC1
import { TestBed } from '@angular/core/testing';
import { ToastService } from '@tutti/components';
import { buttonNamed, renderApp } from './testing/render-app';
import { FACTORY, JOIN_CODE } from './testing/fixtures';
import { dialogTitled, text } from './testing/dom';

describe('Job history in Settings', () => {
  afterEach(() => {
    TestBed.inject(ToastService).clear();
    document.body.replaceChildren();
  });

  // L2-310 AC1
  it('confirms clearing all paired computers, cancels safely and retries a failed clear', async () => {
    const app = await renderApp('/settings', { factory: FACTORY });
    await app.node();
    await app.jobs();
    await app.peers([]);
    app.pending('/api/node/settings').forEach(r => r.flush({ name: 'Studio', accepting: false, slots: 1, labels: [], agents: [] }));
    app.pending('/api/factory/join-code').forEach(r => r.flush({ joinCode: JOIN_CODE }));
    await app.stable();
    const drawer = dialogTitled('This computer')!;
    const open = async () => {
      buttonNamed(drawer, 'Clear job history').click();
      await app.stable();
      return dialogTitled('Clear job history?')!;
    };
    const requests = () => app.pending('/api/node/job-history', 'DELETE');
    const first = await open();
    expect(text(first)).toContain('all paired computers');
    buttonNamed(first, 'Cancel').click();
    await app.stable();
    expect(requests()).toEqual([]);
    const dialog = await open();
    buttonNamed(dialog, 'Clear history').click();
    await app.stable();
    expect(buttonNamed(dialog, 'Clearing…').hasAttribute('disabled')).toBe(true);
    const pending = requests();
    expect(pending.length).toBe(1);
    pending[0].flush(null, { status: 503, statusText: 'Service Unavailable' });
    await app.stable();
    expect(text(dialog)).toContain('Try again');
    buttonNamed(dialog, 'Clear history').click();
    requests()[0].flush(null, { status: 204, statusText: 'No Content' });
    await app.stable();
    expect(dialogTitled('Clear job history?')).toBeNull();
    expect(text(drawer)).toContain('History cleared here');
    await app.jobs();
  });
});

// Acceptance test. Traces to L2-114, L2-055 and L2-056.
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';
import {
  WorkspaceSearch,
  type WorkspaceSearchProvider,
  type WorkspaceSearchResult,
} from '@tutti/components';

const job: WorkspaceSearchResult = { kind: 'object', id: 'job-42', name: 'Design CSV Invoice export' };
const note: WorkspaceSearchResult = {
  kind: 'annotation',
  id: 'note-8',
  objectId: job.id,
  text: 'Check the invoice totals before sending.',
};

@Component({
  imports: [WorkspaceSearch],
  templateUrl: './workspace-search.spec.host.html',
})
class Host {
  readonly search = vi.fn<WorkspaceSearchProvider>().mockResolvedValue([note, job]);
  readonly opened: WorkspaceSearchResult[] = [];
}

function pendingSearch() {
  let resolve!: (results: readonly WorkspaceSearchResult[]) => void;
  let reject!: (error: Error) => void;
  const promise = new Promise<readonly WorkspaceSearchResult[]>((ok, fail) => {
    resolve = ok;
    reject = fail;
  });
  return { promise, resolve, reject };
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
  const root: HTMLElement = fixture.nativeElement;
  const input = root.querySelector<HTMLInputElement>('tutti-text-field.search input')!;
  input.focus();
  const type = (text: string) => {
    input.value = text;
    input.dispatchEvent(new Event('input', { bubbles: true }));
    TestBed.tick();
  };
  const advance = async (ms = 250) => {
    await vi.advanceTimersByTimeAsync(ms);
    TestBed.tick();
  };
  const options = () => Array.from(root.querySelectorAll<HTMLElement>('[role="option"]'));
  const key = (key: string) => {
    const event = new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true });
    input.dispatchEvent(event);
    TestBed.tick();
    return event;
  };
  return { fixture, host: fixture.componentInstance, root, input, type, advance, options, key };
}

describe('WorkspaceSearch through @tutti/components', () => {
  afterEach(() => vi.useRealTimers());

  it('waits for a nonblank term and shows objects before annotations with literal matches', async () => {
    const { host, root, input, type, advance, options } = await render();
    expect(input.type).toBe('search');
    type('  ');
    await advance();
    expect(root.querySelector('[role="listbox"]')).toBeNull();
    type('inv');
    await advance(200);
    type(' invoice ');
    await advance(249);
    expect(host.search).not.toHaveBeenCalled();
    expect(root.querySelector('[role="status"]')?.textContent).toContain('Searching');
    await advance(1);
    expect(host.search).toHaveBeenCalledExactlyOnceWith('invoice', expect.any(AbortSignal));
    expect(root.querySelector('ul[tutti-list]')).toBeTruthy();
    const [object, annotation] = options();
    expect(object.textContent).toContain('Object');
    expect(annotation.textContent).toContain('Annotation');
    expect(annotation.textContent).toContain(job.id);
    expect(options().map(row => row.querySelector('mark')?.textContent)).toEqual(['Invoice', 'invoice']);
  });

  it('keeps focus on the combobox, clamps both ends and opens the exact annotation', async () => {
    const { host, root, input, type, advance, options, key } = await render();
    expect(input.getAttribute('role')).toBe('combobox');
    expect(input.getAttribute('aria-label')).toBe('Search objects and annotations');
    expect(input.getAttribute('aria-expanded')).toBe('false');
    type('invoice');
    await advance();
    expect(input.getAttribute('aria-expanded')).toBe('true');
    expect(input.getAttribute('aria-controls')).toBe(root.querySelector('[role="listbox"]')!.id);
    const active = () => options().find(row => row.getAttribute('aria-selected') === 'true');
    expect(active()).toBe(options()[0]);
    key('ArrowUp');
    expect(active()).toBe(options()[0]);
    key('ArrowDown');
    key('ArrowDown');
    expect(active()).toBe(options()[1]);
    expect(input.getAttribute('aria-activedescendant')).toBe(active()!.id);
    expect(document.activeElement).toBe(input);
    key('ArrowUp');
    expect(active()).toBe(options()[0]);
    key('ArrowDown');
    expect(key('Enter').defaultPrevented).toBe(true);
    expect(host.opened).toEqual([note]);
    expect(input.value).toBe('');
    expect(input.getAttribute('aria-expanded')).toBe('false');
    expect(input.hasAttribute('aria-activedescendant')).toBe(false);
    expect(options()).toHaveLength(0);
    key('Enter');
    expect(host.opened).toHaveLength(1);
  });

  it('keeps focus through pointer down and opens the clicked row even when another is active', async () => {
    const { host, input, type, advance, options, key } = await render();
    type('invoice');
    await advance();
    key('ArrowDown');
    const row = options()[0];
    const down = new MouseEvent('mousedown', { bubbles: true, cancelable: true });
    row.dispatchEvent(down);
    expect(down.defaultPrevented).toBe(true);
    expect(host.opened).toHaveLength(0);
    row.click();
    TestBed.tick();
    expect(host.opened).toEqual([job]);
    expect(input.value).toBe('');
    expect(document.activeElement).toBe(input);
  });

  it('dismisses without choosing on Escape or blur and searches again on focus or edit', async () => {
    const { host, root, input, type, advance, options, key } = await render();
    type('invoice');
    await advance();
    const composing = new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, isComposing: true });
    input.dispatchEvent(composing);
    expect(host.opened).toEqual([]);
    expect(key('Escape').defaultPrevented).toBe(true);
    expect(input.value).toBe('invoice');
    expect(options()).toHaveLength(0);
    key('Enter');
    expect(host.opened).toEqual([]);
    type('inv');
    await advance();
    expect(options()).toHaveLength(2);
    root.querySelector('button')!.focus();
    TestBed.tick();
    expect(input.value).toBe('inv');
    expect(options()).toHaveLength(0);
    input.focus();
    TestBed.tick();
    await advance();
    expect(options()).toHaveLength(2);
    expect(host.opened).toEqual([]);
  });

  it('ignores late successes and failures even when the same term is reused', async () => {
    const { host, type, input, advance, options, key, root } = await render();
    const first = pendingSearch();
    const second = pendingSearch();
    host.search.mockReturnValueOnce(first.promise).mockReturnValueOnce(second.promise)
      .mockResolvedValueOnce([note]);
    type('invoice');
    await advance();
    const signal = host.search.mock.calls[0][1];
    type('CSV');
    expect(signal.aborted).toBe(true);
    expect(options()).toHaveLength(0);
    await advance();
    type('invoice');
    await advance();
    first.resolve([job]);
    second.reject(new Error('obsolete'));
    await advance(0);
    expect(input.value).toBe('invoice');
    expect(root.textContent).not.toContain('failed');
    expect(options()).toHaveLength(1);
    expect(options()[0].textContent).toContain('Annotation');
    key('Enter');
    expect(host.opened[0]).toBe(note);
  });

  it.each(['clear', 'Escape', 'blur', 'destroy'])('cancels pending work on %s', async action => {
    const { fixture, host, input, type, advance, options, key } = await render();
    const request = pendingSearch();
    host.search.mockReturnValueOnce(request.promise);
    type('old');
    type('');
    await advance();
    expect(host.search).not.toHaveBeenCalled();
    type('invoice');
    await advance();
    const signal = host.search.mock.calls[0][1];
    switch (action) {
      case 'clear': type(''); break;
      case 'Escape': key('Escape'); break;
      case 'blur': input.blur(); break;
      case 'destroy': fixture.destroy(); break;
    }
    TestBed.tick();
    expect(signal.aborted).toBe(true);
    request.resolve([job]);
    await advance();
    expect(options()).toHaveLength(0);
    expect(host.opened).toEqual([]);
  });

  it('removes previous rows on edit and recovers from no matches and failure without leaking errors', async () => {
    const { host, root, type, key, advance, options } = await render();
    const status = () => root.querySelector('[role="status"]')!.textContent;
    host.search.mockResolvedValueOnce([job]).mockResolvedValueOnce([])
      .mockRejectedValueOnce(new Error('private details'));
    type('CSV');
    await advance();
    expect(options()).toHaveLength(1);
    type('payroll');
    expect(options()).toHaveLength(0);
    key('Enter');
    await advance();
    expect(status()).toContain('No matches');
    type('invoice');
    await advance();
    expect(status()).toContain('Search failed');
    expect(root.textContent).not.toContain('private details');
    key('Enter');
    expect(host.opened).toEqual([]);
    type('inv');
    await advance();
    expect(options()).toHaveLength(2);
    expect(status()).toContain('2 results');
  });

  it('renders markup and metacharacters as text, preserves case and marks only the first occurrence', async () => {
    const { host, root, type, advance, options } = await render();
    const name = '<img src=x> [A.*] and [a.*]';
    const text = 'İ <script> [a.*] </script>';
    host.search.mockResolvedValue([
      { kind: 'object', id: '<svg>', name },
      { kind: 'annotation', id: 'b', objectId: '<i>', text },
      { kind: 'annotation', id: 'c', objectId: 'other', text: 'Related note' },
    ]);
    type('[a.*]');
    await advance();
    expect(root.querySelector('img,script,i, .workspace-search__option svg')).toBeNull();
    expect(options()[0].textContent).toContain(name);
    expect(options()[1].textContent).toContain(text);
    expect(options()[1].textContent).toContain('<i>');
    expect(options()[2].textContent).toContain('Related note');
    expect(Array.from(root.querySelectorAll('mark'), mark => mark.textContent)).toEqual(['[A.*]', '[a.*]']);
  });
});

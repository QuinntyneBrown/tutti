// L2-233 AC1–4, L2-055 and L2-056 — public notebook fixture
import { TestBed } from '@angular/core/testing';
import { NotebookView, type NotebookData, type NotebookSnapshot } from '@tutti/components';

function setup() {
  const fixture = TestBed.createComponent(NotebookView);
  const root: HTMLElement = fixture.nativeElement;
  const book: NotebookData = {
    revision: 0,
    sections: [{ id: 's', name: 'Operations', pages: [{ id: 'p', name: 'Log', entries: [] }] }],
  };
  const snapshot: NotebookSnapshot = { label: 'Depth', capturedAt: 1000, text: '<img src=x>' };
  const writes: NotebookData[] = [];
  const set = (name: string, value: unknown) => {
    fixture.componentRef.setInput(name, value);
    fixture.detectChanges();
  };
  fixture.componentRef.setInput('book', book);
  fixture.componentRef.setInput('snapshot', snapshot);
  fixture.componentRef.setInput('now', () => 2000);
  fixture.componentInstance.committed.subscribe((value) => writes.push(value));
  set('save', async () => {});
  const flush = async () => {
    await fixture.whenStable();
    fixture.detectChanges();
  };
  const click = async (name: string) => {
    const button = [...root.querySelectorAll('button')].find((b) => b.textContent.trim() === name);
    expect(button, name).toBeDefined();
    button!.click();
    await flush();
  };
  const type = (value: string, selector = 'textarea') => {
    const field = root.querySelector<HTMLInputElement>(selector)!;
    field.value = value;
    field.dispatchEvent(new Event('input', { bubbles: true }));
    fixture.detectChanges();
    return field;
  };
  const key = async (key: string, shiftKey = false) => {
    root
      .querySelector('textarea')!
      .dispatchEvent(new KeyboardEvent('keydown', { key, shiftKey, bubbles: true }));
    await flush();
  };
  return { root, book, writes, snapshot, set, click, type, key, flush, fixture };
}

describe('NotebookView', () => {
  it('organizes empty books and clears deleted default destinations', async () => {
    const { click, set, type, writes } = setup();
    set('book', { revision: 1, sections: [] });
    for (const [action, name] of [
      ['Add section', 'Ops'],
      ['Add page', 'First'],
      ['Add page', 'Next'],
      ['Rename page', 'Last'],
    ]) {
      await click(action);
      type(name, 'input');
      await click('Save name');
    }
    await click('Earlier');
    await click('Set default');
    const latest = writes.at(-1)!;
    expect(latest.sections[0].pages[0].name).toBe('Last');
    expect(latest.defaultPageId).toBe(latest.sections[0].pages[0].id);
    await click('Delete page');
    await click('Confirm delete');
    expect(writes.at(-1)?.defaultPageId).toBeUndefined();
    await click('Delete section');
    await click('Confirm delete');
    expect(writes.at(-1)?.sections).toEqual([]);
  });

  it('captures literal fixed evidence, edits, cancels, searches and deletes', async () => {
    const { root, click, type, key, snapshot, writes, fixture, flush } = setup();
    type('<script>hello</script>');
    await click('Attach snapshot');
    snapshot.capturedAt = 9000;
    snapshot.text = 'live';
    await key('Enter', true);
    expect(writes).toHaveLength(0);
    await key('Enter');
    const opened: NotebookSnapshot[] = [];
    fixture.componentInstance.expanded.subscribe((value) => opened.push(value));
    root.querySelector('summary')!.click();
    await new Promise<void>((resolve) =>
      root.querySelector('details')!.addEventListener('toggle', () => resolve(), { once: true }),
    );
    await flush();
    expect(opened[0]).toEqual({ label: 'Depth', capturedAt: 1000, text: '<img src=x>' });
    expect(root.querySelector('img,script')).toBeNull();
    expect(root.textContent).toContain('<script>hello</script>');
    await click('Edit');
    type('discard');
    await key('Escape');
    expect(writes).toHaveLength(1);
    await click('Edit');
    type('Updated');
    await click('Save changes');
    expect(writes[1].sections[0].pages[0].entries[0]).toMatchObject({
      createdAt: 2000,
      text: 'Updated',
      snapshots: opened,
    });
    type('hidden', 'input');
    expect(root.querySelector('article')).toBeNull();
    type('', 'input');
    await click('Delete entry');
    await click('Confirm delete');
    expect(root.querySelector('article')).toBeNull();
  });

  it('retains a rejected draft and ignores a late completion after remote replacement', async () => {
    const { root, type, set, click, book, writes, flush } = setup();
    set('save', async () => {
      throw Error();
    });
    type('retry');
    await click('Save entry');
    expect(root.textContent).toContain('Save failed');
    expect(root.querySelector('textarea')!.value).toBe('retry');
    let finish!: () => void;
    set('save', () => new Promise<void>((resolve) => (finish = resolve)));
    await click('Save entry');
    const remote = structuredClone(book);
    remote.revision = 4;
    remote.sections[0].pages[0].entries.push({
      id: 'e',
      createdAt: 0,
      text: 'Remote',
      snapshots: [{ label: 'Lost', capturedAt: 0 }],
    });
    set('book', remote);
    finish();
    await flush();
    expect(writes).toEqual([]);
    expect(root.textContent).toContain('Remote');
    expect(root.textContent).toContain('Snapshot unavailable');
    expect(book.sections[0].pages[0].entries).toEqual([]);
  });

  it('retries against the same revision and never applies a draft to a remote replacement', async () => {
    const { root, type, set, click, writes } = setup();
    const bases: number[] = [];
    set('save', async (_next: NotebookData, base: number) => {
      bases.push(base);
      if (bases.length === 1) throw Error();
    });
    type('Original');
    await click('Save entry');
    await click('Save entry');
    expect(bases).toEqual([0, 0]);
    await click('Edit');
    type('Unsaved');
    const next = structuredClone(writes[0]);
    next.revision++;
    next.sections[0].pages[0].entries[0].text = 'Replaced';
    set('book', next);
    expect(root.querySelector('textarea')!.readOnly).toBe(true);
    expect(root.querySelector('textarea')!.value).toBe('Unsaved');
    await click('Cancel');
    expect(root.textContent).toContain('Replaced');
    expect(writes).toHaveLength(1);
  });
});

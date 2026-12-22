// L2-218 AC1–4, L2-055, L2-056
import { Component, input, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';
import { ObjectBrowser, type BrowseObject, type ObjectView } from '@tutti/components';

const destroyed = vi.fn();
@Component({ template: 'Done {{ object().label }}' })
class Report implements ObjectView {
  readonly object = input.required<BrowseObject>();
  ngOnDestroy() {
    destroyed();
  }
}

const items: BrowseObject[] = [
  { id: 'a', label: 'Archive', type: 'Folder', folder: true },
  { id: 'b', label: 'Build report', type: 'Document' },
  { id: 'c', label: 'job-42', type: 'Job' },
];

@Component({
  imports: [ObjectBrowser],
  template: `
    <tutti-object-browser
      [path]="path()"
      [load]="load"
      [views]="views"
      [presentation]="layout()"
      (presentationChange)="layout.set($event)"
      (navigate)="navigate($event)"
      (selected)="selected($event)"
    />
  `,
})
class Host {
  path = signal<readonly string[]>(['studio']);
  layout = signal<'cards' | 'list'>('cards');
  views = new Map([['Job', Report]]);
  load = vi.fn(async (_path: readonly string[], _signal: AbortSignal) => items);
  navigate = vi.fn();
  selected = vi.fn();
}

function setup() {
  destroyed.mockClear();
  const fixture = TestBed.createComponent(Host);
  const host = fixture.componentInstance;
  const root: HTMLElement = fixture.nativeElement;
  const settle = async () => {
    fixture.detectChanges();
    await fixture.whenStable();
  };
  const button = (text: string) =>
    Array.from(root.querySelectorAll('button')).find((b) => b.textContent.includes(text))!;
  return { fixture, host, root, settle, button };
}

it('ignores a late folder, distinguishes empty from failure and retries the active path', async () => {
  const { fixture, host, root, settle, button } = setup();
  let resolve!: (items: BrowseObject[]) => void;
  const late = new Promise<BrowseObject[]>((done) => (resolve = done));
  host.load.mockReturnValueOnce(late).mockResolvedValueOnce([]).mockRejectedValueOnce(Error());
  fixture.detectChanges();
  expect(root.textContent).toContain('Loading');
  host.path.set(['archive']);
  fixture.detectChanges();
  expect(host.load.mock.calls[0][1].aborted).toBe(true);
  resolve(items);
  await settle();
  expect(root.textContent).toContain('empty');
  expect(root.textContent).not.toContain('job-42');
  host.path.set(['studio']);
  await settle();
  button('Retry').click();
  await settle();
  button('Archive').click();
  expect(host.navigate).toHaveBeenCalledWith(['studio', 'a']);
  expect(host.load).toHaveBeenCalledTimes(4);
});

it('returns focus and selection, switches layouts and shows facts for an unknown type', async () => {
  const { root, host, settle, button } = setup();
  await settle();
  const card = button('Build report');
  card.focus();
  card.click();
  await settle();
  expect(host.selected).toHaveBeenCalledWith(items[1]);
  expect(root.querySelector('dl')?.textContent).toContain('Document');
  document.activeElement!.dispatchEvent(
    new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }),
  );
  await settle();
  expect(document.activeElement).toBe(card);
  button('List').click();
  await settle();
  expect(host.layout()).toBe('list');
  expect(button('Build report').matches('[tutti-list-item][aria-pressed=true]')).toBe(true);
  expect(host.load).toHaveBeenCalledTimes(1);
  expect(host.navigate).not.toHaveBeenCalled();
});

it('destroys a typed view on close, path replacement and teardown', async () => {
  const { fixture, root, host, settle, button } = setup();
  await settle();
  for (const action of ['close', 'navigate', 'destroy']) {
    button('job-42').click();
    await settle();
    expect(root.textContent).toContain('Done job-42');
    if (action === 'destroy') fixture.destroy();
    else {
      if (action === 'close')
        root.querySelector<HTMLButtonElement>('[aria-label="Close"]')!.click();
      else host.path.set(['other']);
      await settle();
      expect(root.querySelector('[role="dialog"]')).toBeNull();
    }
  }
  expect(destroyed).toHaveBeenCalledTimes(3);
});

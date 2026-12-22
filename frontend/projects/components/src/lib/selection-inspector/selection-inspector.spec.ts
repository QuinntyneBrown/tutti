// L2-221 AC1–4, L2-055 and L2-056
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';
import { SelectionInspector, InspectorItem, InspectorEdit } from '@tutti/components';

const reading: InspectorItem = {
  id: 'a',
  name: 'Latency',
  data: { kind: 'numeric', samples: [10, 12, 0], unit: 'ms' },
  properties: [{ term: 'Peer', value: 'Studio' }],
  elements: ['Worker'],
  sets: [{ id: 'load', label: 'Load', conditions: [{ id: 'slow', label: 'Slow' }] }],
};

@Component({
  imports: [SelectionInspector],
  templateUrl: './inspector-fixture.html',
  styleUrl: './inspector-fixture.scss',
})
class Host {
  item = signal<InspectorItem | null>(null);
  save = vi.fn((_edit: InspectorEdit) => Promise.resolve());
}

function setup() {
  const f = TestBed.createComponent(Host);
  const host = f.componentInstance;
  const root: HTMLElement = f.nativeElement;
  const show = (item: InspectorItem | null) => {
    host.item.set(item);
    f.detectChanges();
  };
  const get = (selector: string) => root.querySelector<HTMLElement>(selector)!;
  const type = (selector: string, text: string) => {
    const el = get(selector) as HTMLInputElement;
    el.value = text;
    el.dispatchEvent(new Event('input'));
    f.detectChanges();
    return el;
  };
  const settle = async () => {
    await f.whenStable();
    f.detectChanges();
  };
  show(null);
  return { host, root, show, get, type, settle };
}

it('renders only the latest selection and limits the trend to 30 samples', () => {
  const { root, show, get } = setup();
  expect(root.textContent).toContain('Select an item');
  show(reading);
  expect(get('dl').textContent).toContain('Studio');
  expect(get('ul').textContent).toContain('Worker');
  expect(root.textContent).toContain('0.00 ms');
  show({ ...reading, data: { kind: 'numeric', samples: Array(40).fill(2) } });
  expect(get('polyline').getAttribute('points')?.split(' ')).toHaveLength(30);
  show({ ...reading, data: { kind: 'numeric', samples: [] } });
  expect(root.textContent).toContain('—');
  show({
    id: 'b',
    name: 'Preview',
    data: { kind: 'image', src: 'preview.png', alt: 'Three peers' },
  });
  expect(get('img').getAttribute('alt')).toBe('Three peers');
  expect(root.textContent).not.toContain('Studio');
  show(null);
  expect(get('textarea')).toBeNull();
});

it('retains a tagged draft on refresh and rejection and clears it on success', async () => {
  const { host, show, get, type, settle } = setup();
  show(reading);
  const draft = type('textarea', '  Check  ');
  const tag = type('tutti-tag-input input', 'build');
  tag.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
  show({ ...reading, annotations: [{ text: 'Updated', tags: [] }] });
  host.save.mockRejectedValueOnce(new Error());
  get('.inspector__add').click();
  await settle();
  expect(host.save).toHaveBeenCalledWith({
    id: 'a',
    kind: 'annotation',
    text: 'Check',
    tags: ['build'],
  });
  expect(get('[role=alert]')).toBeTruthy();
  expect(draft.value).toContain('Check');
  get('.inspector__add').click();
  await settle();
  expect(draft.value).toBe('');
});

it('isolates pending writes and uncommitted tag input even after returning', async () => {
  const { host, show, get, type, settle } = setup();
  show(reading);
  let reject!: () => void;
  host.save.mockReturnValueOnce(new Promise<void>((_, r) => (reject = r)));
  type('textarea', 'Check');
  type('tutti-tag-input input', 'secret');
  get('.inspector__add').click();
  get('.inspector__add').click();
  expect(host.save).toHaveBeenCalledTimes(1);
  show({ id: 'b', name: 'Other' });
  expect((get('tutti-tag-input input') as HTMLInputElement).value).toBe('');
  show(reading);
  reject();
  await settle();
  expect(get('[role=alert]')).toBeNull();
  expect((get('textarea') as HTMLTextAreaElement).value).toBe('');
});

it('requests binding, enabling and per-condition tone changes without mutating the host', async () => {
  const { host, show, get, settle } = setup();
  show(reading);
  const select = get('select') as HTMLSelectElement;
  host.save.mockRejectedValueOnce(new Error());
  select.value = 'load';
  select.dispatchEvent(new Event('change', { bubbles: true }));
  await settle();
  expect(host.save).toHaveBeenLastCalledWith({ id: 'a', kind: 'bind', setId: 'load' });
  expect(select.value).toBe('');
  get('tutti-switch button').click();
  await settle();
  expect(host.save).toHaveBeenLastCalledWith({ id: 'a', kind: 'enable', enabled: true });
  show({
    ...reading,
    enabled: true,
    setId: 'load',
    styles: [{ conditionId: 'slow', border: 'danger' }],
  });
  get('[aria-label^="Slow Border"]').click();
  await settle();
  expect(host.save).toHaveBeenLastCalledWith({
    id: 'a',
    kind: 'style',
    setId: 'load',
    conditionId: 'slow',
    property: 'border',
    tone: 'inherit',
  });
  get('[aria-label^="Default Text"]').click();
  expect(host.save).toHaveBeenLastCalledWith(
    expect.objectContaining({ conditionId: null, property: 'text', tone: 'success' }),
  );
});

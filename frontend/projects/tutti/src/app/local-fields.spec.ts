// L2-214 AC1–4, L2-055, L2-056
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import {
  FormField,
  FormRow,
  TextField,
  SuggestionField,
  LocalDateTime,
  FileField,
  DestinationPicker,
  type DestinationNode,
} from '@tutti/components';

@Component({
  imports: [
    FormField,
    FormRow,
    TextField,
    SuggestionField,
    LocalDateTime,
    FileField,
    DestinationPicker,
  ],
  templateUrl: './local-fields.spec.host.html',
})
class Host {
  hosts = ['Studio', 'Workshop'];
  computer = signal('');
  start = signal('');
  name = signal<string | null>(null);
  path = signal<readonly string[]>([]);
  roots: DestinationNode[] = [
    {
      id: 'a',
      label: 'Studio',
      disabledReason: 'Read only',
      children: [{ id: 'reports', label: 'Reports' }],
    },
    { id: 'b', label: 'Public' },
  ];
}

function setup() {
  const fixture = TestBed.createComponent(Host);
  fixture.detectChanges();
  const root: HTMLElement = fixture.nativeElement;
  return { fixture, root, host: fixture.componentInstance };
}

it('keeps free text on dismissal and accepts a listed value or cleared local time', () => {
  const { root, host } = setup();
  const [locator, computer, start] = root.querySelectorAll('input');
  expect(locator.type).toBe('text');
  expect(computer.labels?.[0].textContent).toContain('Computer');
  expect(computer.getAttribute('aria-describedby')).toBeTruthy();
  function edit(input: HTMLInputElement, value: string) {
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }
  edit(computer, 'Other');
  computer.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
  expect(host.computer()).toBe('Other');
  edit(computer, computer.list!.options[1].value);
  expect(host.computer()).toBe('Workshop');
  expect(start.type).toBe('datetime-local');
  edit(start, '2026-12-22T09:30');
  expect(host.start()).toBe('2026-12-22T09:30');
  edit(start, '');
  expect(host.start()).toBe('');
});

it('reports only the filename and retains it on cancel until cleared', () => {
  const { root, host } = setup();
  const input = root.querySelector<HTMLInputElement>('input[type=file]')!;
  const files = [new File(['private'], 'plan.csv')];
  Object.defineProperty(input, 'files', { value: files });
  input.dispatchEvent(new Event('change'));
  expect(host.name()).toBe('plan.csv');
  input.dispatchEvent(new Event('cancel'));
  expect(host.name()).toBe('plan.csv');
  files.pop();
  input.dispatchEvent(new Event('change'));
  expect(host.name()).toBeNull();
});

it('rejects unavailable parents but lets the keyboard reach their children', async () => {
  const { fixture, root, host } = setup();
  const rows = () => root.querySelectorAll<HTMLElement>('[role=treeitem]');
  rows()[1].click();
  fixture.detectChanges();
  expect(host.path()).toEqual(['b']);
  const parent = rows()[0];
  expect(parent.textContent).toContain('Read only');
  parent.click();
  fixture.detectChanges();
  expect(host.path()).toEqual(['b']);
  expect(rows()[1].getAttribute('aria-selected')).toBe('true');
  const key = (el: HTMLElement, key: string) =>
    el.dispatchEvent(new KeyboardEvent('keydown', { key }));
  parent.focus();
  key(parent, 'ArrowRight');
  await fixture.whenStable();
  key(parent, 'ArrowDown');
  expect(document.activeElement).toBe(rows()[1]);
  key(rows()[1], 'Enter');
  expect(host.path()).toEqual(['a', 'reports']);
});

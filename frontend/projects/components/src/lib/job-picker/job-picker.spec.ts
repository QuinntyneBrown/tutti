// Traces to: L2-037 (dependencies: searchable job picker), L2-032, L2-325; the design system's Job picker page
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { JobPicker, type JobOption } from './job-picker';

@Component({
  imports: [JobPicker],
  templateUrl: './job-picker.spec.host.html',
})
class Host {
  readonly jobs = signal<JobOption[]>([
    { id: 'a1', title: 'Design CSV invoice export', status: 'Succeeded' },
    { id: 'b2', title: 'Implement CSV invoice export', status: 'Running' },
    { id: 'c3', title: 'Review PR #214', status: 'Queued' },
  ]);
  readonly picked = signal<readonly string[]>(['c3']);
  readonly disabled = signal(false);
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  document.body.appendChild(fixture.nativeElement);
  await fixture.whenStable();
  const box = fixture.nativeElement.querySelector('tutti-job-picker') as HTMLElement;
  const field = box.querySelector('input') as HTMLInputElement;
  const chips = () => Array.from(box.querySelectorAll('.job-picker__chip-label')).map((t) => t.textContent?.trim());
  const options = () => Array.from(box.querySelectorAll<HTMLElement>('[role="option"]'));
  const stable = () => fixture.whenStable();
  return { fixture, host: fixture.componentInstance, box, field, chips, options, stable };
}

const key = (field: HTMLInputElement, key: string) =>
  field.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }));
function type(field: HTMLInputElement, text: string) {
  field.value = text;
  field.dispatchEvent(new Event('input'));
}
const text = (e: Element | null | undefined) => e?.textContent?.replace(/\s+/g, ' ').trim() ?? '';

describe('JobPicker', () => {
  afterEach(() => document.body.replaceChildren());

  it('shows the picked jobs as chips by title, each with a named remove button, and a combobox', async () => {
    const { box, field, chips } = await render();
    expect(box.classList).toContain('job-picker');
    expect(chips()).toEqual(['Review PR #214']);
    expect(box.querySelector('.job-picker__remove')?.getAttribute('aria-label')).toBe('Remove Review PR #214');
    expect(field.getAttribute('role')).toBe('combobox');
    expect(field.getAttribute('aria-expanded')).toBe('false');
    expect(field.getAttribute('aria-autocomplete')).toBe('list');
    expect(field.placeholder).toBe('Search jobs by title');
  });

  it('lists the jobs whose title matches what is typed, not those already picked', async () => {
    const { field, options, stable } = await render();
    type(field, 'csv');
    await stable();
    expect(field.getAttribute('aria-expanded')).toBe('true');
    const listbox = document.getElementById(field.getAttribute('aria-controls')!)!;
    expect(listbox.getAttribute('role')).toBe('listbox');
    expect(options().map(text)).toEqual(['Design CSV invoice export Succeeded', 'Implement CSV invoice export Running']);

    type(field, 'review');
    await stable();
    expect(options()).toEqual([]);
    expect(text(listbox)).toBe('No matching jobs');
  });

  it('picks with the arrow keys and Enter, and clears the search', async () => {
    const { host, field, options, chips, stable } = await render();
    type(field, 'csv');
    await stable();
    key(field, 'ArrowDown');
    await stable();
    expect(field.getAttribute('aria-activedescendant')).toBe(options()[1].id);
    expect(options()[1].getAttribute('aria-selected')).toBe('true');
    key(field, 'Enter');
    await stable();
    expect(host.picked()).toEqual(['c3', 'b2']);
    expect(chips()).toEqual(['Review PR #214', 'Implement CSV invoice export']);
    expect(field.value).toBe('');
    expect(field.getAttribute('aria-expanded')).toBe('false');
  });

  it('picks with a click, closes on Escape and removes the last chip with Backspace', async () => {
    const { host, field, options, stable } = await render();
    type(field, 'design');
    await stable();
    options()[0].dispatchEvent(new MouseEvent('mousedown', { bubbles: true, cancelable: true }));
    await stable();
    expect(host.picked()).toEqual(['c3', 'a1']);

    type(field, 'csv');
    await stable();
    key(field, 'Escape');
    await stable();
    expect(field.getAttribute('aria-expanded')).toBe('false');

    type(field, '');
    key(field, 'Backspace');
    await stable();
    expect(host.picked()).toEqual(['c3']);
  });

  it('removes a chip with its button and disables everything when disabled', async () => {
    const { host, box, field, chips, stable } = await render();
    (box.querySelector('.job-picker__remove') as HTMLButtonElement).click();
    await stable();
    expect(host.picked()).toEqual([]);
    expect(chips()).toEqual([]);
    host.disabled.set(true);
    await stable();
    expect(box.classList).toContain('job-picker--disabled');
    expect(field.disabled).toBe(true);
  });

  it('renders Workflow and Job kind badges and matches by title or ID when mixed targets are offered', async () => {
    const { host, box, field, options, stable } = await render();
    host.jobs.set([
      { id: 'workflow:4b10a9e2-1111', title: 'Staging release', status: 'Paused', kind: 'workflow' },
      { id: '8e31b7a4-2222', title: 'Smoke test checkout', status: 'Running', kind: 'job' },
    ]);
    host.picked.set(['workflow:4b10a9e2-1111', 'workflow:deadbeef-9999']);
    await stable();

    const chipTexts = Array.from(box.querySelectorAll('.job-picker__chip')).map(text);
    expect(chipTexts).toEqual(['Staging release Workflow Paused', 'workflow deadbeef Workflow']);
    expect(box.querySelectorAll('.job-picker__chip-icon').length).toBe(2);

    // Search by raw ID substring matches the job option and renders Job kind badge.
    type(field, '8e31b7a4');
    await stable();
    expect(options().map(text)).toEqual(['Smoke test checkout Job Running']);

    type(field, 'nomatch');
    await stable();
    const listbox = document.getElementById(field.getAttribute('aria-controls')!)!;
    expect(text(listbox)).toBe('No matching jobs or workflows');
  });
});

// Traces to: L2-319 AC1 (Open full editor from New job dialog preserving draft state)
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';
import { JobDraftStore } from './core/job-draft-store';
import { JobsStore } from './core/jobs-store';
import { NewJobDialog } from './jobs/new-job-dialog/new-job-dialog';

describe('NewJobDialog full editor entry', () => {
  beforeEach(() => {
    localStorage.setItem('tutti.manualJobTitle', 'true');
    TestBed.configureTestingModule({
      imports: [NewJobDialog],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: JobsStore, useValue: { items: signal([]) } },
      ],
    });
    TestBed.inject(JobDraftStore).reset();
  });

  afterEach(() => {
    document.body.replaceChildren();
    localStorage.removeItem('tutti.manualJobTitle');
  });

  async function render() {
    const fixture = TestBed.createComponent(NewJobDialog);
    document.body.appendChild(fixture.nativeElement);
    fixture.componentRef.setInput('open', true);
    fixture.autoDetectChanges();
    await fixture.whenStable();
    return { fixture, el: fixture.nativeElement as HTMLElement, open: () => fixture.componentInstance.open() };
  }

  const text = (e: Element | null | undefined) => e?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  const field = (el: HTMLElement, label: string) =>
    [...el.querySelectorAll<HTMLElement>('tutti-form-field')].find((f) => text(f.querySelector('.field__label')).startsWith(label))!;
  const control = <T extends HTMLElement>(el: HTMLElement, label: string) =>
    field(el, label).querySelector<T>('input, textarea')!;
  const type = (input: HTMLInputElement | HTMLTextAreaElement, value: string) => {
    input.value = value;
    input.dispatchEvent(new Event('input'));
  };
  const button = (el: HTMLElement, name: string) =>
    [...el.querySelectorAll<HTMLButtonElement>('button')].find((b) => text(b) === name)!;

  it('opens the full-page job editor preserving unsaved draft state', async () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const { el, fixture, open } = await render();
    type(control(el, 'Title'), 'Full editor draft');
    type(control(el, 'Prompt'), 'Edit in Monaco.');
    const openBtn = button(el, 'Open full editor');
    expect(openBtn).toBeTruthy();
    openBtn.click();
    await fixture.whenStable();
    expect(open()).toBe(false);
    expect(navigate).toHaveBeenCalledWith(['/jobs/editor']);
    expect(TestBed.inject(JobDraftStore).value().title).toBe('Full editor draft');
    expect(TestBed.inject(JobDraftStore).value().prompt).toBe('Edit in Monaco.');
  });

  it('deep-links to the active template when opening the full editor from a saved template', async () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    TestBed.inject(JobDraftStore).update({ templateId: 'tpl-42', templateRevision: 2, title: 'Saved', prompt: 'Run' });
    const { el, fixture, open } = await render();
    button(el, 'Open full editor').click();
    await fixture.whenStable();
    expect(open()).toBe(false);
    expect(navigate).toHaveBeenCalledWith(['/jobs/editor', 'tpl-42']);
  });
});

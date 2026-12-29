// L2-325 AC7
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { JobDetail } from '../jobs/job-detail/job-detail';
import { NewJobDialog } from '../jobs/new-job-dialog/new-job-dialog';
import { EVENT_SOURCE } from '../core/realtime-events';
import { FakeEventSource } from '../testing/fake-event-source';
import { detail } from '../testing/fixtures';
import { text, field, type, control } from '../testing/dom';

const button = (el: HTMLElement, name: string) =>
  [...el.querySelectorAll('button')].find(b => text(b) === name || b.getAttribute('aria-label') === name)!;

describe('Job and workflow dependencies', () => {
  let http: HttpTestingController;
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]), provideHttpClient(), provideHttpClientTesting(),
        { provide: EVENT_SOURCE, useValue: (url: string) => new FakeEventSource(url) },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => {
    document.body.replaceChildren();
    localStorage.removeItem('tutti.manualJobTitle');
  });

  // L2-325 AC7
  it('queues a job after a whole workflow by ID and reports stale choices inline', async () => {
    localStorage.setItem('tutti.manualJobTitle', 'true');
    const fixture = TestBed.createComponent(NewJobDialog);
    const el: HTMLElement = fixture.nativeElement;
    document.body.appendChild(el);
    fixture.componentRef.setInput('open', true);
    fixture.autoDetectChanges();
    await fixture.whenStable();
    button(el, 'More options').click();
    await fixture.whenStable();
    const deps = field(el, 'Runs after');
    const search = deps.querySelector<HTMLInputElement>('input')!;
    search.focus();
    http.expectOne('/api/workflows?active=true').flush([
      { id: 'wf-123', title: 'Release', status: 'Blocked' },
      { id: 'wf-456', title: 'Private', localOnly: true, status: 'Running' },
    ]);
    type(search, 'wf-');
    await fixture.whenStable();
    expect(text(deps)).toContain('Release');
    expect(text(deps)).not.toContain('Private');
    search.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));
    await fixture.whenStable();
    expect(text(deps.querySelector('.job-picker__chip'))).toContain('Workflow Blocked');
    type(control(el, 'Title'), 'Check');
    type(control(el, 'Prompt'), 'Test');
    button(el, 'Queue job').click();
    await fixture.whenStable();
    const req = http.expectOne('/api/jobs');
    expect(req.request.body.dependsOnWorkflows).toEqual(['wf-123']);
    expect(req.request.body.dependsOn).toBeUndefined();
    req.flush({ code: 'invalid-dependency', title: 'Release failed' }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();
    expect(text(deps.querySelector('.field__error'))).toBe('Release failed');
  });

  it('links to upstream workflows and names the transitive cascade (L2-325)', async () => {
    const fixture = TestBed.createComponent(JobDetail);
    const el: HTMLElement = fixture.nativeElement;
    document.body.appendChild(el);
    fixture.componentRef.setInput('id', 'b2');
    fixture.autoDetectChanges();
    await fixture.whenStable();
    http.expectOne('/api/jobs/b2').flush(detail({
      runsAfter: [{ kind: 'workflow', id: 'w1', title: 'Build', status: 'Succeeded' }],
      waitingOnIt: [
        { kind: 'workflow', id: 'w2', title: 'Publish', status: 'Blocked' },
        { kind: 'job', id: 'j2', title: 'Announce', status: 'Blocked' },
      ],
    }));
    http.expectOne('/api/jobs/b2/events').flush([]);
    await fixture.whenStable();
    button(el, 'Cancel job').click();
    await fixture.whenStable();
    const dialog = () => document.querySelector('.dialog__panel[role="dialog"]');
    expect(text(el.querySelector('a[href="/workflows/w1"]'))).toContain('Build');
    expect(text(el.querySelector('a[href="/workflows/w2"]'))).toContain('Publish');
    expect(text(dialog())).toContain('Publish');
    expect(text(dialog())).toContain('Announce');
  });
});

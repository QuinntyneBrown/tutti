// Traces to: L2-275 AC1, AC3, AC5
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { control, dialogTitled, text, type } from '../../testing/dom';
import { buttonNamed } from '../../testing/render-app';
import { WorkflowNotices } from '../workflow-notices/workflow-notices';

const PLAN = {
  steps: [
    { jobId: 'a', title: 'Add the export', prompt: 'Add it.', state: 'failed', cause: 'agent-error', summary: 'It crashed.' },
    { jobId: 'b', title: 'Old check', prompt: 'Check.', state: 'cancelled', cause: 'cancelled' },
  ],
  blocked: [
    { title: 'Review', by: ['a'] },
    { title: 'Test', by: ['a'] },
    { title: 'Release', by: ['a', 'b'] },
  ],
};

async function open() {
  TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
  const fixture = TestBed.createComponent(WorkflowNotices);
  fixture.componentRef.setInput('runId', 'r1');
  let changed = 0;
  fixture.componentInstance.changed.subscribe(() => changed++);
  document.body.append(fixture.nativeElement);
  const stable = async () => {
    // An open request keeps the fixture unstable, so this gives it time instead.
    for (let i = 0; i < 3; i++) {
      await new Promise((resolve) => setTimeout(resolve));
      fixture.detectChanges();
    }
  };
  fixture.detectChanges();
  const http = TestBed.inject(HttpTestingController);
  http.expectOne('/api/workflows/r1/notices').flush([
    { kind: 'failed', step: 'Add the export', cause: 'agent-error', attempts: 3, jobs: 4 },
  ]);
  await stable();
  const notice = text(fixture.nativeElement.querySelector('tutti-inline-message'));
  buttonNamed(fixture.nativeElement, 'Resume run').click();
  await stable();
  http.expectOne('/api/workflows/r1/resume').flush(PLAN);
  await stable();
  return { http, stable, notice, dialog: dialogTitled('Resume run')!, changes: () => changed };
}

describe('Resume a failed run', () => {
  afterEach(() => document.body.replaceChildren());

  it('names what failed and runs the chosen steps with an edited prompt', async () => {
    const { http, stable, notice, dialog, changes } = await open();
    expect(notice).toBe(
      'Failed at Add the export. Agent error after 3 attempts. 4 steps were cancelled because of it. Resume run',
    );
    const boxes = [...dialog.querySelectorAll<HTMLInputElement>('input[type=checkbox]')];
    expect(boxes.map((b) => b.checked)).toEqual([true, false]);
    expect(text(dialog)).toContain('You cancelled this step');
    expect(text(dialog)).toContain('2 steps cancelled because of these will run again.');
    boxes[1].click();
    await stable();
    expect(text(dialog)).toContain('3 steps cancelled because of these will run again.');
    boxes[1].click();
    type(control(dialog, 'Prompt'), 'Add it with care.');
    await stable();
    buttonNamed(dialog, 'Resume run').click();
    await stable();
    expect(text(dialog)).toContain('Resuming…');
    const request = http.expectOne({ method: 'POST', url: '/api/workflows/r1/resume' });
    expect(request.request.body).toEqual({ steps: [{ jobId: 'a', prompt: 'Add it with care.' }] });
    request.flush({});
    await stable();
    expect(changes()).toBe(1);
  });

  it('stays open and says so when the run could not be resumed', async () => {
    const { http, stable, dialog, changes } = await open();
    buttonNamed(dialog, 'Resume run').click();
    await stable();
    http
      .expectOne({ method: 'POST', url: '/api/workflows/r1/resume' })
      .flush(null, { status: 500, statusText: 'x' });
    await stable();
    expect(text(dialog)).toContain('Couldn’t resume the run. Try again.');
    expect(changes()).toBe(0);
  });
});

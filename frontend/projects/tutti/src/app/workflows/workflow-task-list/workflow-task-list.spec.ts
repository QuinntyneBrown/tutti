// Traces to: L2-277 AC2, AC3
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { text } from '../../testing/dom';
import { buttonNamed } from '../../testing/render-app';
import type { WorkflowTaskBatch } from '../workflow';
import { WorkflowTaskList } from './workflow-task-list';

describe('Tasks that need the owner', () => {
  it('can be released while others run, and automatic releases are listed', () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    const batch: WorkflowTaskBatch = {
      parentId: 'p',
      cardId: 1,
      state: 'Queued',
      tasks: [{ title: 'Issue 5', kind: 'implement', prompt: '', jobId: 'j', status: 'Running' }],
      held: [{ title: 'Retry 3 · Issue 4', kind: 'implement', prompt: 'Handle the boundary.' }],
      releases: [
        { what: 'first', by: 'policy', at: '2026-12-24T22:00:00Z' },
        { what: 'round', by: 'policy', at: '2026-12-24T23:00:00Z', task: 'Issue 5' },
        { what: 'round', by: 'owner', at: '2026-12-24T23:10:00Z', task: 'Issue 6' },
      ],
    };
    const fixture = TestBed.createComponent(WorkflowTaskList);
    fixture.componentRef.setInput('batch', batch);
    fixture.componentRef.setInput('runId', 'r');
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    expect(text(root)).toContain('Handle the boundary.');
    expect(text(root)).toContain('Issue 5');
    expect(text(root)).not.toContain('Dismiss');
    expect(text(root)).toContain('Released automatically: first task list, 1 correction round');
    buttonNamed(root, 'Queue 1 job').click();
    TestBed.inject(HttpTestingController)
      .expectOne({ method: 'POST', url: '/api/workflows/r/tasks/1/approve' })
      .flush(null);
  });
});

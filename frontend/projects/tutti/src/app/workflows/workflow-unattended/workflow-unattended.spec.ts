// Traces to: L2-278 AC6, L2-277 AC1, L2-281 AC1
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { text } from '../../testing/dom';
import { newCard, type WorkflowCard, type WorkflowPolicy } from '../workflow';
import { WorkflowUnattended } from './workflow-unattended';

const reviewed: WorkflowCard = {
  ...newCard(1),
  generation: 'review',
  prompt: '@issue-graph\n@quality-gate\nPlan.',
};

function show(cards = [reviewed], policy?: WorkflowPolicy) {
  TestBed.resetTestingModule().configureTestingModule({
    providers: [provideHttpClient(), provideHttpClientTesting()],
  });
  const fixture = TestBed.createComponent(WorkflowUnattended);
  fixture.componentRef.setInput('cards', cards);
  fixture.componentRef.setInput('policy', policy);
  const changes: (WorkflowPolicy | undefined)[] = [];
  fixture.componentInstance.changed.subscribe((p) => changes.push(p));
  fixture.detectChanges();
  const root = fixture.nativeElement as HTMLElement;
  const box = (label: string) =>
    [...root.querySelectorAll('label')].find((l) => text(l).startsWith(label))!.querySelector('input')!;
  return { root, changes, box, fixture };
}

describe('Unattended run settings', () => {
  it('offers merging only for a reviewed list, off at first', () => {
    expect(text(show([newCard(1)]).root)).not.toContain('Merge into');
    const { box, changes, fixture } = show();
    const merge = box('Merge into the target branch');
    expect(merge.checked).toBe(false);
    merge.click();
    expect(changes).toEqual([{ integrate: true }]);
    fixture.componentRef.setInput('policy', { integrate: true });
    fixture.detectChanges();
    merge.click();
    expect(changes.at(-1)).toBeUndefined();
  });

  it('releases reviews only as chosen, and the final check only with merging', () => {
    const { box, changes, fixture } = show();
    expect(box('Final verification').disabled).toBe(true);
    box('First task list').click();
    expect(changes).toEqual([{ release: { first: true } }]);
    fixture.componentRef.setInput('policy', { integrate: true, release: { first: true, final: true } });
    fixture.detectChanges();
    expect(box('Final verification').checked).toBe(true);
    box('Merge into the target branch').click();
    expect(changes.at(-1)).toEqual({ release: { first: true } });
  });

  it('sends emails only as chosen, with a time that the node accepts', () => {
    const { box, changes, fixture, root } = show([newCard(1)]);
    expect(root.querySelector('app-workflow-email-settings')).toBeNull();
    box('Fails').click();
    expect(changes).toEqual([{ email: { failed: true } }]);
    fixture.componentRef.setInput('policy', { email: { failed: true } });
    fixture.detectChanges();
    expect(root.querySelector('app-workflow-email-settings')).not.toBeNull();
    box('Makes no progress').click();
    expect(changes.at(-1)).toEqual({ email: { failed: true, stalled: 60 } });
    fixture.componentRef.setInput('policy', { email: { stalled: 60 } });
    fixture.detectChanges();
    const minutes = root.querySelector<HTMLInputElement>('[aria-label="Email me when a run"] input[type=number]')!;
    const type = (value: string) => {
      minutes.value = value;
      minutes.dispatchEvent(new Event('input'));
    };
    type('');
    expect(changes).toHaveLength(2);
    type('3');
    expect(changes.at(-1)).toEqual({ email: { stalled: 3 } });
    fixture.componentRef.setInput('policy', { email: { stalled: 3 } });
    fixture.detectChanges();
    expect(text(root)).toContain('Enter 5 to 1440 minutes.');
  });

  it('offers only the first release for a list without reviews', () => {
    const { root } = show([{ ...newCard(1), generation: 'review' }]);
    expect(text(root)).toContain('First task list');
    expect(text(root)).not.toContain('Extra correction rounds');
    expect(text(root)).not.toContain('Merge into');
  });

  it('finds a reviewed list in a nested workflow', () => {
    const nested: WorkflowCard = { ...newCard(1), kind: 'workflow', workflow: { title: 'Inner', cards: [reviewed] } };
    expect(show([nested]).root.querySelector('details')).not.toBeNull();
  });
});

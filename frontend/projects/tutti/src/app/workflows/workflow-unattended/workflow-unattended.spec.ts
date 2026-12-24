// Traces to: L2-278 AC6, L2-277 AC1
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
    expect(show([newCard(1)]).root.querySelector('details')).toBeNull();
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

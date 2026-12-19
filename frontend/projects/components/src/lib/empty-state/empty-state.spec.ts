// Traces to: L2-040 (Jobs panel: no jobs yet, no jobs match, couldn't load), design system empty state
// page (title, muted text, one action; left-aligned in panels; error uses role alert).
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { EmptyState, EmptyStateLayout } from './empty-state';
import type { IconName } from '../icon/icon';

@Component({ imports: [EmptyState], templateUrl: './empty-state.spec.host.html' })
class Host {
  readonly heading = signal('No jobs yet');
  readonly text = signal<string | undefined>('Queue a spec, design, implement, test or review job.');
  readonly layout = signal<EmptyStateLayout>('start');
  readonly compact = signal(false);
  readonly error = signal(false);
  readonly icon = signal<IconName | undefined>(undefined);
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  return { fixture, host: fixture.componentInstance, el: fixture.nativeElement.querySelector('tutti-empty-state') as HTMLElement };
}

describe('EmptyState', () => {
  it('shows the title, text and action, left-aligned for panels', async () => {
    const { el } = await render();
    expect(el.classList).toContain('empty');
    expect(el.classList).toContain('empty--start');
    expect(el.querySelector('.empty__title')!.textContent).toContain('No jobs yet');
    expect(el.querySelector('.empty__text')!.textContent).toContain('Queue a spec');
    expect(el.querySelector('.empty__actions .new-job')).not.toBeNull();
    expect(el.querySelector('.empty__icon')).toBeNull();
    expect(el.hasAttribute('role')).toBe(false);
  });

  it('has centred and compact layouts and an optional icon tile', async () => {
    const { el, host, fixture } = await render();
    host.layout.set('center');
    host.compact.set(true);
    host.icon.set('info');
    host.text.set(undefined);
    await fixture.whenStable();
    expect(el.classList).not.toContain('empty--start');
    expect(el.classList).toContain('empty--compact');
    expect(el.querySelector('.empty__icon tutti-icon')).not.toBeNull();
    expect(el.querySelector('.empty__text')).toBeNull();
  });

  it('is an alert when it reports an error', async () => {
    const { el, host, fixture } = await render();
    host.heading.set("Couldn't load jobs");
    host.error.set(true);
    await fixture.whenStable();
    expect(el.getAttribute('role')).toBe('alert');
  });
});

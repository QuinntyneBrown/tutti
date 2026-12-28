// Traces to: L2-313, L2-301
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { TabletWork } from './tablet/tablet-work';
import { TabletWorkflows } from './tablet/tablet-workflows/tablet-workflows';

const TEMPLATES = [
  { id: 'tpl-plain', name: 'Invoice export', title: 'Invoice export', count: 2, hasPauses: false, hasWorkflows: false },
  { id: 'tpl-param', name: 'Release build', title: 'Release build', count: 1, hasPauses: false, hasWorkflows: false },
];

describe('TabletWorkflows model tier (L2-313)', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [TabletWorkflows],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        {
          provide: TabletWork,
          useValue: {
            workflowsState: signal('ready'),
            needsYou: signal([]),
            runningRuns: signal([]),
            recentRuns: signal([]),
            templates: signal(TEMPLATES),
            poll: vi.fn(),
            retry: vi.fn(),
          },
        },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    document.body.replaceChildren();
  });

  async function render() {
    const fixture = TestBed.createComponent(TabletWorkflows);
    document.body.appendChild(fixture.nativeElement);
    fixture.componentRef.setInput('show', 'start');
    fixture.autoDetectChanges();
    await fixture.whenStable();
    return { fixture, el: fixture.nativeElement as HTMLElement };
  }

  const text = (e: Element | null | undefined) => e?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  const radio = (group: Element, label: string) =>
    [...group.querySelectorAll<HTMLButtonElement>('[role="radio"]')].find((b) => text(b) === label)!;
  const button = (el: HTMLElement, label: string) =>
    [...el.querySelectorAll<HTMLButtonElement>('button')].find((b) => text(b) === label)!;

  it('initializes Model tier from template in Start confirm and overrides for that run without mutating template', async () => {
    const { el, fixture } = await render();
    const card = [...el.querySelectorAll<HTMLButtonElement>('button')].find((b) =>
      text(b).includes('Invoice export'),
    )!;
    card.click();
    await fixture.whenStable();

    const template = {
      id: 'tpl-plain',
      revision: 1,
      definition: {
        title: 'Invoice export',
        modelTier: 'deep-work' as const,
        cards: [{ id: 1, x: 40, y: 60, title: 'Export', prompt: 'Export CSV', after: [] }],
      },
    };
    http.expectOne('/api/workflows/templates/tpl-plain').flush(template);
    await fixture.whenStable();
    fixture.detectChanges();
    await fixture.whenStable();

    const tierGroup = el.querySelector('[role="radiogroup"][aria-label="Model tier"]')!;
    expect(tierGroup).not.toBeNull();
    expect(text(tierGroup.querySelector('[aria-checked="true"]'))).toBe('Deep Work');

    // Override to Frontier and start.
    radio(tierGroup, 'Frontier').click();
    await fixture.whenStable();
    button(el, 'Start').click();
    await fixture.whenStable();

    const post = http.expectOne('/api/workflows');
    expect(post.request.body.definition.modelTier).toBe('frontier');
    // Original template definition is never mutated.
    expect(template.definition.modelTier).toBe('deep-work');
    post.flush({ id: 'run-tab-1', status: 'Queued', definition: post.request.body.definition, jobs: [], createdAt: '' });
    await fixture.whenStable();
  });

  it('shows Model tier tiles in the parameter dialog and sends the overridden tier with parameter values', async () => {
    const { el, fixture } = await render();
    const card = [...el.querySelectorAll<HTMLButtonElement>('button')].find((b) =>
      text(b).includes('Release build'),
    )!;
    card.click();
    await fixture.whenStable();

    http.expectOne('/api/workflows/templates/tpl-param').flush({
      id: 'tpl-param',
      revision: 1,
      definition: {
        title: 'Release build',
        parameters: [{ name: 'version', defaultValue: '2.0' }],
        cards: [{ id: 1, x: 40, y: 60, title: 'Ship', prompt: 'Release {{version}}', after: [] }],
      },
    });
    await fixture.whenStable();
    fixture.detectChanges();
    await fixture.whenStable();

    const tierGroup = el.querySelector('[role="radiogroup"][aria-label="Model tier"]')!;
    expect(tierGroup).not.toBeNull();
    expect(text(tierGroup.querySelector('[aria-checked="true"]'))).toBe('Default');

    radio(tierGroup, 'Fast').click();
    await fixture.whenStable();
    button(el, 'Start run').click();
    await fixture.whenStable();

    const post = http.expectOne('/api/workflows');
    expect(post.request.body.definition.modelTier).toBe('fast');
    expect(post.request.body.values).toEqual([{ name: 'version', value: '2.0', cardId: undefined }]);
    post.flush({ id: 'run-tab-2', status: 'Queued', definition: post.request.body.definition, jobs: [], createdAt: '' });
    await fixture.whenStable();
  });
});

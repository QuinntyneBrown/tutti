// L2-090 AC2, AC3. Graph operations and the on-device request.
import { JobMetadataGenerator } from '../core/job-metadata-generator';
import {
  arrange,
  cardType,
  checkLink,
  hasLoop,
  nestedDepth,
  newCard,
  totalNestedCards,
  type WorkflowCard,
  type WorkflowDefinition,
} from './workflow';
import {
  nestedParameters,
  parameterGroups,
  parameterProblem,
  parameterUsage,
  renameWorkflowBindings,
  resolveBindings,
  stepName,
} from './parameters';

describe('nested workflow helpers', () => {
  const child: WorkflowDefinition = {
    title: 'Pause for Review',
    parameters: [{ name: 'Issue' }, { name: 'Env', defaultValue: 'staging' }],
    cards: [
      { id: 1, kind: 'review', title: 'Check', prompt: 'Check {{Issue}}', after: [], x: 40, y: 60 },
      { id: 2, kind: 'pause', title: 'Pause 2', prompt: 'Act on {{Issue}}', after: [1], x: 348, y: 60 },
    ],
  };

  it('tracks type, depth, total cards and nested loops', () => {
    const wfCard: WorkflowCard = {
      id: 2,
      kind: 'workflow',
      title: 'Pause for Review',
      prompt: '',
      after: [1],
      x: 348,
      y: 60,
      workflow: child,
      workflowValues: [{ name: 'Issue', value: '{{release}}' }],
    };
    expect(cardType(wfCard)).toBe('workflow');
    expect(stepName(wfCard)).toBe('Workflow 2');
    expect(nestedDepth({ title: 'Parent', cards: [newCard(1), wfCard] })).toBe(1);
    expect(totalNestedCards([newCard(1), wfCard])).toBe(4);
    expect(hasLoop(child)).toBe(false);
    expect(
      hasLoop({
        title: 'Looping',
        cards: [{ ...newCard(1), loop: { interval: 'every hour', seconds: 3600, scope: 'branch' } }],
      }),
    ).toBe(true);
  });

  it('validates, renames, excerpts and resolves parent parameters bound into nested workflows', () => {
    const wfCard: WorkflowCard = {
      id: 2,
      kind: 'workflow',
      title: 'Pause for Review',
      prompt: '',
      after: [],
      x: 40,
      y: 60,
      workflow: child,
      workflowValues: [{ name: 'Issue', value: 'Fix {{release}}' }],
    };
    expect(nestedParameters(child)).toEqual([
      { name: 'Issue', defaultValue: undefined, scope: 'Workflow' },
      { name: 'Env', defaultValue: 'staging', scope: 'Workflow' },
    ]);
    const shared = [{ name: 'release', defaultValue: 'v1' }];
    expect(parameterProblem(parameterGroups(shared, [wfCard]), [wfCard])).toBeUndefined();
    expect(parameterUsage([wfCard], 'release')).toEqual([
      { scope: 'Workflow 2 · Issue', excerpt: 'Fix {{release}}' },
    ]);
    expect(renameWorkflowBindings(wfCard, { from: 'release', to: 'version' })).toEqual([
      { name: 'Issue', value: 'Fix {{version}}' },
    ]);
    expect(resolveBindings([wfCard], [{ name: 'release', value: 'v2' }]).prompts).toEqual([
      'Pause for Review\nIssue = Fix v2',
    ]);
  });
});

describe('workflow graph', () => {
  const cards = [newCard(1), { ...newCard(2), after: [1] }, { ...newCard(3), after: [2] }];

  it('checks transitive links before adding a dependency', () => {
    expect(checkLink(cards, 3, 1)).toContain('cycle');
    expect(checkLink(cards, 1, 1)).toContain('cycle');
    expect(checkLink(cards, 1, 2)).toContain('already');
    expect(checkLink(cards, 1, 3)).toBe('');
  });

  it('arranges by dependency order independently of the order cards were added', () => {
    const [last, middle, first] = arrange([...cards].reverse());
    expect(first.x).toBeLessThan(middle.x);
    expect(middle.x).toBeLessThan(last.x);
    expect(last.after).toEqual([2]);
    expect(cards[2].x).toBe(cards[0].x);
  });
});

describe('workflow generation', () => {
  afterEach(() => vi.unstubAllGlobals());

  it.each([
    [true, false, ['jobs'], ['kind']],
    [false, true, ['title', 'jobs'], ['title']],
  ] as const)('honors manual title %s and kind %s', async (title, kind, fields, jobFields) => {
    const session = {
      prompt: vi.fn().mockResolvedValue(
        JSON.stringify({
          title: 'Invoice workflow',
          jobs: [{ title: 'Check invoices', kind: 'review' }],
        }),
      ),
      destroy: vi.fn(),
    };
    vi.stubGlobal('LanguageModel', {
      availability: async () => 'available',
      create: async () => session,
    });
    const generator = new JobMetadataGenerator();
    generator.manualTitle.set(title);
    generator.manualKind.set(kind);
    await generator.check();
    const generated = await generator.workflow(['Audit invoice totals']);
    const schema = session.prompt.mock.calls[0][1].responseConstraint;
    expect(schema.required).toEqual(fields);
    expect(schema.properties.jobs.items.required).toEqual(jobFields);
    expect(generated.title).toBe(title ? undefined : 'Invoice workflow');
    expect(generated.jobs[0].title).toBe(title ? undefined : 'Check invoices');
    expect(generated.jobs[0].kind).toBe(kind ? undefined : 'review');
    expect(session.prompt).toHaveBeenCalledOnce();
    expect(session.destroy).toHaveBeenCalledOnce();
  });

  it('retains valid task metadata and reports both sources when the overall title is missing', async () => {
    const session = {
      prompt: async () => JSON.stringify({ jobs: [{ title: 'Review ledger', kind: 'review' }] }),
      destroy: vi.fn(),
    };
    vi.stubGlobal('LanguageModel', {
      availability: async () => 'available',
      create: async () => session,
    });
    const generator = new JobMetadataGenerator();
    await generator.check();
    expect(await generator.workflow(['Check changes'])).toMatchObject({
      title: 'Check changes',
      source: 'Prompt API + local fallback',
      jobs: [{ title: 'Review ledger', kind: 'review' }],
    });
  });
});

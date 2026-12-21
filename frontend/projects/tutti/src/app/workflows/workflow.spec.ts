// L2-090 AC2, AC3. Graph operations and the on-device request.
import { JobMetadataGenerator } from '../core/job-metadata-generator';
import { arrange, checkLink, newCard } from './workflow';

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

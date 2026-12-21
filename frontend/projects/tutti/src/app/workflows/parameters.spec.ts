// L2-094 AC2, AC5. Authoring and scope checks before a save or run.
import { resolvePrompts, parameterGroups, parameterProblem, parameterTokens } from './parameters';
import { newCard } from './workflow';

describe('workflow parameters', () => {
  const shared = [{ name: 'project', defaultValue: 'Tutti' }];
  const one = {
    ...newCard(1),
    prompt: 'Test {{project}} in {{ job.project }}',
    parameters: [{ name: 'project' }],
  };
  const two = { ...newCard(4), prompt: 'Title {{project}}' };

  it('keeps same-name parameters independent, in editor order, omitting empty scopes', () => {
    const groups = parameterGroups(shared, [two, one]);
    expect(groups).toEqual([
      { label: 'Workflow', fields: [{ name: 'project', value: 'Tutti' }] },
      { label: 'Job 1', cardId: 1, fields: [{ name: 'project', value: '', cardId: 1 }] },
    ]);
    expect(parameterProblem(groups, [two, one])).toBeUndefined();
    expect(parameterTokens(shared, one.parameters)).toEqual(['project', 'job.project']);
    expect(parameterTokens(shared)).toEqual(['project']);
  });

  it('recognizes a duplicate only in its own scope', () => {
    const bad = {
      ...one,
      parameters: [...one.parameters, { name: 'Project' }, { name: 'project' }],
    };
    expect(parameterProblem(parameterGroups(shared, [bad]), [bad])).toMatchObject({
      cardId: 1,
      index: 2,
    });
    expect(parameterTokens(shared, bad.parameters)).toEqual([
      'project',
      'job.project',
      'job.Project',
    ]);
  });

  it.each(['', '9', 'a.b', 'a b', 'abc\n', 'a'.repeat(65)])('rejects %j as a name', (name) => {
    expect(parameterProblem(parameterGroups([{ name }], [two]), [two])).toMatchObject({ index: 0 });
    expect(parameterTokens([{ name }])).toEqual([]);
  });

  it('checks only declared references and leaves ordinary prompts alone', () => {
    const invalid = { ...two, prompt: '{{job.project}}' };
    expect(parameterProblem([], [invalid])).toBeUndefined();
    expect(parameterProblem(parameterGroups(shared, [one, invalid]), [one, invalid])).toEqual({
      message: 'Unknown parameter “job.project”.',
      cardId: 4,
    });
    const fields = [{ name: '_a-' + 'x'.repeat(61) }];
    const card = { ...two, prompt: '{{' + fields[0].name + '}}' };
    expect(parameterProblem(parameterGroups(fields, [card]), [card])).toBeUndefined();
  });
});

describe('launch preview', () => {
  const card = {
    ...newCard(4),
    prompt: '{{a}} / {{job.a}} / {{ a }}',
    parameters: [{ name: 'a', defaultValue: 'Local' }],
  };
  const shared = [{ name: 'a', defaultValue: '$1 {{job.a}}' }];

  it('uses the original references once and leaves unmatched inputs for the preview', () => {
    const other = { ...newCard(6), prompt: '{{job.a}}', parameters: [{ name: 'a' }] };
    const cards = [card, other];
    expect(resolvePrompts(cards, parameterGroups(shared, cards))).toEqual({
      prompts: ['$1 {{job.a}} / Local / $1 {{job.a}}', '{{job.a}}'],
    });
  });

  it('treats names as data and respects case', () => {
    const fields = [
      { name: 'constructor', defaultValue: 'abc' },
      { name: '__proto__', defaultValue: 'xyz' },
      { name: 'Constructor', defaultValue: 'Case' },
    ];
    const cards = [{ ...card, prompt: '{{constructor}} {{__proto__}} {{Constructor}}' }];
    expect(resolvePrompts(cards, parameterGroups(fields, cards)).prompts).toEqual(['abc xyz Case']);
  });

  it('allows exactly 65,536 characters and bounds each insertion and trailing text', () => {
    const groups = parameterGroups([{ name: 'a', defaultValue: 'x'.repeat(32768) }], [card]);
    const exact = { ...card, prompt: '{{a}}{{a}}' };
    expect(resolvePrompts([exact], groups).prompts[0]).toHaveLength(65536);
    for (const prompt of ['x{{a}}{{a}}', '{{a}}{{a}}x', '{{a}}'.repeat(10000)]) {
      expect(resolvePrompts([{ ...card, prompt }], groups).error).toContain('Job 4');
    }
  });
});

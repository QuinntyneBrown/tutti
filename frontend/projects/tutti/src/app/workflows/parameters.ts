import type { WorkflowCard, WorkflowParameter, WorkflowParameterValue } from './workflow';

export interface ParameterGroup {
  label: string;
  cardId?: number;
  fields: WorkflowParameterValue[];
}

export interface ParameterProblem {
  message: string;
  cardId?: number;
  index?: number;
}

export const validName = /^[A-Za-z_][A-Za-z0-9_-]{0,63}$/;

export function parameterTokens(
  shared: WorkflowParameter[],
  local: WorkflowParameter[] = [],
): string[] {
  const tokens = new Set<string>();
  for (const { name } of shared) if (validName.test(name)) tokens.add(name);
  for (const { name } of local) if (validName.test(name)) tokens.add('job.' + name);
  return [...tokens];
}

function stepName(card: WorkflowCard): string {
  return (card.kind === 'pause' ? 'Pause ' : 'Job ') + card.id;
}

export function parameterGroups(
  shared: WorkflowParameter[],
  cards: WorkflowCard[],
): ParameterGroup[] {
  const groups: ParameterGroup[] = [];
  const add = (parameters: WorkflowParameter[], label: string, cardId?: number) => {
    if (!parameters.length) return;
    groups.push({
      label,
      cardId,
      fields: parameters.map(({ name, defaultValue }) => ({
        name,
        value: defaultValue ?? '',
        cardId,
      })),
    });
  };
  add(shared, 'Workflow');
  for (const card of cards) if (card.parameters) add(card.parameters, stepName(card), card.id);
  return groups;
}

// Match the same references as WorkflowParameters in Tutti.Node, including optional spaces.
function* references({ id, prompt }: WorkflowCard) {
  for (const match of prompt.matchAll(/\{\{([^{}\r\n]*)\}\}/g)) {
    const name = match[1].replace(/^[ \t]+|[ \t]+$/g, '');
    const local = name.startsWith('job.');
    yield {
      name,
      scope: local ? id : undefined,
      key: local ? name.slice(4) : name,
      start: match.index,
      end: match.index + match[0].length,
    };
  }
}

export interface ParameterRename {
  from: string;
  to: string;
}

export function renameReferences(
  card: WorkflowCard,
  { from, to }: ParameterRename,
  cardId?: number,
): string {
  let prompt = '';
  let cursor = 0;
  for (const { scope, key, name, start, end } of references(card)) {
    if (scope !== cardId || key !== from) continue;
    const token = card.prompt.slice(start, end);
    prompt +=
      card.prompt.slice(cursor, start) +
      token.replace(name, scope === undefined ? to : 'job.' + to);
    cursor = end;
  }
  return prompt + card.prompt.slice(cursor);
}

export function parameterProblem(
  groups: ParameterGroup[],
  cards: WorkflowCard[],
): ParameterProblem | undefined {
  if (!groups.length) return;
  const scopes = new Map<number | undefined, Set<string>>();
  for (const { cardId, fields } of groups) {
    const names = new Set<string>();
    for (const [index, { name }] of fields.entries()) {
      if (!validName.test(name))
        return {
          cardId,
          index,
          message: name
            ? 'Start with a letter or underscore. Use letters, digits, underscores or hyphens.'
            : 'Enter a parameter name.',
        };
      if (names.has(name)) return { cardId, index, message: 'This name is already in use.' };
      names.add(name);
    }
    scopes.set(cardId, names);
  }
  for (const card of cards) {
    for (const { name, scope, key } of references(card)) {
      if (!scopes.get(scope)?.has(key))
        return { cardId: card.id, message: 'Unknown parameter “' + name + '”.' };
    }
  }
  return undefined;
}

export interface ParameterLaunch {
  prompts: string[];
  values: WorkflowParameterValue[];
}

// Only scan the source prompt. Insertions may contain literal braces or replacement characters.
export function resolvePrompts(
  cards: WorkflowCard[],
  groups: ParameterGroup[],
): { prompts: string[]; error?: string } {
  const scopes = new Map(
    groups.map(({ cardId, fields }) => [
      cardId,
      new Map(fields.map((f) => [f.name, f.value.trim() ? f.value : ''])),
    ]),
  );
  const prompts: string[] = [];
  const overflow = (card: WorkflowCard) => ({
    prompts: [],
    error: stepName(card) + ' exceeds 65,536 characters after inserting parameters.',
  });
  for (const card of cards) {
    let output = '';
    let cursor = 0;
    for (const { scope, key, start, end } of references(card)) {
      const value = scopes.get(scope)?.get(key);
      if (!value) continue;
      if (output.length + start - cursor + value.length > 65536) return overflow(card);
      output += card.prompt.slice(cursor, start) + value;
      cursor = end;
    }
    if (output.length + card.prompt.length - cursor > 65536) return overflow(card);
    prompts.push(output + card.prompt.slice(cursor));
  }
  return { prompts };
}

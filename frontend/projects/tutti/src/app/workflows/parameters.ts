import type {
  WorkflowCard,
  WorkflowDefinition,
  WorkflowParameter,
  WorkflowParameterValue,
} from './workflow';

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

export interface NestedParameterSpec {
  name: string;
  defaultValue?: string;
  cardId?: number;
  scope: string;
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

export function stepName(card: WorkflowCard): string {
  return (
    (card.kind === 'workflow' ? 'Workflow ' : card.kind === 'pause' ? 'Pause ' : 'Job ') + card.id
  );
}

export function nestedParameters(definition?: WorkflowDefinition): NestedParameterSpec[] {
  if (!definition) return [];
  const list: NestedParameterSpec[] = [];
  for (const param of definition.parameters ?? [])
    list.push({ name: param.name, defaultValue: param.defaultValue, scope: 'Workflow' });
  for (const card of definition.cards) {
    for (const param of card.parameters ?? [])
      list.push({
        name: param.name,
        defaultValue: param.defaultValue,
        cardId: card.id,
        scope: stepName(card),
      });
  }
  return list;
}

export function parameterGroups(
  shared: WorkflowParameter[],
  cards: WorkflowCard[],
  scopeLabel = 'Workflow',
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
  add(shared, scopeLabel);
  for (const card of cards) if (card.parameters) add(card.parameters, stepName(card), card.id);
  return groups;
}

// Match the same references as WorkflowParameters in Tutti.Node, including optional spaces.
function* references({ id, prompt }: Pick<WorkflowCard, 'id' | 'prompt'>) {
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

function* cardTexts(card: WorkflowCard) {
  if (card.kind === 'workflow') {
    for (const binding of card.workflowValues ?? []) {
      if (binding.value) yield { label: `${stepName(card)} · ${binding.name}`, text: binding.value };
    }
    return;
  }
  yield { label: stepName(card), text: card.prompt };
}

/** Show a short excerpt around the first matching token in each selected step. */
export function parameterUsage(cards: WorkflowCard[], name: string, cardId?: number) {
  const usage: { scope: string; excerpt: string }[] = [];
  for (const card of cards) {
    if (cardId !== undefined && card.id !== cardId) continue;
    for (const { label, text } of cardTexts(card)) {
      let matched = false;
      for (const ref of references({ id: card.id, prompt: text })) {
        if (ref.scope !== cardId || ref.key !== name) continue;
        const start = Math.max(0, ref.start - 140);
        const end = Math.min(text.length, ref.end + 140);
        // Whitespace inside a token can itself be many thousands of characters.
        const excerpt =
          (start ? '…' : '') +
          text.slice(start, ref.start) +
          '{{' +
          ref.name +
          '}}' +
          text.slice(ref.end, end) +
          (end < text.length ? '…' : '');
        usage.push({ scope: label, excerpt });
        matched = true;
        break;
      }
      if (matched) break;
    }
  }
  return usage;
}

/** Only shared references can supply background across step boundaries. */
export function sharedReferences(excerpts: { excerpt: string }[]): Set<string> {
  const names = new Set<string>();
  for (const { excerpt } of excerpts) {
    for (const { scope, key } of references({ id: 0, prompt: excerpt })) {
      if (scope === undefined) names.add(key);
    }
  }
  return names;
}

export interface ParameterRename {
  from: string;
  to: string;
}

function renameText(id: number, text: string, { from, to }: ParameterRename, cardId?: number): string {
  let output = '';
  let cursor = 0;
  for (const { scope, key, name, start, end } of references({ id, prompt: text })) {
    if (scope !== cardId || key !== from) continue;
    const token = text.slice(start, end);
    output += text.slice(cursor, start) + token.replace(name, scope === undefined ? to : 'job.' + to);
    cursor = end;
  }
  return output + text.slice(cursor);
}

export function renameReferences(
  card: WorkflowCard,
  change: ParameterRename,
  cardId?: number,
): string {
  return renameText(card.id, card.prompt, change, cardId);
}

export function renameWorkflowBindings(
  card: WorkflowCard,
  change: ParameterRename,
  cardId?: number,
): WorkflowParameterValue[] | undefined {
  if (!card.workflowValues?.length) return card.workflowValues;
  let changed = false;
  const next = card.workflowValues.map((binding) => {
    const value = renameText(card.id, binding.value, change, cardId);
    if (value !== binding.value) changed = true;
    return value === binding.value ? binding : { ...binding, value };
  });
  return changed ? next : card.workflowValues;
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
    for (const { text } of cardTexts(card)) {
      for (const { name, scope, key } of references({ id: card.id, prompt: text })) {
        if (!scopes.get(scope)?.has(key))
          return { cardId: card.id, message: 'Unknown parameter “' + name + '”.' };
      }
    }
  }
  return undefined;
}

export interface ParameterLaunch {
  prompts: string[];
  values: WorkflowParameterValue[];
}

export function resolvePrompts(
  cards: WorkflowCard[],
  groups: ParameterGroup[],
): { prompts: string[]; error?: string } {
  return resolveBindings(
    cards,
    groups.flatMap((group) => group.fields),
  );
}

// Only scan the source prompt. Insertions may contain literal braces or replacement characters.
export function resolveBindings(
  cards: WorkflowCard[],
  values: WorkflowParameterValue[],
): { prompts: string[]; error?: string } {
  const scopes = new Map<number | undefined, Map<string, string>>();
  for (const { cardId, name, value } of values) {
    if (!scopes.has(cardId)) scopes.set(cardId, new Map());
    scopes.get(cardId)!.set(name, value.trim() ? value : '');
  }
  const prompts: string[] = [];
  const overflow = (card: WorkflowCard) => ({
    prompts: [],
    error: stepName(card) + ' exceeds 65,536 characters after inserting parameters.',
  });
  const expand = (card: WorkflowCard, text: string): string | null => {
    let output = '';
    let cursor = 0;
    for (const { scope, key, start, end } of references({ id: card.id, prompt: text })) {
      const value = scopes.get(scope)?.get(key);
      if (!value) continue;
      if (output.length + start - cursor + value.length > 65536) return null;
      output += text.slice(cursor, start) + value;
      cursor = end;
    }
    if (output.length + text.length - cursor > 65536) return null;
    return output + text.slice(cursor);
  };
  for (const card of cards) {
    if (card.kind === 'workflow') {
      const lines: string[] = [card.title || card.workflow?.title || stepName(card)];
      for (const binding of card.workflowValues ?? []) {
        const expanded = expand(card, binding.value);
        if (expanded === null) return overflow(card);
        lines.push(`${binding.name} = ${expanded}`);
      }
      prompts.push(lines.join('\n'));
      continue;
    }
    const expanded = expand(card, card.prompt);
    if (expanded === null) return overflow(card);
    prompts.push(expanded);
  }
  return { prompts };
}

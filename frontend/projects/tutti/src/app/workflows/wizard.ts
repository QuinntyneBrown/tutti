import { sharedReferences, stepName, type parameterUsage } from './parameters';
import type { WorkflowCard, WorkflowParameter } from './workflow';

export interface WizardQuestion {
  parameter: WorkflowParameter;
  scope: string;
  cardId?: number;
  /** Original position in the shared, then per-card input list. */
  index: number;
}

export function wizardQuestions(
  shared: WorkflowParameter[],
  cards: WorkflowCard[],
  scopeLabel = 'Workflow',
): WizardQuestion[] {
  const questions: WizardQuestion[] = [];
  const add = (parameters: WorkflowParameter[], scope: string, cardId?: number) => {
    for (const parameter of parameters)
      questions.push({ parameter, scope, cardId, index: questions.length });
  };
  add(shared, scopeLabel);
  for (const card of cards) if (card.parameters) add(card.parameters, stepName(card), card.id);
  // @remove-when saved templates without wizard.order values are no longer supported.
  // Stable sorting keeps definition order for legacy, newly added or tied inputs.
  return questions.sort(
    (a, b) =>
      (a.parameter.wizard?.order ?? Number.MAX_SAFE_INTEGER) -
      (b.parameter.wizard?.order ?? Number.MAX_SAFE_INTEGER),
  );
}

export function defaultQuestion(name: string): string {
  const words = name
    .replace(/([A-Z])([A-Z][a-z])/g, '$1 $2')
    .replace(/([a-z0-9])([A-Z])/g, '$1 $2')
    .split(/[-_ ]+/)
    .filter(Boolean)
    .map((word) => (/^[A-Z]{2,}$/.test(word) ? word : word.toLowerCase()));
  return words.length ? 'What is the ' + words.join(' ') + '?' : 'What value should this use?';
}

export function questionLabel({ parameter }: WizardQuestion): string {
  return parameter.wizard?.question?.trim() || defaultQuestion(parameter.name);
}

/** Limit the model to this field, short excerpts and related shared inputs already seen. */
export function wizardContext(
  workflow: string,
  questions: WizardQuestion[],
  position: number,
  answers: string[],
  usage: ReturnType<typeof parameterUsage>,
) {
  const current = questions[position];
  const { parameter, scope } = current;
  const usedIn = usage.slice(0, 3);
  const related = sharedReferences(usedIn);
  const relatedAnswers: { name: string; value: string }[] = [];
  for (let i = position - 1; i >= 0 && relatedAnswers.length < 3; i--) {
    const {
      cardId,
      parameter: { name },
    } = questions[i];
    if (cardId !== undefined || !related.has(name)) continue;
    const value = answers[i];
    if (value.length <= 200 && value.trim()) relatedAnswers.unshift({ name, value });
  }
  return {
    workflow: workflow.slice(0, 200),
    scope,
    parameter: parameter.name,
    question: questionLabel(current),
    hint: parameter.wizard?.hint,
    tooltip: parameter.wizard?.tooltip,
    example: parameter.wizard?.example?.slice(0, 400),
    defaultValue: parameter.defaultValue?.slice(0, 400),
    currentAnswer: answers[position].slice(0, 1200),
    usedIn,
    relatedAnswers,
  };
}

import { InjectionToken, type Signal } from '@angular/core';

/**
 * What a form field tells the control inside it: the id its label points at,
 * the label's own id (for controls that are not labelable, such as a radiogroup),
 * the ids that describe it (help or error, then warning) and whether it is invalid.
 */
export interface FormFieldContext {
  readonly controlId: string;
  readonly labelId: string;
  readonly describedBy: Signal<string | null>;
  readonly invalid: Signal<boolean>;
  /** A native input, textarea or select inside the field claims the label's `for`. */
  claimLabel(): string;
}

export const TUTTI_FORM_FIELD = new InjectionToken<FormFieldContext>('TuttiFormField');

let nextId = 0;

/** A page-unique id for wiring labels, help and errors. */
export function uniqueId(prefix: string): string {
  nextId += 1;
  return `tutti-${prefix}-${nextId}`;
}

/** Joins ids for aria-describedby, or null when there are none. */
export function joinIds(...ids: readonly (string | null | undefined)[]): string | null {
  const present = ids.filter((id): id is string => !!id);
  return present.length ? present.join(' ') : null;
}

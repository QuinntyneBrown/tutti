/** Small DOM helpers for the page tests. */
export const text = (e: Element | null | undefined) => e?.textContent?.replace(/\s+/g, ' ').trim() ?? '';

/** The form field whose label starts with `label`. */
export const field = (root: ParentNode, label: string) =>
  [...root.querySelectorAll<HTMLElement>('tutti-form-field')].find((f) => text(f.querySelector('.field__label')).startsWith(label))!;

/** The native control inside the field labelled `label`. */
export const control = <T extends HTMLElement = HTMLInputElement>(root: ParentNode, label: string) =>
  field(root, label).querySelector<T>('input, textarea, [role="radiogroup"], [role="group"]')!;

export const type = (input: HTMLInputElement | HTMLTextAreaElement, value: string) => {
  input.value = value;
  input.dispatchEvent(new Event('input'));
};

/** The open dialog titled `title`. */
export const dialogTitled = (title: string) =>
  [...document.querySelectorAll<HTMLElement>('[role="dialog"]')].find(
    (d) => text(d.querySelector('.dialog__title, .drawer__title')) === title,
  ) ?? null;

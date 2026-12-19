// Focus helpers shared by the modal overlays (dialog and drawer): find what can take focus inside a
// panel, and keep Tab and Shift+Tab inside it (WCAG 2.4.3, APG dialog pattern).

const FOCUSABLE = [
  'a[href]',
  'area[href]',
  'button:not([disabled])',
  'input:not([disabled]):not([type="hidden"])',
  'select:not([disabled])',
  'textarea:not([disabled])',
  'iframe',
  '[contenteditable="true"]',
  '[tabindex]:not([tabindex="-1"])',
].join(',');

const FIELD = 'input:not([disabled]):not([type="hidden"]), select:not([disabled]), textarea:not([disabled])';

/** Elements inside `root` that Tab reaches, in document order. */
export function focusableIn(root: ParentNode): HTMLElement[] {
  return [...root.querySelectorAll<HTMLElement>(FOCUSABLE)].filter(
    (el) => el.tabIndex >= 0 && !el.closest('[hidden], [inert]'),
  );
}

/** The element marked to take focus on open (`autofocus` or `data-autofocus`), if any. */
export function autofocusIn(root: ParentNode): HTMLElement | null {
  return root.querySelector<HTMLElement>('[autofocus], [data-autofocus]');
}

/** The first form field inside `root`, if any. */
export function firstFieldIn(root: ParentNode): HTMLElement | null {
  return root.querySelector<HTMLElement>(FIELD);
}

/** Keeps Tab and Shift+Tab inside `root`, wrapping at either end. */
export function trapTab(event: KeyboardEvent, root: HTMLElement): void {
  const items = focusableIn(root);
  const active = document.activeElement;
  if (items.length === 0) {
    event.preventDefault();
    root.focus();
    return;
  }
  const first = items[0];
  const last = items[items.length - 1];
  const outside = !root.contains(active) || active === root;
  if (event.shiftKey && (active === first || outside)) {
    event.preventDefault();
    last.focus();
  } else if (!event.shiftKey && (active === last || outside)) {
    event.preventDefault();
    first.focus();
  }
}

/** Moves focus back to the element that opened an overlay, if it is still on the page. */
export function restoreFocus(opener: HTMLElement | null): void {
  if (opener?.isConnected) opener.focus();
}

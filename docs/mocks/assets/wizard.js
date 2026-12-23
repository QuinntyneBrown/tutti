// Keep static wizard dialogs keyboard navigable, including the busy examples.
const panel = document.querySelector('.dialog__panel');
const close = panel.querySelector('.dialog__close');
const initial = panel.querySelector('[role="alert"][tabindex], #answer, input, h3[tabindex]') || panel;
initial.focus({ preventScroll: true });
panel.addEventListener('keydown', event => {
  if (event.key === 'Escape') close.click();
  if (event.key !== 'Tab') return;
  const controls = [...panel.querySelectorAll('a[href], button:enabled, textarea, input, summary')];
  const next = event.shiftKey ? controls.at(-1) : controls[0];
  if (!next || document.activeElement === (event.shiftKey ? controls[0] : controls.at(-1))) {
    event.preventDefault();
    (next || panel).focus();
  }
});

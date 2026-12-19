// Traces to: L2-037 (required capabilities), L2-040 (labels), the design system's Tag input page
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TagInput } from './tag-input';

@Component({
  imports: [TagInput],
  templateUrl: './tag-input.spec.host.html',
})
class Host {
  readonly tags = signal<readonly string[]>(['tool:node']);
  readonly disabled = signal(false);
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const box = fixture.nativeElement.querySelector('tutti-tag-input') as HTMLElement;
  const field = box.querySelector('input') as HTMLInputElement;
  const tags = () =>
    Array.from(box.querySelectorAll('.tag-input__tag')).map((t) => t.textContent?.trim());
  return { fixture, host: fixture.componentInstance, box, field, tags };
}

function key(field: HTMLInputElement, key: string) {
  field.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }));
}

function type(field: HTMLInputElement, text: string) {
  field.value = text;
  field.dispatchEvent(new Event('input'));
}

describe('TagInput', () => {
  it('is the tag-input block: tags, each with a named remove button, and a text field', async () => {
    const { box, field, tags } = await render();
    expect(box.classList).toContain('tag-input');
    expect(tags()).toEqual(['tool:node']);
    const remove = box.querySelector('.tag-input__remove') as HTMLButtonElement;
    expect(remove.type).toBe('button');
    expect(remove.getAttribute('aria-label')).toBe('Remove tool:node');
    expect(field.classList).toContain('tag-input__field');
    expect(field.getAttribute('aria-label')).toBe('Required capabilities');
    expect(field.placeholder).toBe('os:macos, tool:node…');
  });

  it('adds the typed value on Enter or comma, trimmed and without duplicates', async () => {
    const { fixture, host, field, tags } = await render();
    type(field, ' gpu ');
    key(field, 'Enter');
    await fixture.whenStable();
    expect(host.tags()).toEqual(['tool:node', 'gpu']);
    expect(field.value).toBe('');

    type(field, 'os:macos');
    key(field, ',');
    type(field, 'gpu');
    key(field, 'Enter');
    await fixture.whenStable();
    expect(tags()).toEqual(['tool:node', 'gpu', 'os:macos']);
  });

  it('removes a tag with its button, and the last tag with Backspace in an empty field', async () => {
    const { fixture, host, box, field } = await render();
    host.tags.set(['tool:node', 'gpu', 'os:macos']);
    await fixture.whenStable();
    (box.querySelectorAll('.tag-input__remove')[1] as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(host.tags()).toEqual(['tool:node', 'os:macos']);
    key(field, 'Backspace');
    await fixture.whenStable();
    expect(host.tags()).toEqual(['tool:node']);
  });

  it('when disabled, dims the box and blocks changes', async () => {
    const { fixture, host, box, field } = await render();
    host.disabled.set(true);
    await fixture.whenStable();
    expect(box.classList).toContain('tag-input--disabled');
    expect(field.disabled).toBe(true);
    expect((box.querySelector('.tag-input__remove') as HTMLButtonElement).disabled).toBe(true);
  });
});

import {
  afterNextRender,
  Component,
  computed,
  ElementRef,
  inject,
  Injector,
  input,
  OnChanges,
  output,
  signal,
  SimpleChanges,
  viewChild,
} from '@angular/core';
import { Button } from '../button/button';
import { Textarea } from '../textarea/textarea';
import { TextField } from '../text-field/text-field';

export interface NotebookSnapshot {
  label: string;
  capturedAt: number;
  text?: string;
}
export interface NotebookEntry {
  id: string;
  createdAt: number;
  text: string;
  snapshots: NotebookSnapshot[];
}
export interface NotebookPage {
  id: string;
  name: string;
  entries: NotebookEntry[];
}
export interface NotebookSection {
  id: string;
  name: string;
  pages: NotebookPage[];
}
export interface NotebookData {
  revision: number;
  sections: NotebookSection[];
  defaultPageId?: string;
}
type Level = 'section' | 'page';
type Command =
  | { action: 'Add' | 'Rename'; level: Level }
  | { action: 'Delete'; level: Level | 'entry'; id: string };

@Component({
  selector: 'tutti-notebook-view',
  imports: [Button, TextField, Textarea],
  templateUrl: './notebook-view.html',
  styleUrl: './notebook-view.scss',
})
export class NotebookView implements OnChanges {
  protected readonly levels = ['section', 'page'] as const;
  readonly book = input.required<NotebookData>();
  readonly save = input.required<(next: NotebookData, base: number) => Promise<void>>();
  readonly snapshot = input<NotebookSnapshot>();
  readonly now = input<() => number>(Date.now);
  readonly committed = output<NotebookData>();
  readonly expanded = output<NotebookSnapshot>();

  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly editor = viewChild(Textarea);
  private readonly nameField = viewChild<TextField>('nameField');
  protected readonly data = signal<NotebookData>({ revision: -1, sections: [] });
  protected readonly sectionId = signal<string | undefined>(undefined);
  protected readonly pageId = signal<string | undefined>(undefined);
  protected readonly section = computed(() =>
    this.data().sections.find((s) => s.id === this.sectionId()),
  );
  protected readonly page = computed(() =>
    this.section()?.pages.find((p) => p.id === this.pageId()),
  );
  protected readonly query = signal('');
  protected readonly entries = computed(() => {
    const term = this.query().trim().toLowerCase();
    return this.page()?.entries.filter((e) => e.text.toLowerCase().includes(term)) ?? [];
  });
  protected readonly busy = signal(false);
  protected readonly message = signal('');
  protected readonly command = signal<Command | null>(null);
  protected readonly name = signal('');
  protected readonly draft = signal('');
  protected readonly editing = signal<string | undefined>(undefined);
  protected readonly attachment = signal<NotebookSnapshot | undefined>(undefined);
  protected readonly conflict = signal(false);
  protected readonly composing = computed(
    () => !!(this.editing() || this.draft() || this.attachment() || this.conflict()),
  );
  protected readonly locked = computed(() => this.busy() || !!this.command() || this.composing());

  ngOnChanges(changes: SimpleChanges): void {
    if (!changes['book']) return;
    const next = this.book();
    const initial = this.data().revision < 0;
    if (next.revision <= this.data().revision) return;
    this.busy.set(false);
    this.command.set(null);
    this.conflict.set(this.composing());
    this.select(next, initial ? next.defaultPageId : this.pageId());
    this.message.set(initial ? '' : 'Notebook changed. Review the latest version.');
  }

  private select(book: NotebookData, pageId?: string, sectionId = this.sectionId()) {
    const section =
      book.sections.find((s) => s.pages.some((p) => p.id === pageId)) ??
      book.sections.find((s) => s.id === sectionId) ??
      book.sections[0];
    const page = section?.pages.find((p) => p.id === pageId) ?? section?.pages[0];
    this.data.set(book);
    this.sectionId.set(section?.id);
    this.pageId.set(page?.id);
    this.query.set('');
  }

  protected navigate(level: Level, id: string) {
    this.select(
      this.data(),
      level === 'page' ? id : undefined,
      level === 'section' ? id : this.sectionId(),
    );
    this.message.set('');
  }

  protected begin(command: Command, name = '') {
    this.command.set(command);
    this.name.set(name);
    this.message.set('');
    afterNextRender(
      () => {
        if (command.action === 'Delete')
          this.host.nativeElement.querySelector<HTMLButtonElement>('[data-cancel]')?.focus();
        else this.nameField()?.focus();
      },
      { injector: this.injector },
    );
  }

  protected edit(entry: NotebookEntry) {
    this.editing.set(entry.id);
    this.draft.set(entry.text);
    this.editor()?.focus();
  }

  protected cancel() {
    if (this.busy()) return;
    if (this.command() || this.composing()) {
      afterNextRender(
        () => {
          if (this.editor()) this.editor()?.focus();
          else
            this.host.nativeElement
              .querySelector<HTMLButtonElement>('button:not(:disabled)')
              ?.focus();
        },
        { injector: this.injector },
      );
    }
    this.command.set(null);
    this.draft.set('');
    this.editing.set(undefined);
    this.attachment.set(undefined);
    this.conflict.set(false);
    this.message.set('');
  }

  protected async confirm() {
    const cmd = this.command();
    if (!cmd || this.busy()) return;
    const next = structuredClone(this.data());
    const section = next.sections.find((s) => s.id === this.sectionId());
    const page = section?.pages.find((p) => p.id === this.pageId());
    const name = this.name().trim();
    if (cmd.action === 'Delete') {
      if (cmd.level === 'section') next.sections = next.sections.filter((s) => s.id !== cmd.id);
      else if (cmd.level === 'page') section!.pages = section!.pages.filter((p) => p.id !== cmd.id);
      else page!.entries = page!.entries.filter((e) => e.id !== cmd.id);
      if (!next.sections.some((s) => s.pages.some((p) => p.id === next.defaultPageId)))
        delete next.defaultPageId;
    } else if (!name) return;
    else if (cmd.action === 'Rename') {
      (cmd.level === 'section' ? section! : page!).name = name;
    } else {
      const id = crypto.randomUUID();
      if (cmd.level === 'section') {
        next.sections.push({ id, name, pages: [] });
        return this.persist(next, undefined, id);
      }
      section!.pages.push({ id, name, entries: [] });
      return this.persist(next, id);
    }
    return this.persist(next, this.pageId());
  }

  protected move(level: Level, delta: number) {
    const next = structuredClone(this.data());
    const list: (NotebookSection | NotebookPage)[] =
      level === 'section'
        ? next.sections
        : next.sections.find((s) => s.id === this.sectionId())!.pages;
    const index = list.findIndex(
      (item) => item.id === (level === 'section' ? this.sectionId() : this.pageId()),
    );
    if (!list[index + delta]) return;
    list.splice(index + delta, 0, ...list.splice(index, 1));
    return this.persist(next, this.pageId());
  }

  protected makeDefault() {
    const next = structuredClone(this.data());
    next.defaultPageId = this.pageId();
    return this.persist(next, this.pageId());
  }

  protected attach() {
    const capture = this.snapshot();
    this.attachment.set(capture && !this.attachment() ? { ...capture } : undefined);
  }

  protected inspect(open: boolean, capture: NotebookSnapshot) {
    if (open && capture.text != null) this.expanded.emit({ ...capture });
  }

  protected timestamp(value: number) {
    const instant = new Date(value);
    return Number.isFinite(instant.getTime()) ? instant.toISOString() : 'Time unavailable';
  }

  protected key(event: KeyboardEvent) {
    if (event.key === 'Enter' && !event.shiftKey && !event.isComposing) {
      event.preventDefault();
      void this.submit();
    }
  }

  protected submit() {
    const text = this.draft();
    if (!text.trim() || this.conflict() || this.busy() || this.command()) return;
    const next = structuredClone(this.data());
    const page = next.sections.flatMap((s) => s.pages).find((p) => p.id === this.pageId());
    if (!page) return;
    const current = page.entries.find((e) => e.id === this.editing());
    if (current) current.text = text;
    else {
      const capture = this.attachment();
      page.entries.unshift({
        id: crypto.randomUUID(),
        createdAt: this.now()(),
        text,
        snapshots: capture ? [capture] : [],
      });
    }
    return this.persist(next, page.id);
  }

  private async persist(next: NotebookData, pageId?: string, sectionId = this.sectionId()) {
    const base = this.data();
    this.busy.set(true);
    this.message.set('Saving…');
    next.revision = base.revision + 1;
    try {
      await this.save()(next, base.revision);
    } catch {
      if (this.data() === base) {
        this.busy.set(false);
        this.message.set('Save failed. Try again.');
      }
      return;
    }
    if (this.data() !== base) return;
    this.busy.set(false);
    this.cancel();
    this.select(next, pageId, sectionId);
    this.message.set('Saved');
    this.committed.emit(next);
  }
}

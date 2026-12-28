import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  InjectionToken,
  afterNextRender,
  effect,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { Textarea, ThemeService } from '@tutti/components';
import type { editor } from 'monaco-editor-core';
import { loadMonacoApi, type MonacoApi } from '../../workflows/workflow-text-editor/monaco';

export type JobEditorLanguage = 'tutti-prompt' | 'tutti-json';

export const MONACO_API_LOADER = new InjectionToken<() => Promise<MonacoApi>>('MONACO_API_LOADER', {
  providedIn: 'root',
  factory: () => loadMonacoApi,
});

/**
 * Reusable Monaco Editor wrapper for the full-page Job Editor (L2-319 AC4).
 * Uses the CSP-safe dynamic loader (`loadMonacoApi()`), syncs light/dark themes,
 * supports `tutti-prompt` and `tutti-json` Monarch tokenizers, exposes cursor-accurate
 * `insertAtCursor()`, and falls back cleanly to `<tutti-textarea>` when Monaco cannot load.
 */
@Component({
  selector: 'app-job-monaco-editor',
  imports: [Textarea],
  templateUrl: './job-monaco-editor.html',
  styleUrl: './job-monaco-editor.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class JobMonacoEditor {
  readonly value = input('');
  readonly language = input<JobEditorLanguage>('tutti-prompt');
  readonly ariaLabel = input('Prompt');
  readonly readonly = input(false);
  readonly placeholder = input('');
  readonly valueChange = output<string>();
  readonly readyChange = output<boolean>();

  protected readonly ready = signal(false);
  protected readonly fallback = signal(false);
  protected readonly localValue = signal('');

  private readonly host = viewChild.required<ElementRef<HTMLElement>>('host');
  private readonly fallbackRef = viewChild(Textarea);
  private readonly container = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly destroy = inject(DestroyRef);
  private readonly theme = inject(ThemeService);
  private readonly loadApi = inject(MONACO_API_LOADER);

  private monacoApi?: MonacoApi;
  private instance?: editor.IStandaloneCodeEditor;
  private syncingFromExternal = false;

  constructor() {
    afterNextRender(() => void this.initialize());
    effect(() => {
      const next = this.value();
      this.localValue.set(next);
      if (this.instance && this.instance.getValue() !== next) {
        this.syncingFromExternal = true;
        try {
          this.instance.setValue(next);
        } finally {
          this.syncingFromExternal = false;
        }
      }
    });
    effect(() => {
      const lang = this.language();
      const model = this.instance?.getModel();
      if (this.monacoApi && model) {
        this.monacoApi.editor.setModelLanguage(model, lang);
        this.instance?.updateOptions({
          folding: lang === 'tutti-json',
        });
      }
    });
    effect(() => {
      const currentTheme = this.theme.theme() === 'dark' ? 'vs-dark' : 'vs';
      this.monacoApi?.editor.setTheme(currentTheme);
    });
    effect(() => {
      const ro = this.readonly();
      this.instance?.updateOptions({ readOnly: ro });
    });
    this.destroy.onDestroy(() => {
      this.instance?.dispose();
    });
  }

  insertAtCursor(text: string): void {
    if (this.readonly()) return;
    if (this.instance) {
      const selection = this.instance.getSelection();
      if (selection) {
        this.instance.pushUndoStop();
        this.instance.executeEdits('tutti-insert', [{ range: selection, text }]);
        this.instance.pushUndoStop();
        this.instance.focus();
        return;
      }
    }
    const ta = this.container.nativeElement.querySelector<HTMLTextAreaElement>('textarea');
    const current = this.localValue();
    if (!ta) {
      const next = current + text;
      this.localValue.set(next);
      this.valueChange.emit(next);
      return;
    }
    const start = ta.selectionStart ?? current.length;
    const end = ta.selectionEnd ?? current.length;
    const next = current.slice(0, start) + text + current.slice(end);
    this.localValue.set(next);
    this.valueChange.emit(next);
    queueMicrotask(() => {
      ta.focus();
      const cursor = start + text.length;
      ta.setSelectionRange(cursor, cursor);
    });
  }

  protected onFallbackInput(next: string): void {
    this.localValue.set(next);
    this.valueChange.emit(next);
  }

  private async initialize(): Promise<void> {
    try {
      const api = await this.loadApi();
      if (this.destroy.destroyed) return;
      this.monacoApi = api;
      const instance = api.editor.create(this.host().nativeElement, {
        value: this.value(),
        language: this.language(),
        ariaLabel: this.ariaLabel(),
        theme: this.theme.theme() === 'dark' ? 'vs-dark' : 'vs',
        automaticLayout: true,
        wordWrap: 'on',
        lineNumbers: 'on',
        glyphMargin: false,
        folding: this.language() === 'tutti-json',
        minimap: { enabled: false },
        scrollBeyondLastLine: false,
        fontFamily: '"JetBrains Mono", monospace',
        fontSize: 13.5,
        lineHeight: 22,
        padding: { top: 12, bottom: 12 },
        tabFocusMode: true,
        readOnly: this.readonly(),
        contextmenu: false,
        links: false,
      });
      instance.getModel()?.setEOL(api.editor.EndOfLineSequence.LF);
      instance.onDidChangeModelContent(() => {
        if (this.syncingFromExternal) return;
        const next = instance.getValue();
        this.localValue.set(next);
        this.valueChange.emit(next);
      });
      this.instance = instance;
    } catch {
      this.fallback.set(true);
    }
    this.ready.set(true);
    this.readyChange.emit(true);
    void this.fallbackRef;
  }
}

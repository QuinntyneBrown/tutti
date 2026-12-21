import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  afterNextRender,
  computed,
  inject,
  input,
  linkedSignal,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { Button, Dialog, DialogFooter, FormField, Textarea, ThemeService } from '@tutti/components';
import type { editor } from 'monaco-editor-core';
import type { WorkflowParameterValue } from '../workflow';
import { loadMonaco } from './monaco';
import { NanoDraft, type Availability } from './nano';

@Component({
  selector: 'app-workflow-text-editor',
  imports: [Button, Dialog, DialogFooter, FormField, Textarea],
  templateUrl: './workflow-text-editor.html',
  styleUrl: './workflow-text-editor.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WorkflowTextEditor {
  readonly field = input.required<WorkflowParameterValue>();
  readonly finished = output<string | undefined>();
  protected readonly value = linkedSignal(() => this.field().value);
  protected readonly instruction = signal('');
  protected readonly count = computed(() => this.value().length.toLocaleString('en-US'));
  protected readonly valid = computed(() => this.value().length <= 65536 && !!this.value().trim());
  protected readonly available = signal<Availability | 'checking'>('checking');
  protected readonly failed = signal(false);
  protected readonly fallback = signal(false);
  protected readonly ready = signal(false);
  protected readonly busy = signal(false);
  private readonly host = viewChild.required<ElementRef<HTMLElement>>('host');
  private readonly nano = new NanoDraft();
  private readonly destroy = inject(DestroyRef);
  private readonly theme = inject(ThemeService);
  private editor?: editor.IStandaloneCodeEditor;
  private operation?: AbortController;

  constructor() {
    afterNextRender(() => this.initialize());
    this.destroy.onDestroy(() => {
      this.stop();
      this.editor?.dispose();
    });
  }

  private async initialize() {
    void this.nano.availability().then((status) => this.available.set(status));
    try {
      const monaco = await loadMonaco();
      if (this.destroy.destroyed) return;
      this.editor = monaco.create(this.host().nativeElement, {
        value: this.value(),
        language: 'plaintext',
        ariaLabel: 'Value',
        theme: this.theme.theme() === 'dark' ? 'vs-dark' : 'vs',
        automaticLayout: true,
        wordWrap: 'on',
        lineNumbers: 'off',
        glyphMargin: false,
        folding: false,
        minimap: { enabled: false },
        scrollBeyondLastLine: false,
        lineDecorationsWidth: 10,
        fontFamily: '"JetBrains Mono", monospace',
        fontSize: 14,
        lineHeight: 22,
        padding: { top: 10, bottom: 10 },
        tabFocusMode: true,
        contextmenu: false,
        links: false,
      });
      this.editor.getModel()?.setEOL(monaco.EndOfLineSequence.LF);
      const instance = this.editor;
      instance.onDidChangeModelContent(() => this.value.set(instance.getValue()));
      if (this.available() === 'unavailable' && document.activeElement === document.body) {
        instance.focus();
      }
    } catch {
      this.fallback.set(true);
    }
    this.ready.set(true);
  }

  protected stop() {
    if (!this.operation) return;
    this.operation.abort();
    this.operation = undefined;
    this.busy.set(false);
    this.editor?.updateOptions({ readOnly: false });
  }

  protected async draft() {
    const instruction = this.instruction().trim();
    if (!instruction || this.busy() || !this.ready()) return;
    const controller = new AbortController();
    this.operation = controller;
    this.busy.set(true);
    this.failed.set(false);
    this.editor?.updateOptions({ readOnly: true });
    try {
      const text = await this.nano.request(instruction, controller.signal);
      if (controller.signal.aborted) return;
      this.available.set('available');
      if (!text.trim()) throw new Error('Empty draft');
      const model = this.editor?.getModel();
      if (this.editor && model) {
        this.editor.updateOptions({ readOnly: false });
        this.editor.pushUndoStop();
        this.editor.executeEdits('draft', [{ range: model.getFullModelRange(), text }]);
        this.editor.pushUndoStop();
        this.editor.setPosition({ lineNumber: 1, column: 1 });
        this.editor.revealLine(1);
        this.editor.focus();
      } else this.value.set(text);
    } catch {
      if (!controller.signal.aborted) this.failed.set(true);
    } finally {
      if (this.operation === controller) this.stop();
    }
  }
}

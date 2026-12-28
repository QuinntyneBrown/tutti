import { TestBed } from '@angular/core/testing';
import { JobMonacoEditor, MONACO_API_LOADER } from './jobs/job-monaco-editor/job-monaco-editor';

describe('JobMonacoEditor', () => {
  it('falls back to a textarea when Monaco cannot load and inserts text at cursor', async () => {
    TestBed.configureTestingModule({
      providers: [{ provide: MONACO_API_LOADER, useValue: () => Promise.reject(new Error('offline')) }],
    });
    const fixture = TestBed.createComponent(JobMonacoEditor);
    fixture.componentRef.setInput('value', 'Hello world');
    fixture.componentRef.setInput('ariaLabel', 'Prompt');
    const emitted: string[] = [];
    fixture.componentInstance.valueChange.subscribe((v) => emitted.push(v));
    fixture.autoDetectChanges();
    await fixture.whenStable();
    await vi.waitFor(() => expect(fixture.nativeElement.querySelector('textarea')).not.toBeNull());

    const ta = fixture.nativeElement.querySelector('textarea') as HTMLTextAreaElement;
    ta.setSelectionRange(6, 6);
    fixture.componentInstance.insertAtCursor('{{service}} ');
    await fixture.whenStable();
    expect(emitted.at(-1)).toBe('Hello {{service}} world');
  });

  it('creates a Monaco instance, syncs language/value, and inserts tokens at cursor', async () => {
    const model = {
      value: 'Initial',
      getFullModelRange: () => ({}),
      setEOL: vi.fn(),
      dispose: vi.fn(),
    };
    let changeHandler: (() => void) | undefined;
    const editorInstance = {
      getModel: () => model,
      getValue: () => model.value,
      setValue: vi.fn((next: string) => {
        model.value = next;
      }),
      getSelection: () => ({ startLineNumber: 1, startColumn: 1, endLineNumber: 1, endColumn: 1 }),
      pushUndoStop: vi.fn(),
      executeEdits: vi.fn((_source: string, edits: { text: string }[]) => {
        model.value = edits[0].text + model.value;
        changeHandler?.();
      }),
      setPosition: vi.fn(),
      focus: vi.fn(),
      updateOptions: vi.fn(),
      onDidChangeModelContent: (fn: () => void) => {
        changeHandler = fn;
        return { dispose: vi.fn() };
      },
      dispose: vi.fn(),
    };
    const api = {
      editor: {
        create: vi.fn(() => editorInstance),
        setModelLanguage: vi.fn(),
        setTheme: vi.fn(),
        EndOfLineSequence: { LF: 0 },
      },
      languages: {
        getLanguages: () => [],
        register: vi.fn(),
        setMonarchTokensProvider: vi.fn(),
      },
    };
    TestBed.configureTestingModule({
      providers: [{ provide: MONACO_API_LOADER, useValue: () => Promise.resolve(api) }],
    });

    const fixture = TestBed.createComponent(JobMonacoEditor);
    fixture.componentRef.setInput('value', 'Initial');
    fixture.componentRef.setInput('language', 'tutti-prompt');
    const emitted: string[] = [];
    fixture.componentInstance.valueChange.subscribe((v) => emitted.push(v));
    fixture.autoDetectChanges();
    await fixture.whenStable();
    await vi.waitFor(() => expect(api.editor.create).toHaveBeenCalledOnce());

    fixture.componentInstance.insertAtCursor('{{service}} ');
    expect(emitted.at(-1)).toBe('{{service}} Initial');

    fixture.componentRef.setInput('language', 'tutti-json');
    await fixture.whenStable();
    expect(api.editor.setModelLanguage).toHaveBeenCalledWith(model, 'tutti-json');

    fixture.destroy();
    expect(editorInstance.dispose).toHaveBeenCalledOnce();
  });
});

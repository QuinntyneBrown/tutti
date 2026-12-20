import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  afterRenderEffect,
  booleanAttribute,
  computed,
  input,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { Icon } from '../icon/icon';

/** How a line reads: files written are strong, passes ok, failures Signal ink; the rest muted. */
export type OutputLineTone = 'default' | 'strong' | 'ok' | 'failed';

/** One line of agent output with its clock time. */
export interface OutputLine {
  /** Clock time, e.g. "14:07:02". */
  readonly time: string;
  readonly text: string;
  readonly tone?: OutputLineTone;
}

/** Within this many pixels of the bottom counts as at the bottom. */
const BOTTOM_SLACK_PX = 8;

let nextId = 0;

/**
 * The job detail's output panel (L2-038): a head (title and source), then mono lines with a clock
 * time, and a blinking cursor while streaming. It follows new output while the user is at the bottom;
 * scrolled up, it stays put and a "Jump to latest" pill appears (L2-038 AC2). The list is focusable
 * for keyboard scrolling and is a polite live region while streaming.
 */
@Component({
  selector: 'tutti-output-log',
  templateUrl: './output-log.html',
  styleUrl: './output-log.scss',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OutputLog {
  readonly lines = input.required<readonly OutputLine[]>();
  /** "Live output" while running, "Output" when done. */
  readonly heading = input('Output');
  /** 3 in a drawer; 2 on a page, where the sections beside it are h2. */
  readonly headingLevel = input<2 | 3>(3);
  /** On a page: the lines sit in their own bordered box under the heading (MP Job Detail). */
  readonly boxed = input(false, { transform: booleanAttribute });
  /** The source, e.g. "Streaming from Kofi's ThinkPad" or "From Mira's Mac mini · 6 lines". */
  readonly meta = input<string>();
  readonly streaming = input(false, { transform: booleanAttribute });
  readonly label = input('Agent output');
  readonly jumpLabel = input('Jump to latest');

  protected readonly titleId = `tutti-output-log-${++nextId}-title`;
  private readonly following = signal(true);
  protected readonly showJump = computed(() => !this.following());

  private readonly list = viewChild.required<ElementRef<HTMLElement>>('list');

  constructor() {
    afterRenderEffect(() => {
      this.lines();
      const list = this.list().nativeElement;
      if (untracked(this.following)) list.scrollTop = list.scrollHeight;
    });
  }

  protected onScroll(): void {
    const list = this.list().nativeElement;
    this.following.set(list.scrollHeight - list.scrollTop - list.clientHeight <= BOTTOM_SLACK_PX);
  }

  protected jumpToLatest(): void {
    const list = this.list().nativeElement;
    this.following.set(true);
    list.scrollTop = list.scrollHeight;
    list.focus();
  }
}

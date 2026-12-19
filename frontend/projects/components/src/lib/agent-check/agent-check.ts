import { ChangeDetectionStrategy, Component, booleanAttribute, input, output } from '@angular/core';
import { Button } from '../button/button';
import { Icon } from '../icon/icon';

/**
 * Agent check (Magic Patterns Agent, L2-024): the probe result in one bordered
 * row — the agent's name in mono, "Installed" with a check, the version, path
 * and time it was checked, and a small ghost "Check again" that is busy while
 * `checking`.
 */
@Component({
  selector: 'tutti-agent-check',
  templateUrl: './agent-check.html',
  styleUrl: './agent-check.scss',
  imports: [Button, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'agent-check' },
})
export class AgentCheck {
  readonly name = input.required<string>();
  /** Version · path · checked time, e.g. "2.1.4 · /opt/homebrew/bin/claude · checked 14:02". */
  readonly detail = input('');
  readonly status = input('Installed');
  readonly checking = input(false, { transform: booleanAttribute });
  readonly checkAgain = output<void>();
}

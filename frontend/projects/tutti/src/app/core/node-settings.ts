import type { NodeInfo } from './node-info';
import { JOB_KINDS } from './job-view';

/** One agent profile's editable settings (L2-040). */
export interface AgentSettings {
  name: string;
  defaultModel?: string | null;
  timeoutSeconds?: number | null;
}

/** GET/PUT /api/node/settings (L2-024, L2-040; issue 047). */
export interface NodeSettings {
  name: string;
  /** Off until the owner consents (L2-049). */
  accepting: boolean;
  /** 1-8, default 1 (L2-024). */
  slots: number;
  kinds: string[];
  labels: string[];
  agents: AgentSettings[];
}

/**
 * The spec's defaults for a computer whose node has no settings API yet (issue 047): its
 * name and agents from GET /api/node, not accepting, one slot, every kind, no labels.
 */
export function defaultSettingsOf(node: NodeInfo | null): NodeSettings {
  return {
    name: node?.name ?? '',
    accepting: false,
    slots: 1,
    kinds: [...JOB_KINDS],
    labels: [],
    agents: (node?.agents ?? []).map((a) => ({ name: a.name, defaultModel: null, timeoutSeconds: null })),
  };
}

/** Maps an API error key (L2-020 style) to the settings field it belongs to. */
export type SettingsField = 'name' | 'slots' | 'kinds' | 'labels' | 'model' | 'timeout';

export function settingsFieldOf(key: string): SettingsField | null {
  const k = key.toLowerCase();
  if (k === 'name' || k === 'slots' || k === 'kinds' || k === 'labels') return k;
  if (k.endsWith('defaultmodel')) return 'model';
  if (k.endsWith('timeoutseconds')) return 'timeout';
  return null;
}

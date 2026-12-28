import type { ModelTierMap } from './model-tiers';

/** One agent profile's editable settings (L2-040, L2-311). */
export interface AgentSettings {
  name: string;
  defaultModel?: string | null;
  timeoutSeconds?: number | null;
  /** Minutes without activity before a run is stopped and tried again (L2-273); 0 is off. */
  stallMinutes?: number;
  toolStallMinutes?: number;
  /** Effective per-tier model overrides (L2-311). */
  tiers?: Partial<ModelTierMap>;
  /** Built-in/configured default model for each tier (read-only from GET /api/node/settings). */
  defaultTiers?: Partial<ModelTierMap>;
}

/** GET/PUT /api/node/settings (L2-024, L2-040; issue 047). */
export interface NodeSettings {
  name: string;
  /** Off until the owner consents (L2-049). */
  accepting: boolean;
  /** 1-8, default 1 (L2-024). */
  slots: number;
  labels: string[];
  agents: AgentSettings[];
  /** Hold idle sleep while work remains, and on battery only above this charge (L2-280). */
  stayAwake?: boolean;
  stayAwakeAbove?: number;
}

/** Maps an API error key (L2-020 style) to the settings field it belongs to. */
export type SettingsField = 'name' | 'slots' | 'labels' | 'model' | 'timeout' | 'stayAwakeAbove';

export function settingsFieldOf(key: string): SettingsField | null {
  const k = key.toLowerCase();
  if (k === 'name' || k === 'slots' || k === 'labels') return k;
  if (k === 'stayawakeabove') return 'stayAwakeAbove';
  if (k.endsWith('defaultmodel')) return 'model';
  if (k.endsWith('timeoutseconds')) return 'timeout';
  return null;
}

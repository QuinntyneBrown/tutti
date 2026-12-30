/** Execution placement options for jobs and workflows (L2-260, L2-346). */
export type ExecutionPlacement = 'default' | 'local' | 'external';

export const EXECUTION_PLACEMENT_OPTIONS: readonly { readonly value: ExecutionPlacement; readonly label: string }[] = [
  { value: 'default', label: 'Default' },
  { value: 'local', label: 'Locally' },
  { value: 'external', label: 'Externally' },
];

export function isExecutionPlacement(value: unknown): value is ExecutionPlacement {
  return value === 'default' || value === 'local' || value === 'external';
}

export function placementOf(source?: { localOnly?: boolean; externalOnly?: boolean } | null): ExecutionPlacement {
  if (source?.localOnly) return 'local';
  if (source?.externalOnly) return 'external';
  return 'default';
}

export function placementFlags(placement: ExecutionPlacement): { localOnly: boolean; externalOnly: boolean } {
  return {
    localOnly: placement === 'local',
    externalOnly: placement === 'external',
  };
}

export function placementLabel(source?: { localOnly?: boolean; externalOnly?: boolean } | null): string {
  if (source?.localOnly) return 'Locally';
  if (source?.externalOnly) return 'Externally';
  return '';
}

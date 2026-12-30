/** Execution placement options for jobs and workflows (L2-260, L2-346). */
export interface TargetComputer {
  nodeId: string;
  name: string;
}

export type ExecutionPlacement = 'default' | 'local' | 'external' | 'named';

export const EXECUTION_PLACEMENT_OPTIONS: readonly { readonly value: ExecutionPlacement; readonly label: string }[] = [
  { value: 'default', label: 'Default' },
  { value: 'local', label: 'Locally' },
  { value: 'external', label: 'Externally' },
  { value: 'named', label: 'By computer name' },
];

export function isExecutionPlacement(value: unknown): value is ExecutionPlacement {
  return value === 'default' || value === 'local' || value === 'external' || value === 'named';
}

export function placementOf(source?: { localOnly?: boolean; externalOnly?: boolean; targetComputer?: TargetComputer | null } | null): ExecutionPlacement {
  if (source?.localOnly) return 'local';
  if (source?.targetComputer !== undefined) return 'named';
  if (source?.externalOnly) return 'external';
  return 'default';
}

export function placementFlags(placement: ExecutionPlacement) {
  return {
    targetComputer: placement === 'named' ? null : undefined,
    localOnly: placement === 'local',
    externalOnly: placement === 'external' || placement === 'named',
  };
}

export function placementLabel(source?: { localOnly?: boolean; externalOnly?: boolean; targetComputer?: TargetComputer | null } | null): string {
  if (source?.localOnly) return 'Locally';
  if (source?.targetComputer) return source.targetComputer.name;
  if (source?.externalOnly) return 'Externally';
  return '';
}

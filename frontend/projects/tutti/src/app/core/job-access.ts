import { modelTierLabel } from './model-tiers';

/** What jobs on this computer may use (L2-288). Only the owner's Settings get a path. */
export interface JobFolder {
  readonly name: string;
  readonly path: string;
  readonly access: 'read' | 'write';
}

/** A workflow that can be allowed to use a sign-in. The key stands for its saved template. */
export interface AllowedWorkflow {
  readonly key: string;
  readonly title: string;
}

/** A sign-in without its values, which the node never shows (L2-289). */
export interface SignIn {
  readonly name: string;
  readonly variables: readonly string[];
  readonly workflows: readonly AllowedWorkflow[];
  readonly uses: readonly {
    readonly jobId: string;
    readonly title: string;
    readonly workflow: string;
    readonly at: string;
    readonly runId?: string | null;
  }[];
}

/** A business app's own tools, over MCP (L2-290). */
export interface ToolServer {
  readonly name: string;
  /** A program with its arguments, or an address. */
  readonly target: string;
  readonly signIn: string | null;
  /** How many tools the last test found. */
  readonly tools: number | null;
}

export interface JobAccess {
  readonly folders: readonly JobFolder[];
  readonly signIns: readonly SignIn[];
  readonly toolServers: readonly ToolServer[];
  /** The installed agents, and whether a job can give them tool servers. */
  readonly toolAgents: readonly { readonly name: string; readonly supported: boolean }[];
  readonly workflows: readonly AllowedWorkflow[];
}

/** A name that a step can ask for, and the computers that offer it. */
export interface OfferedName {
  readonly name: string;
  readonly computers: readonly string[];
}

export interface OfferedAccess {
  readonly folders: readonly OfferedName[];
  readonly signIns: readonly OfferedName[];
  readonly toolServers: readonly OfferedName[];
  /** The sign-ins that some computer lets this workflow use, as keys. */
  readonly allowed: readonly string[];
}

export const JOB_ACCESS_URL = '/api/node/access';
export const OFFERED_ACCESS_URL = '/api/workflows/access';

/** A capability in words: what `folder:`, `sign-in:`, `tools:` and tier ones ask for. */
export function capabilityName(capability: string): string {
  const parts = capability.split(':');
  const [kind, name, workflow] = parts;
  if (kind === 'tier' && parts.length === 2) {
    const label = modelTierLabel(name);
    return label ? `the ${label} model tier` : capability;
  }
  if (kind === 'agent' && parts.length === 4 && parts[2] === 'tier') {
    const label = modelTierLabel(parts[3]);
    return label ? `${name} with the ${label} model tier` : capability;
  }
  if (kind === 'folder') return `the folder ${name}`;
  if (kind === 'tools') return `the tool server ${name}`;
  if (kind !== 'sign-in') return capability;
  return (
    `the sign-in ${name}` +
    (!workflow
      ? ''
      : workflow === 'unsaved'
        ? ', for a saved workflow'
        : ', allowed for this workflow')
  );
}

/** "Photo library" and "photo-library" are the same name to the node. */
export function accessKey(name: string): string {
  return name
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-|-$/g, '');
}

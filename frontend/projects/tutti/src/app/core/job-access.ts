/** What jobs on this computer may use (L2-288). Only the owner's Settings get a path. */
export interface JobFolder {
  readonly name: string;
  readonly path: string;
  readonly access: 'read' | 'write';
}

export interface JobAccess {
  readonly folders: readonly JobFolder[];
}

/** A name that a step can ask for, and the computers that offer it. */
export interface OfferedName {
  readonly name: string;
  readonly computers: readonly string[];
}

export interface OfferedAccess {
  readonly folders: readonly OfferedName[];
}

export const JOB_ACCESS_URL = '/api/node/access';
export const OFFERED_ACCESS_URL = '/api/workflows/access';

/** "Photo library" and "photo-library" are the same name to the node. */
export function accessKey(name: string): string {
  return name.toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '');
}

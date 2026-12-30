import type { ModelTier } from '../core/model-tiers';
import type { WorkflowCard, WorkflowParameter } from '../workflows/workflow';

export interface JobTemplateDefinition {
  title: string;
  prompt: string;
  repository?: { url: string; ref?: string };
  requiredCapabilities?: string[];
  priority?: string;
  maxAttempts?: number;
  pushBranch?: boolean;
  localOnly?: boolean;
  externalOnly?: boolean;
  modelTier?: ModelTier;
  parameters?: WorkflowParameter[];
}

export interface JobTemplate {
  id: string;
  revision: number;
  definition: JobTemplateDefinition;
}

export interface JobTemplateSummary {
  id: string;
  title: string;
  parameterCount: number;
  revision: number;
  modelTier?: ModelTier;
  localOnly?: boolean;
  externalOnly?: boolean;
}

export const jobTemplatesUrl = '/api/jobs/templates';
export const templatedJobUrl = '/api/jobs/templated';

/** Adapts a standalone job into the single virtual WorkflowCard used by parameters.ts and wizard.ts. */
export function toVirtualCard(title: string, prompt: string): WorkflowCard {
  return { id: 1, x: 0, y: 0, title, prompt, after: [] };
}

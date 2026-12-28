/** Ordered model tiers shared by Settings, New job, Job detail, Workflows, and Tablet views (L2-311, L2-312, L2-313). */
export type ModelTier = 'frontier' | 'deep-work' | 'balanced' | 'fast';

export interface ModelTierInfo {
  readonly slug: ModelTier;
  readonly label: string;
}

export const MODEL_TIERS: readonly ModelTierInfo[] = [
  { slug: 'frontier', label: 'Frontier' },
  { slug: 'deep-work', label: 'Deep Work' },
  { slug: 'balanced', label: 'Balanced' },
  { slug: 'fast', label: 'Fast' },
];

export const MODEL_TIER_OPTIONS: readonly { readonly value: ModelTier | ''; readonly label: string }[] = [
  { value: '', label: 'Default' },
  ...MODEL_TIERS.map((t) => ({ value: t.slug, label: t.label })),
];

export type ModelTierMap = Record<ModelTier, string | null>;

export function isModelTier(value: unknown): value is ModelTier {
  return value === 'frontier' || value === 'deep-work' || value === 'balanced' || value === 'fast';
}

export function modelTierLabel(tier: string | null | undefined): string {
  return MODEL_TIERS.find((t) => t.slug === tier)?.label ?? '';
}

export function emptyTierValues(): Record<ModelTier, string> {
  return { frontier: '', 'deep-work': '', balanced: '', fast: '' };
}

export function tierValuesFrom(source: Partial<ModelTierMap> | null | undefined): Record<ModelTier, string> {
  const out = emptyTierValues();
  if (!source) return out;
  for (const { slug } of MODEL_TIERS) {
    const value = source[slug];
    if (typeof value === 'string') out[slug] = value;
  }
  return out;
}

export interface UrlValidationResult {
  readonly ok: boolean;
  readonly normalized: string | null;
  readonly reason: string | null;
}

const ALLOWED_PROTOCOLS = new Set(['https:', 'http:']);

export function validateSafeUrl(raw: string | null | undefined): UrlValidationResult {
  const trimmed = (raw ?? '').trim();
  if (!trimmed) {
    return { ok: false, normalized: null, reason: 'URL cannot be blank.' };
  }

  let parsed: URL;
  try {
    parsed = new URL(trimmed);
  } catch {
    return {
      ok: false,
      normalized: null,
      reason: 'Enter a complete URL starting with http:// or https://.',
    };
  }

  if (!ALLOWED_PROTOCOLS.has(parsed.protocol)) {
    return {
      ok: false,
      normalized: null,
      reason: `Unsafe protocol "${parsed.protocol}" rejected. Use http:// or https://.`,
    };
  }

  return { ok: true, normalized: parsed.toString(), reason: null };
}

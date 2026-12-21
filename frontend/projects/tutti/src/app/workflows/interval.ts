import type { JobMetadataGenerator } from '../core/job-metadata-generator';

export type IntervalResult = { seconds: number; source: 'Prompt API' | 'Local fallback' };
export const intervalError = 'Enter a duration from 1 minute to 365 days.';

const units: [number, string, string][] = [
  [86400, 'day', 'd'],
  [3600, 'hour', 'h'],
  [60, 'minute', 'min'],
  [1, 'second', 's'],
];

export function duration(seconds: number, short = false): string {
  const parts: string[] = [];
  for (const [scale, word, abbreviation] of units) {
    const count = Math.floor(seconds / scale);
    if (count) parts.push(count + ' ' + (short ? abbreviation : word + (count === 1 ? '' : 's')));
    seconds %= scale;
  }
  return parts.join(' ');
}

export function cadence(seconds: number): string {
  return 'Every ' + duration(seconds).replace(/^1 (day|hour|minute)$/, '$1');
}

const names: Record<string, number> = {
  a: 1,
  an: 1,
  one: 1,
  two: 2,
  three: 3,
  four: 4,
  five: 5,
  six: 6,
  seven: 7,
  eight: 8,
  nine: 9,
  ten: 10,
  eleven: 11,
  twelve: 12,
  fifteen: 15,
  twenty: 20,
  thirty: 30,
  forty: 40,
  sixty: 60,
};

const scale: Record<string, number> = { w: 604800, d: 86400, h: 3600, m: 60, s: 1 };

/** Consume the entire expression. A valid prefix cannot rescue a malformed duration. */
function localSeconds(text: string): number | undefined {
  const common: Record<string, number> = {
    hourly: 3600,
    daily: 86400,
    weekly: 604800,
    'twice a day': 43200,
    'twice an hour': 1800,
    'half hour': 1800,
    'half an hour': 1800,
    'quarter hour': 900,
    'quarter of an hour': 900,
  };
  let remaining = text.replace(/^(?:once )?(?:every|each) /, '').replace(/^other /, '2 ');
  if (Object.hasOwn(common, remaining)) return common[remaining];
  remaining = remaining
    .replace(/^(minutes?|hours?|days?|weeks?)$/, '1 $1')
    .replace(/\b[a-z]+\b/g, (word) => (Object.hasOwn(names, word) ? String(names[word]) : word));
  let total = 0;
  while (remaining) {
    const match = remaining.match(
      /^(\d+(?:\.\d+)?)\s*(weeks?|w|days?|d|hours?|hrs?|h|minutes?|mins?|m|seconds?|secs?|s)/,
    );
    if (!match) return undefined;
    total += Number(match[1]) * scale[match[2][0]];
    remaining = remaining.slice(match[0].length).trimStart();
    if (remaining) remaining = remaining.replace(/^(?:,\s*|and\s+)(?=\d)/, '');
  }
  return total;
}

function valid(seconds: unknown): seconds is number {
  return (
    typeof seconds === 'number' && Number.isInteger(seconds) && seconds >= 60 && seconds <= 31536000
  );
}

export async function resolveInterval(
  raw: string,
  model: JobMetadataGenerator,
): Promise<IntervalResult | undefined> {
  const text = raw.trim().toLowerCase().replace(/\s+/g, ' ');
  if (!text || text.length > 160) return;
  // The scheduler only understands elapsed time. Do not turn a calendar rule or a range into a guessed period.
  if (
    /\b(?:at|noon|midnight|today|tomorrow|weekdays?|weekends?|morning|evening|night|months?|years?|mondays?|tuesdays?|wednesdays?|thursdays?|fridays?|saturdays?|sundays?|between|or|to)\b|\d\s*(?:am|pm)\b|:|[-–−]\s*\d/.test(
      text,
    )
  )
    return;
  const local = localSeconds(text);
  if (local !== undefined && !valid(local)) return;
  const inferred = await model.intervalSeconds(text);
  if (valid(inferred) && (local === undefined || local === inferred))
    return { seconds: inferred, source: 'Prompt API' };
  if (valid(local)) return { seconds: local, source: 'Local fallback' };
  return;
}

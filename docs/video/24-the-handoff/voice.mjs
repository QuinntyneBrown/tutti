// Read only public narration from script.md. Network access requires --synthesize.
import { readFileSync, mkdirSync, writeFileSync, existsSync } from 'node:fs';
import { join } from 'node:path';
import { createHash } from 'node:crypto';
import { execFileSync } from 'node:child_process';
import { setTimeout as pause } from 'node:timers/promises';

const root = import.meta.dirname;
const site = 'https://nymbo-kokoro-tts.hf.space';
const call = site + '/gradio_api/call/generate_speech';
export const cache = join(root, '../.cache/24-the-handoff');
const pronunciation = { 'Read for Context': 'Reed for Context', Tutti: 'Toot-tee' };
const scenes = [
  'clock',
  'miss',
  'brief',
  'context',
  'audience',
  'evidence',
  'handoff',
  'line',
  'climb',
  'cost',
  'practice',
  'contest',
  'rule',
  'engineer',
  'suggest',
  'audit',
  'patterns',
  'name',
  'update',
  'move',
  'return',
  'test',
  'open',
];

export function plan() {
  const [header, ...blocks] = readFileSync(join(root, 'script.md'), 'utf8')
    .trim()
    .split(/\r?\n\s*\r?\n/);
  if (header !== '# 24 · The handoff') throw Error('Unexpected film title');
  const parts = [],
    takes = [];
  for (const text of blocks) {
    if (/^## .+$/.test(text)) {
      parts.push(text.slice(3));
      continue;
    }
    const id = scenes[takes.length];
    if (!parts.length || !id || /[\r\n#<>*|\[\]]|https?:/.test(text))
      throw Error('Check script paragraph ' + text);
    const spoken = Object.entries(pronunciation).reduce((s, [key, sound]) => s.replaceAll(key, sound), text);
    const data = [spoken, ['clock', 'miss', 'test', 'open'].includes(id) ? 0.92 : 0.98, 'af_heart'];
    const file = createHash('sha256').update(JSON.stringify(data)).digest('hex').slice(0, 24) + '.wav';
    takes.push({ id, part: parts.length - 1, text, data, file });
  }
  if (takes.length !== scenes.length || parts.length !== 5)
    throw Error('Expected 23 scenes and five chapters');
  return { parts, takes };
}

async function request(url, options = {}) {
  const res = await fetch(url, { redirect: 'error', signal: AbortSignal.timeout(150_000), ...options });
  if (!res.ok) throw Error('Hugging Face HTTP ' + res.status);
  return res;
}

async function synthesize(data) {
  const ticket = await request(call, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ data }),
  });
  const { event_id } = await ticket.json();
  if (!/^[a-f0-9]+$/.test(event_id)) throw Error('Missing event ID');
  const events = await (await request(call + '/' + event_id)).text();
  const json = events.match(/event: complete\r?\ndata: (.+)/)?.[1];
  if (!json) throw Error('Speech request did not complete. Check the Space and usage limit.');
  const url = JSON.parse(json)[0]?.url;
  if (!url?.startsWith(site + '/gradio_api/')) throw Error('Unexpected media URL');
  const playlist = await (await request(url)).text();
  if (!playlist.includes('#EXT-X-ENDLIST')) throw Error('Incomplete audio');
  const chunks = [];
  for (const file of playlist.split(/\r?\n/).filter((line) => line && !line.startsWith('#'))) {
    if (!/^[a-zA-Z0-9-]+\.aac$/.test(file)) throw Error('Unexpected audio segment');
    const segment = await request(new URL(file, url));
    chunks.push(Buffer.from(await segment.arrayBuffer()));
  }
  const pcm = execFileSync(
    'ffmpeg',
    [
      '-v',
      'error',
      '-f',
      'aac',
      '-i',
      'pipe:0',
      '-ar',
      '24000',
      '-ac',
      '1',
      '-c:a',
      'pcm_s16le',
      '-f',
      'wav',
      'pipe:1',
    ],
    { input: Buffer.concat(chunks), maxBuffer: 8 * 1024 ** 2 },
  );
  if (pcm.length < 48000 || pcm.subarray(0, 4).toString() !== 'RIFF') throw Error('Short take');
  return pcm;
}

if (import.meta.main) {
  const [mode, ...only] = process.argv.slice(2);
  if (!['--dry-run', '--synthesize'].includes(mode)) throw Error('Use --dry-run or --synthesize [scene ...]');
  const film = plan();
  const words = film.takes
    .map((t) => t.text)
    .join(' ')
    .split(/\s+/).length;
  console.log({
    chapters: film.parts.length,
    takes: film.takes.length,
    words,
    estimatedSpeechSeconds: Math.round(words / 2.55),
  });
  if (mode === '--synthesize') {
    mkdirSync(cache, { recursive: true });
    for (const take of film.takes) {
      const wav = join(cache, take.file);
      if (existsSync(wav) || (only.length && !only.includes(take.id))) continue;
      const bytes = await synthesize(take.data);
      writeFileSync(wav, bytes);
      console.log('Recorded', take.id, (bytes.length / 48000).toFixed(2), 's');
      await pause(1500);
    }
    writeFileSync(join(cache, 'takes.json'), JSON.stringify(film, null, 2));
  }
}

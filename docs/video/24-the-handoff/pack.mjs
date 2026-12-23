// Build the master and four individually playable cuts without transcoding the master.
import {
  readFileSync,
  statSync,
  writeFileSync,
  renameSync,
  mkdirSync,
  existsSync,
  linkSync,
  mkdtempSync,
  rmSync,
} from 'node:fs';
import { join } from 'node:path';
import { execFileSync } from 'node:child_process';
import { strict as assert } from 'node:assert';
import { cache, plan } from './voice.mjs';

const root = import.meta.dirname;
const fps = 30,
  samples = 48000 / fps;
const stamp = (n) => String(n).padStart(5, '0') + '.png';
const timing = JSON.parse(readFileSync(join(root, 'timing.js'), 'utf8').split(' = ')[1].trim().slice(0, -1));
const total = Math.round(timing.duration * fps);
const parts = timing.parts.map((title, i) => ({
  title,
  start: Math.ceil(timing.scenes.find((s) => s.part === i).start * fps),
}));
const starts = parts.map((p) => p.start);
const film = '24-the-handoff';
const names = [
  film,
  '01-read-for-context',
  '02-hill-climb-on-my-judgment',
  '03-principal-engineer',
  '04-release-watch',
];
const ffmpeg = process.env.FFMPEG_PATH || 'ffmpeg';
const meta = join(cache, 'chapters.ffmeta');
const ending = 64;
const audio = join(cache, 'master.wav');
const crf = Number(process.env.FILM_CRF || 16);

assert.equal(total, 5400);
assert.deepEqual(
  plan().takes.map((t) => t.text),
  timing.lines.map((t) => t.text),
);
assert.deepEqual(starts, [0, 579, 1768, 2990, 3858]);
writeFileSync(
  meta,
  ';FFMETADATA1\n' +
    parts
      .map(
        ({ title, start }, i) =>
          '[CHAPTER]\nTIMEBASE=1/30\nSTART=' +
          start +
          '\nEND=' +
          (starts[i + 1] ?? total) +
          '\ntitle=' +
          title +
          '\n',
      )
      .join(''),
);

const clips = [
  [['frames', 0, total]],
  [
    ['frames', starts[1], starts[2]],
    ['left', 0, ending, total - ending],
  ],
  [
    ['frames', starts[2], starts[3]],
    ['right', 0, ending, total - ending],
  ],
  [
    ['frames', starts[3], starts[4]],
    ['right', 0, ending, total - ending],
  ],
  [
    ['frames', 0, Math.ceil(20 * timing.beat * fps)],
    ['frames', starts[4], total],
  ],
];

function pack(i) {
  const spans = clips[i];
  const folder = i ? join(root, 'chapters') : root;
  mkdirSync(folder, { recursive: true });
  const tmp = join(cache, names[i] + '.partial.mp4');
  const out = join(folder, names[i] + '.mp4');
  const inputs = [],
    filters = [],
    pieces = [];
  const work = mkdtempSync(join(cache, 'sequence-'));
  try {
    let size = 0;
    for (const [index, [dir, start, end, sound = start]] of spans.entries()) {
      const n = end - start;
      size += n;
      // Keep the demuxer inside this cut, even while Blender is working on adjacent shots.
      const folder = join(work, String(index));
      mkdirSync(folder);
      for (let frame = start; frame < end; frame++) {
        const path = join(cache, dir, stamp(frame));
        if (!existsSync(path)) throw Error('Missing ' + path);
        linkSync(path, join(folder, stamp(frame - start)));
      }
      const v = 2 * index,
        a = v + 1;
      inputs.push(
        '-framerate',
        String(fps),
        '-start_number',
        '0',
        '-t',
        String(n / fps),
        '-i',
        join(folder, '%05d.png'),
        '-ss',
        String(sound / fps),
        '-t',
        String(n / fps),
        '-i',
        audio,
      );
      filters.push('[' + v + ':v]trim=end_frame=' + n + ',setsar=1,setpts=PTS-STARTPTS[v' + index + ']');
      filters.push(
        '[' +
          a +
          ':a]atrim=end_sample=' +
          n * samples +
          ',asetpts=PTS-STARTPTS' +
          (i ? ',afade=t=in:d=0.018,afade=t=out:st=' + (n / fps - 0.021) + ':d=0.02' : '') +
          '[a' +
          index +
          ']',
      );
      pieces.push('[v' + index + '][a' + index + ']');
    }
    filters.push(
      pieces.join('') + 'concat=n=' + spans.length + ':v=1:a=1[video][audio]',
      '[video]scale=out_color_matrix=bt709:in_range=pc:out_range=tv,format=yuv420p[picture]',
    );
    if (!i) inputs.push('-i', meta);
    console.log(names[i], size, 'frames, CRF', crf);
    execFileSync(
      ffmpeg,
      [
        '-nostdin',
        '-v',
        'error',
        '-xerror',
        '-y',
        ...inputs,
        '-filter_complex',
        filters.join(';'),
        '-map',
        '[picture]',
        '-map',
        '[audio]',
        '-map_metadata',
        i ? '-1' : '2',
        '-map_chapters',
        i ? '-1' : '2',
        '-c:v',
        'libx264',
        '-preset',
        'slow',
        '-crf',
        String(crf),
        '-pix_fmt',
        'yuv420p',
        '-r',
        '30',
        ...(!i ? ['-force_key_frames', starts.map((j) => j / fps).join(',')] : []),
        '-colorspace',
        'bt709',
        '-color_primaries',
        'bt709',
        '-color_trc',
        'bt709',
        '-c:a',
        'aac',
        '-b:a',
        '224k',
        '-ar',
        '48000',
        '-movflags',
        '+faststart',
        '-metadata',
        'title=' + (i ? parts[i].title : 'The handoff') + ' · Tutti',
        '-metadata',
        'artist=Tutti',
        '-metadata',
        'comment=Music by u_98673jp944 · Port of Spain Carnival Flow · Pixabay 330709',
        tmp,
      ],
      { stdio: 'inherit' },
    );
    const probe = JSON.parse(
      execFileSync('ffprobe', ['-v', 'error', '-show_streams', '-show_chapters', '-of', 'json', tmp]),
    );
    assert.equal(probe.streams.filter((s) => s.codec_type === 'subtitle').length, 0);
    const video = probe.streams.find((s) => s.codec_type === 'video');
    const sound = probe.streams.find((s) => s.codec_type === 'audio');
    assert.deepEqual(
      [video.codec_name, video.width, video.height, video.avg_frame_rate, +video.nb_frames],
      ['h264', 1920, 1080, '30/1', size],
    );
    assert.deepEqual([sound.codec_name, +sound.sample_rate, sound.channels], ['aac', 48000, 2]);
    assert.ok(Math.abs(+sound.duration - size / fps) < 0.023);
    assert.deepEqual(
      probe.chapters.map((c) => c.tags.title),
      i ? [] : parts.map((p) => p.title),
    );
    if (!i)
      assert.deepEqual(
        probe.chapters.map((c) => Math.round(+c.start_time * fps)),
        starts,
      );
    const bytes = statSync(tmp).size;
    console.log((bytes / 1e6).toFixed(2), 'MB ·', video.duration, 'seconds');
    assert.ok(bytes < 100 * 1024 * 1024, 'Exceeds the per-file limit, increase FILM_CRF');
    execFileSync(
      ffmpeg,
      ['-nostdin', '-v', 'error', '-xerror', '-i', tmp, '-map', '0:v', '-map', '0:a', '-f', 'null', '-'],
      { stdio: 'inherit' },
    );
    renameSync(tmp, out);
    console.log(out);
  } finally {
    rmSync(work, { recursive: true, force: true });
  }
}
const ids = process.argv.slice(2);
for (const key of ids.length ? ids : ['0', '1', '2', '3', '4']) {
  assert.match(key, /^[0-4]$/);
  pack(+key);
}

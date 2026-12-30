// L2-001 AC8. Pin the fetched tree so local edits and concurrent fetches cannot change selection.
import { execFileSync } from 'node:child_process';

const git = (...args) => execFileSync('git', args, { encoding: 'utf8' });
const commit = git('rev-parse', '--verify', 'refs/remotes/origin/main^{commit}').trim();
const paths = git('ls-tree', '-z', '--name-only', commit, 'docs/issues/')
  .split('\0')
  .filter(path => /^docs\/issues\/\d+-[^/]+\.md$/.test(path))
  .sort((a, b) => parseInt(b.split('/')[2], 10) - parseInt(a.split('/')[2], 10));

for (const path of paths) {
  const text = git('show', commit + ':' + path);
  const meta = text.split(/\r?\n/).find(line => line.startsWith('**Status:**'));
  if (!meta) continue;
  const fields = meta.split('·').map(field => field.trim());
  if (!fields.includes('**Status:** Open') || !fields.includes('**Type:** Slice')) continue;
  const os = fields.find(field => field.startsWith('**OS:**'));
  if (os && os.slice('**OS:**'.length).trim() !== process.platform) continue;
  console.log(path);
  break;
}

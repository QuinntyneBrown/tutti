// Traces to L2-091, L2-094 and L2-098. No live factory or repository access.
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';

const file = new URL('../docs/workflows/improve-software-development.workflow.json', import.meta.url);
const { format, version, definition } = JSON.parse(readFileSync(file, 'utf8'));
const { cards, parameters } = definition;
const meter = cards[2].prompt.split('```python\n')[1].split('```')[0];

test('portable improvement workflow passes state to each local coordinator and binds every wizard answer', () => {
  assert.equal(format, 'tutti.workflow');
  assert.equal(version, 1);
  assert.equal(definition.title, 'Improve Software Development');
  assert.equal(definition.localOnly, true);
  assert.equal(definition.requiredAgent, 'codex');
  assert.equal(cards.length, 12);
  for (const [i, card] of cards.entries()) {
    assert.equal(card.id, i + 1);
    assert.deepEqual(card.after, i ? [i] : []);
    assert.deepEqual(card.filesFrom ?? [], card.after);
    assert.match(card.prompt, /state\.json/);
    assert.equal(card.loop, undefined);
  }
  assert.equal(parameters.length, 12);
  for (const [i, p] of parameters.entries()) {
    assert.equal(p.wizard.order, i + 1);
    assert.ok(p.defaultValue && cards[0].prompt.includes('{{' + p.name + '}}'));
  }
  const digest = createHash('sha256').update(meter).digest('hex');
  for (const id of [4, 10, 11]) assert.ok(cards[id - 1].prompt.includes(digest));
});

test('embedded meter times pinned replicas and rejects duplicates, failures and missing stages', () => {
  const check = `
import tempfile, os
with tempfile.TemporaryDirectory() as directory:
    original = os.getcwd()
    os.chdir(directory)
    cfg = dict(app="https://github.com/example/app.git", sha="a"*40, command="node run.mjs", tier="fast",
               workers=[dict(id=str(i), caps=["agent:codex", "tool:node"]) for i in range(3)])
    def mock(path, body=None):
        if path == "jobs":
            i = int(body["dedupKey"].split("-")[-1])
            assert body["localOnly"] == (i == 0)
            assert body["repository"]["ref"] == cfg["sha"]
            assert body["modelTier"] == "fast"
            return dict(jobId=str(uuid.UUID(int=i)))
        i = str(uuid.UUID(path.split("/")[-1]).int)
        stats = dict(host=i, build=1, test=2, deploy=3, total=6)
        return dict(node=i, status="Succeeded", result=dict(output=json.dumps(stats)))
    for n in [1, 3]:
        rows = wave(mock, cfg, "test", n)
        assert valid(rows, cfg, n) and all(row["seconds"] >= 0 for row in rows)
    rows[1]["node"] = "0"
    assert not valid(rows, cfg, 3)
    rows[1]["node"] = "1"
    rows[1]["status"] = "Failed"
    assert not valid(rows, cfg, 3)
    rows[1]["status"] = "Succeeded"
    del rows[1]["stats"]["deploy"]
    assert not valid(rows, cfg, 3)
    assert score([16, 18, 17], [39, 41, 40], 3, 85) == (17, 51, 43.35, 40, True)
    assert score([10]*3, [27, 27, 24], 3, 85)[-1] is False
    assert score([10], [25.5], 3, 85)[-1] is True
    os.chdir(original)
`;
  const result = spawnSync(process.platform === 'win32' ? 'python' : 'python3', ['-I', '-c', meter + check], { encoding: 'utf8' });
  assert.equal(result.status, 0, result.stderr || result.error?.message);
});

// L2-094 AC7
test('the experiment declares its numeric limits before the coordinator starts', () => {
  const ranges = Object.fromEntries(parameters.filter(p => p.integerRange).map(p => [p.name, p.integerRange]));
  assert.deepEqual(ranges, {
    MachineCount: { minimum: 2 },
    TargetPercent: { minimum: 1, maximum: 100 },
    MaxRounds: { minimum: 0, maximum: 10 },
    Repetitions: { minimum: 1 },
  });
});

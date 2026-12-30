# Traces to L2-333
import runpy
import unittest
from pathlib import Path

planner = runpy.run_path(str(Path(__file__).resolve().parents[1] / 'scripts/tutti-plan'))


class AgentPlanning(unittest.TestCase):
    def test_fit_only_approved_work_in_compatible_nonoverlapping_gaps(self):
        machines = [{"id": "a", "local": True, "capabilities": ["agent:test"], "reason": "ready"}]
        gaps = [{"node": "a", "slot": 1, "start": "2026-01-01T00:00:00Z", "end": "2026-01-01T01:00:00Z"}]
        tasks = [{"id": "review", "minutes": 30, "after": ["compile"]},
                 {"id": "unsupported", "minutes": 10, "requires": ["gpu"]},
                 {"id": "compile", "minutes": 30, "requires": ["agent:test"]},
                 {"id": "too long", "minutes": 120}]
        result = planner['fit'](tasks, gaps, machines)
        self.assertEqual([t['id'] for t in result['placements']], ['compile', 'review'])
        self.assertEqual(result['placements'][0]['end'], result['placements'][1]['start'])
        self.assertEqual(set(result['unplaced']), {'too long', 'unsupported'})
        self.assertEqual(result['remainingSlotHours'], 0)

    def test_no_claim_of_speedup_without_successful_baseline(self):
        report = planner['performance']([], 24, False)
        self.assertIsNone(report['ratio'])
        self.assertFalse(report['targetMet'])

    def test_timestamps_and_adjacent_windows(self):
        now = planner['instant']('2026-01-03T00:00:00.0000001Z')
        prior = dict(status='Succeeded', end='2026-01-01T21:02:51.08+00:00')
        recent = dict(status='Succeeded', end='2026-01-02T00:00:00Z')
        attempts = [prior] + [recent]*10
        self.assertEqual(planner['performance'](attempts, 24, False, now)['ratio'], 10)
        self.assertFalse(planner['performance'](attempts, 24, True, now)['targetMet'])

    def test_missing_prerequisites_and_cycles_never_consume_capacity(self):
        tasks = [dict(id='a', minutes=5, after=['b']), dict(id='b', minutes=5, after=['a'])]
        self.assertEqual(planner['fit'](tasks, [], [])['unplaced'], ['a', 'b'])
        with self.assertRaises(ValueError):
            planner['fit']([tasks[0], tasks[0]], [], [])

    def test_failed_check_is_not_offline_and_never_retries_a_job(self):
        class Api:
            def __init__(self):
                self.calls = []

            def request(self, path, body=None):
                self.calls.append(path)
                if path == '/diagnostics/paths':
                    return {'peers': [{'id': 'a', 'confirmed': False}]}
                return {'computers': [{'id': 'a', 'local': False, 'reason': 'offline'}]}
        api = Api()
        report = planner['diagnose'](api, True, True)
        self.assertEqual(report['workers'][0]['pathCheck'], 'unconfirmed')
        self.assertEqual(api.calls.count('/diagnostics/repair'), 1)
        self.assertEqual(api.calls[-1], '/diagnostics')
        self.assertTrue(all(path.startswith('/diagnostics') for path in api.calls))


if __name__ == '__main__':
    unittest.main()

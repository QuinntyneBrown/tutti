/* data.js: invented workflows and runs, at the volume of a busy real factory (25 workflows, 60+ runs).
   The clock is fixed so every design shows the same moment.
   history: newest first. R running, Q queued, P paused, V needs review, S succeeded, G completed with gaps,
   F failed, C cancelled. at: when the newest run started. every: hours between runs. mins: a typical run. */
(function () {
  var NOW = new Date(2026, 11, 27, 9, 30);
  var STATUS = { R: 'Running', Q: 'Queued', P: 'Paused', V: 'Needs review', S: 'Succeeded', G: 'Completed with gaps', F: 'Failed', C: 'Cancelled' };

  function at(day, hour, minute) { return new Date(2026, 11, day, hour, minute || 0); }

  var workflows = [
    { id: 'release', project: 'Invoice Studio', name: 'Staging release', jobs: 8, history: 'PSSFSS', at: at(27, 7, 10), every: 26, mins: 95, pinned: true,
      reason: 'Approve the configuration to deploy', done: 5 },
    { id: 'export', project: 'Invoice Studio', name: 'Invoice export', jobs: 3, history: 'SSSSSSSS', at: at(27, 6, 0), every: 24, mins: 22, pinned: true,
      schedule: { label: 'Every day', next: at(28, 6, 0) } },
    { id: 'features', project: 'Invoice Studio', name: 'Build open issues', jobs: 16, history: 'RSFS', at: at(27, 6, 27), every: 31, mins: 240, done: 9, pinned: true },
    { id: 'mocks', project: 'Invoice Studio', name: 'Implement HTML mocks', jobs: 6, history: 'SS', at: at(23, 14, 5), every: 40, mins: 70 },
    { id: 'coverage', project: 'Invoice Studio', name: 'Coverage review', jobs: 1, history: 'SF', at: at(22, 11, 0), every: 1, mins: 14 },

    { id: 'visuals', project: 'Harbour', name: 'Visual research', jobs: 32, history: 'FFS', at: at(26, 21, 40), every: 20, mins: 310,
      reason: 'Job 19 of 32 timed out after 2 hours', done: 18 },
    { id: 'world', project: 'Harbour', name: 'Character and world designs', jobs: 30, history: 'SFFS', at: at(24, 22, 20), every: 15, mins: 280 },
    { id: 'gallery', project: 'Harbour', name: 'Gallery and design system', jobs: 16, history: 'SFFFF', at: at(24, 9, 0), every: 3, mins: 88 },
    { id: 'story', project: 'Harbour', name: 'Story and sound', jobs: 9, history: 'S', at: at(23, 12, 11), every: 24, mins: 120 },
    { id: 'naval', project: 'Harbour', name: 'Multiplayer trial', jobs: 11, history: 'CC', at: at(24, 2, 2), every: 2, mins: 9 },

    { id: 'prices', project: 'Field guide', name: 'Weekly price refresh', jobs: 3, history: 'RSS', at: at(27, 9, 6), every: 168, mins: 45, done: 1,
      schedule: { label: 'Every 7 days', next: new Date(2027, 0, 3, 9, 6) } },
    { id: 'logos', project: 'Field guide', name: 'Logo options', jobs: 12, history: 'S', at: at(25, 5, 6), every: 24, mins: 64 },
    { id: 'guide', project: 'Field guide', name: 'Site from research to launch', jobs: 17, history: 'SFFF', at: at(24, 13, 30), every: 4, mins: 200 },

    { id: 'demand', project: 'Research', name: 'Demand and supply study', jobs: 24, history: 'VS', at: at(26, 23, 15), every: 74, mins: 330,
      reason: 'Check 6 proposed tasks', done: 11 },
    { id: 'landscape', project: 'Research', name: 'Photography market', jobs: 23, history: 'GS', at: at(24, 15, 43), every: 30, mins: 260 },
    { id: 'community', project: 'Research', name: 'Community interviews', jobs: 4, history: 'S', at: at(23, 0, 39), every: 24, mins: 52 },
    { id: 'feasibility', project: 'Research', name: 'After-hours shop feasibility', jobs: 4, history: '', mins: 40 },

    { id: 'network', project: 'Platform', name: 'Network reliability', jobs: 20, history: 'SFSS', at: at(27, 1, 0), every: 24, mins: 105,
      schedule: { label: 'Every day', next: at(28, 1, 0) } },
    { id: 'checkpoints', project: 'Platform', name: 'Publish checkpoints', jobs: 8, history: 'RFFC', at: at(27, 0, 56), every: 9, mins: 560, done: 6 },
    { id: 'pushaccess', project: 'Platform', name: 'Verify push access', jobs: 1, history: 'SSSF', at: at(22, 12, 56), every: 1, mins: 6 },
    { id: 'mission', project: 'Platform', name: 'Operator screens', jobs: 21, history: 'SSSS', at: at(23, 3, 51), every: 1, mins: 38 },
    { id: 'epics', project: 'Platform', name: 'Parallel epics', jobs: 1, history: 'C', at: at(22, 0, 18), every: 24, mins: 400 },

    { id: 'films', project: 'Films', name: 'Narrated journey films', jobs: 32, history: 'FFS', at: at(23, 21, 41), every: 12, mins: 190,
      reason: 'The narration service refused the sign-in', done: 7 },
    { id: 'deals', project: 'Films', name: 'Seasonal deals video', jobs: 6, history: 'S', at: at(26, 2, 53), every: 24, mins: 75 },
    { id: 'invite', project: 'Films', name: 'Event invitation', jobs: 2, history: 'S', at: at(22, 8, 24), every: 24, mins: 18,
      schedule: { label: 'Once', next: at(27, 18, 0) } }
  ];

  var runs = [];
  workflows.forEach(function (w, n) {
    w.runs = w.history.split('').map(function (code, i) {
      var start = new Date(w.at.getTime() - i * w.every * 3600000);
      var open = 'RQPV'.indexOf(code) >= 0;
      var wobble = 0.7 + ((n * 7 + i * 5) % 9) / 14;                      // steady, not random
      var mins = Math.max(3, Math.round(w.mins * wobble * (code === 'F' ? 0.6 : code === 'C' ? 0.3 : 1)));
      var end = open ? null : new Date(Math.min(NOW - 300000, start.getTime() + mins * 60000));
      var done = code === 'S' || code === 'G' ? w.jobs : i === 0 && w.done !== undefined ? w.done : Math.floor(w.jobs * 0.4);
      var run = { id: w.id + '-' + (w.history.length - i), workflow: w, status: STATUS[code], code: code, start: start, end: end, done: done, jobs: w.jobs, open: open,
        reason: i === 0 && w.reason ? w.reason : code === 'F' ? 'A job ended with an agent error' : '' };
      runs.push(run);
      return run;
    });
    w.last = w.runs[0];
    // Only the newest run can need the owner: a later success settles an earlier failure.
    w.needsYou = !!w.last && 'PVF'.indexOf(w.last.code) >= 0;
  });
  runs.sort(function (a, b) { return b.start - a.start; });

  window.WF = { NOW: NOW, workflows: workflows, runs: runs, projects: ['Invoice Studio', 'Harbour', 'Field guide', 'Research', 'Platform', 'Films'] };
})();

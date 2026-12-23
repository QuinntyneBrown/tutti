// Screen changes follow the filmed clicks. Each row is the outgoing shot and its last gesture.
// Times refer to the master clock and include the spoken lead-in.
export const workflowCuts = [
  {
    key: 'read',
    instrument: 'context',
    part: 1,
    title: ['Read for', 'Context'],
    start: 9,
    desk: 11.5,
    fields: ['Audience', 'Last seen', 'Evidence', 'Decision', 'Format'],
    steps: [
      ['templates', 'read', 28.24],
      ['read-editor', 'wizard', 30.88],
      ['read-Audience', 'go', 35.2],
      ['read-LastSeen', 'go', 38.28],
      ['read-Evidence', 'go', 42.14],
      ['read-Decision', 'go', 43.79],
      ['read-Format', 'go', 46.79],
      ['read-review', 'go', 51.88],
    ],
  },
  {
    key: 'hill',
    instrument: 'climb',
    part: 2,
    title: ['Hill Climb on', 'My Judgment'],
    start: 27.5,
    desk: 29.5,
    fields: [
      'Decision',
      'Error costs',
      'Starting point',
      'Practice cases',
      'Your decisions',
      'Unseen cases',
      'Answer key',
    ],
    steps: [
      ['templates', 'hill', 64.25],
      ['hill-editor', 'wizard', 65.96],
      ['hill-Decision', 'go', 68.89],
      ['hill-ErrorCosts', 'tip', 70.41],
      ['hill-cost-tip', 'go', 72.41],
      ['hill-StartingPoint', 'go', 73.66],
      ['hill-PracticeEvidence', 'go', 75.57],
      ['hill-PracticeAnswers', 'go', 78.22],
      ['hill-HoldoutEvidence', 'go', 80.02],
      ['hill-HoldoutAnswers', 'go', 81.52],
      ['hill-review', 'go', 83.48],
    ],
  },
  {
    key: 'test',
    instrument: 'engineer',
    part: 3,
    title: ['Principal', 'Engineer'],
    start: 46.5,
    desk: 48.25,
    fields: ['Workload', 'Goal', 'Quality bar'],
    steps: [
      ['templates', 'test', 104.57],
      ['test-editor', 'wizard', 105.9],
      ['test-Workload', 'go', 110.13],
      ['test-empty', 'ask', 112.32],
      ['test-response', 'use', 115.46],
      ['test-Goal', 'go', 118.9],
      ['test-QualityBar', 'go', 122.39],
      ['test-review', 'preview', 123.68],
      ['test-preview', 'go', 125.43],
    ],
  },
];

export const countExamples = [
  { name: 'v1', choices: ['YES', 'YES', 'NO', 'YES', 'NO', 'NO'] },
  { name: 'v2', choices: ['YES', 'NO', 'YES', 'YES', 'YES', 'NO'] },
  { name: 'v3', choices: ['YES', 'NO', 'YES', 'NO', 'NO', 'NO'] },
];
export function practice(answers) {
  const input = answers['Hill Climb on My Judgment'];
  const costs = JSON.parse(input.ErrorCosts.answer);
  const key = input.PracticeAnswers.answer.split('\n').map((s) => s.split('|')[1]);
  return countExamples.map(({ name, choices }) => ({
    name,
    cost: choices.reduce((n, v, i) => n + costs[key[i]][v], 0),
  }));
}

// The dashboard guide and foley share these coordinates on a 1280 × 720 canvas.
export const actions = [
  [138.64, 595, 90, 'menu'],
  [141.28, 616, 175, 'duplicate'],
  [142.13, 571, 362, 'name'],
  [144.08, 795, 455, 'create'],
  [145.77, 1041, 89, 'edit'],
  [146.87, 551, 400, 'events'],
  [148.13, 988, 393, 'faults'],
  [149.18, 842, 464, 'title'],
  [152.83, 684, 376, 'lift'],
  [154.05, 396, 270, 'drop'],
  [154.86, 989, 321, 'wide'],
  [156.23, 1034, 630, 'save'],
  [160.16, 612, 91, 'menu'],
  [160.87, 609, 133, 'overview'],
  [161.79, 625, 88, 'menu'],
  [162.37, 615, 173, 'release'],
  [174.06, 376, 222, 'job'],
];
export const finalSwipe = 175.33;
export function sounds() {
  const list = [];
  for (const part of workflowCuts) {
    list.push([(part.desk * 240) / 112, 'whip', 1]);
    for (const [, key, at] of part.steps) list.push([at, key === 'tip' ? 'tick' : 'click', 0.35]);
    list.push([part.steps.at(-1)[2] + 0.24, 'whip', 1]);
  }
  for (const p of [0.155, 0.402, 0.649, 0.819]) {
    list.push([(27.5 * 240) / 112 + (p * 150) / 30, p < 0.79 ? 'beat' : 'tick', p * 0.75]);
  }
  for (const at of [32.88, 33.36, 33.72, 34.16, 34.42, 34.55, 34.61, 34.68, 34.74])
    list.push([at, 'click', 0.22]);
  for (const at of [54.72, 86.26, 88.2, 94.23, 112.71, 115.7, 126.83]) list.push([at, 'bell', -0.15]);
  for (const at of [87.78, 92.14]) list.push([at, 'whip', 1]);
  for (let j = 0; j < 4; j++) list.push([89.32 + (j * 60) / 112, 'tick', -0.4 + j * 0.26]);
  for (const [at, x, , action] of actions)
    list.push([at, action === 'drop' ? 'beat' : 'click', (x - 640) / 960]);
  for (const s of [
    132.78, 134.35, 142.49, 142.62, 142.74, 142.81, 142.94, 143.06, 143.21, 143.37, 149.82, 149.92, 150.01,
    150.17, 150.29, 150.39, 150.44, 150.63, 150.78, 150.93,
  ])
    list.push([s, 'click', 0.23]);
  for (const s of [144.18, 156.47, 158.68, 162.7, 174.21, 178.38]) list.push([s, 'bell', -0.08]);
  list.push(
    [167.86, 'whip', -1],
    [169.21, 'whip', 1],
    [168.73, 'tick', -0.2],
    [136.07142857, 'whip', 1],
    [finalSwipe, 'swipe', 1],
    [152.03, 'tick', 0.26],
    [159, 'tick', 0.17],
  );
  return list;
}

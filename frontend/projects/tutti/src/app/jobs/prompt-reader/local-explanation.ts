// Offline fallback for unsaved text. Prefer the task over a shared policy preamble.
// Never infer a deadline, deliverable or successful outcome from a short request.
export function localExplanation(prompt: string): string {
  const task = prompt.split(/^@task\s*$/im).at(-1)!.replace(/^@[\w-]+\s*$/gm, '').trim() || prompt.trim();
  const sentences = task.split(/\n+|(?<=[.!?])\s+/).map(line => line.trim()).filter(Boolean);
  const words = [...new Set(sentences)].join(' ').split(/\s+/);
  if (words.length > 50) {
    // Keep both the assignment and the final instructions, marking omitted text.
    let split = 36;
    while (split > 20 && !/[.!?]$/.test(words[split - 1])) split--;
    if (split === 20) split = 32;
    return words.slice(0, split).join(' ') + '… ' + words.slice(split - 50).join(' ');
  }
  if (!/[.!?]$/.test(words.at(-1)!)) words[words.length - 1] += '.';
  const action = words[0].toLowerCase();
  const focus = /^(check|verify|test|audit|review|compare)$/.test(action)
    ? 'The requested work is a check. Look for findings and evidence in the result.'
    : /^(create|build|write|produce|generate|draft)$/.test(action)
      ? 'The request calls for a new deliverable. Review the finished output against these instructions.'
      : 'This is the requested work. The job result will show what the agent actually did.';

  const context = [
    focus,
    'The agent receives the full prompt, including any constraints stated there.',
    'Review the job settings for execution details outside this request.',
    'Check the run status separately to see whether the job finished.',
  ];
  // Choose whole sentences, varying the lead-in to fit the available space.
  const leads = ['', 'Task', 'Requested task', 'The requested task', 'The job asks for',
    'The job has this goal', 'The agent receives this specific request',
    'The following instructions describe the requested work',
    'This job gives the agent the following task', 'This job asks the agent to do the following',
    'This job gives the agent the following instructions to follow',
    'The following instructions describe what the agent is asked to do'];
  for (const note of context) {
    const parts = note.split(' ');
    if (words.length + parts.length <= 50) words.push(...parts);
  }
  const lead = leads.find(s => (s ? s.split(' ').length : 0) === 50 - words.length);
  return (lead ? lead + ': ' : '') + words.join(' ');
}

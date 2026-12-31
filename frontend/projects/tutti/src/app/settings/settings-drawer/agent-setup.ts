import type { AgentStatus } from '../../core/node-info';
import { resumeTime } from '../../core/job-view';

const guides = {
  claude: 'https://code.claude.com/docs/en/setup',
  codex: 'https://developers.openai.com/codex/cli/',
  agy: 'https://antigravity.google/docs/getting-started/?tab=cli',
  copilot: 'https://docs.github.com/en/copilot/how-tos/copilot-cli/set-up-copilot-cli/install-copilot-cli',
};

const actions = new Map([
  ['not-probed', ['Not checked yet', 'Choose Check again to check the agents on this computer.']],
  ['not-found', ['Not found', 'Install the command-line tool for the user running Tutti. If already installed, check that this user can run it.']],
  ['invalid-override', ['Invalid path', 'Correct the executable path in the agent configuration or environment.']],
  ['account-mismatch', ['Wrong computer account', 'Use an installation owned by the user running Tutti.']],
  ['probe-timeout', ['Check timed out', 'Check that the agent responds in a terminal, then try again.']],
  ['probe-failed', ['Check failed', 'Check that the agent can report its version in a terminal.']],
  ['signed-out', ['Signed out', 'Complete account setup in the agent itself, then check again.']],
  ['login-unknown', ['Account unverified', 'Check the account in the agent itself, then try again.']],
  ['unknown', ['Installed · account unverified', 'Tutti could not verify the account. Check it in the agent itself.']],
  ['usage-limit', ['Usage limit', 'Wait for the limit to reset or choose another agent.']],
  ['ready', ['Ready', 'The agent confirmed its account. Job acceptance is controlled separately.']],
]);

/** The worker knows which templates are built in. A matching name alone is insufficient. */
export function agentSetup(agent: AgentStatus) {
  const state = agent.reason ?? agent.readiness ?? (agent.installed ? 'unknown' : 'not-probed');
  const [label, hint] = actions.get(state) ?? ['Check needed', 'Check this agent in a terminal, then try again.'];
  const status = state === 'usage-limit' && agent.resumesAt
    ? `${label} · Resumes about ${resumeTime(agent.resumesAt)}` : label;
  const provider = agent.setupProvider;
  const guide = provider && Object.hasOwn(guides, provider) ? guides[provider] : null;
  return { status, hint, guide, ready: state === 'ready' };
}

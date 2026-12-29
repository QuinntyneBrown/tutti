# Automatic provider fallback

On 29 December 2026, the local Mac completed two jobs through agy. Claude reached its weekly usage limit on the first job. Tutti started agy **24 ms after Claude exited** and sent the second job directly to agy. Both returned exactly `FALLBACK_OK` with exit code 0. Neither consumed a retry.

## Configuration and scope

Tested Tutti 0.1.286 (`cea197a0`), Claude Code 2.1.358 and agy 1.6.4 via the local owner API at `https://tutti.local`. All three providers advertised availability before the test.

| Local setting | Before | Saved |
| --- | --- | --- |
| Agent priority | codex → claude → agy | claude → agy → codex |
| Preference label | default-provider-codex | default-provider-claude |

Priority controls selection. Changing priority alone left the old Codex label in place. I corrected the label through the owner settings API and verified the advertised preference. Claude remained preferred even while its live capability was withdrawn. Codex stayed enabled as a third choice. No worker changes were needed.

Each probe was a standalone local-only job with one allowed attempt, a 120-second limit, no repository, no model tier and no required agent. The prompt asked for a fixed reply without tools or file access. Separate deduplication keys ensured two submissions. Local scope ruled out another computer picking up the work.

## Evidence

| Job | Provider launches in order | Final state | Attempts consumed |
| --- | --- | --- | --- |
| `78746bc5-8bfc-42e4-af48-c330b04b7844` | claude → agy | Succeeded | 0 |
| `3a02a3af-0a9e-47b7-a97e-6a3737f45093` | agy | Succeeded | 0 |

Worker log times below are UTC on 29 December. They measure process events on the same clock. The job API's logical timestamps were excluded from latency calculations.

| UTC | First job |
| --- | --- |
| 10:53:06.276009 | Worker started Claude. |
| 10:53:08.010546 | Claude exited with code 1. |
| 10:53:08.025784 | Registry suspended Claude for usage-limit. |
| 10:53:08.030388 | Worker returned the same job to the queue. |
| 10:53:08.034866 | Worker started agy in the retained workspace. |
| 10:53:23.827377 | Worker recorded success. |

The handoff took 24.32 ms from exit, including 4.48 ms from requeue to agy launch. The first job took 17.55 seconds from first launch to success. The second took 14.90 seconds (10:53:27.481751 to 10:53:42.385763). No Codex launch appeared for either ID. These are individual observations. They do not establish a latency guarantee under load.

Claude reported a weekly limit with a reset at 3 pm Toronto time on 31 December. The node scheduled a check for **31 December 2026 at 3:01 pm Toronto time** (20:01 UTC), including the one-minute safety margin. The first job retained `lastAttempt.cause = usage-limit` alongside `status = Succeeded`, `run.agent = agy` and the successful result. The second had no previous failure.

## Repeat the check

1. Inspect Agent priority in Settings. Set Claude first and agy second. For an available Claude profile, the host command `node scripts/switch-provider.mjs claude` also updates the preference label and preserves the relative order of the remaining profiles. Check that agy is next. The command rejects an unavailable provider.
2. At a genuine limit, submit a local job without a provider requirement. Use the owner interface or the following equivalent request with an existing authorized CLI client. There is no need to exhaust credits deliberately.

   ```sh
   tutti submit 'Reply with exactly FALLBACK_OK. Do not use tools or access files.' \
     --title 'Automatic Provider Fallback check' --local-only --time-limit 120
   ```

3. Inspect `GET /api/jobs/{id}` for the final state, provider, previous failure, output and attempt count. Check `GET /api/node` for Claude's suspension and resume time. Use `GET /api/node/settings` for the saved order. On macOS, filter the daily JSON lines log under `~/Library/Application Support/Tutti/logs/` by job ID to verify each launch.
4. Submit a fresh job while Claude is suspended. Expect only agy if it remains ready and eligible. If a job waits, check provider requirements, model tier support, sign-in and available slots.
5. To restore the original preference on this Mac, run `node scripts/switch-provider.mjs codex` with Codex available and verify the original order and label.

## Recovery after issue 375

In versions 0.1.286 and 0.1.287 a restart could send the next job back to an exhausted provider. [Issue 375](issues/375-provider-quota-recovery.md) adds local recovery across restarts. The [registry](../backend/src/Tutti.Node/Agents/AgentRegistry.cs) restores deadlines and retry steps from `agent-limits.json` in Tutti's application data folder before publishing availability. If the file is missing or unreadable, the node still starts. If saving fails, limits last only in memory and the node logs a warning.

The node checks newly detected supported profiles before routing work. During suspension it checks on the ten-minute probe cycle and at the deadline. Healthy profiles avoid repeated quota commands. A positive report can return a profile to its saved priority early, without moving jobs already in progress.

| Built-in profile | Report | Evidence for early return |
| --- | --- | --- |
| Claude Code 2.1.358 or later | Zero-turn `/usage` result | Session and all-model weekly use both below 100% |
| agy 1.6.4 or later | `usage --json` | Every reported group has weekly and five-hour windows with capacity, and no empty bucket |
| Other versions, providers and custom templates | Timed retry | An installation check alone cannot lift a limit early |

The version floors reflect the local commands verified during development. The checks have an eight-second timeout. Tutti discards raw reports. Partial reports, mixed agy availability and failed checks keep the existing deadline. At expiry, confirmed exhaustion extends the wait. Otherwise normal readiness checks apply. Without a usable reset time the waits grow from 15 to 30, 60, 120 and finally 240 minutes. A successful run clears that history.

To verify a restart, compare the suspended provider's `resumesAt` in `/api/node` before and after restarting the node during the same limit. A new unpinned job should start directly on the fallback. Use the fake-clock tests below to exercise early recovery without waiting for real credits or deliberately exhausting an account.

## Limits and regression coverage

- Jobs pinned to Claude wait for Claude. An unpinned job still needs an eligible alternative. Handoff runs the job again and may reuse files. It does not transfer the previous provider's conversation.
- This run exercised a weekly limit. A five-hour reset, a context-window overflow, actual recovery at reset and concurrent workloads were not tested live. [Recognition](../backend/src/Tutti.Node/Agents/UsageLimit.cs) depends on known messages. A generic token error may follow ordinary failure handling.
- [UsageLimitTests](../backend/tests/Tutti.Acceptance/UsageLimitTests.cs) cover session limits, reset timing, increasing waits, pinned jobs and queued work. Run the focused checks from the repository root with the command below.

```sh
dotnet test backend/tests/Tutti.Acceptance --filter 'FullyQualifiedName~UsageLimitTests|FullyQualifiedName~WorkerModelTierTests|FullyQualifiedName~ModelTierEligibilityTests'
```

See [issue 374](issues/374-automatic-provider-fallback.md), [L2-271](specs/L2.md#l2-271-usage-limits-and-sign-in) and the [agent design](detailed-designs/agents/agent-profiles/README.md#usage-limits-and-sign-in).

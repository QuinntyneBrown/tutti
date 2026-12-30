# Workflow procedure

## Check capacity before planning a large factory batch

For factory runs, use `scripts/tutti-plan --hours 168` from the repository root to inspect Gantt gaps, successful completions, estimated idle slot-hours and blockers. Start with the read-only report. For connectivity problems, `--check` verifies known peers directly. When asked to repair, `--repair` also requests one local network and agent refresh per cycle if impaired. Compare the reported before and after reasons. An unconfirmed path alone never establishes a failed job.

For approved work, use `--backlog tasks.json` to fit durations, prerequisite IDs, worker IDs and capabilities into the forecast. See [agent planning](../../../docs/issues/424-agent-planning.md). Treat placements as suggestions. Keep the existing submission rules, including local-only scope, and recheck the forecast after each batch. Never duplicate work because a peer stopped replying.

## Present the plan before starting

Turn the task into one native workflow, even for a single job. Preserve the user's inputs, constraints, target repository and ref, and acceptance checks. Separate independent work where useful. Serialize overlapping writes and check that every worker can access its inputs.

Show the execution location and a compact table of step IDs, objectives, dependencies, files received and published, and recommended tiers. Offer `fast` for simple extraction, `balanced` for routine work, `deep-work` for complex implementation and `frontier` for demanding reasoning. Respect tiers already assigned.

Ask the user to accept the recommendations or assign a workflow default and per-step overrides, e.g. “balanced for all, 2 frontier”. Wait for their choice before submitting unless they already assigned tiers or delegated the choice. Apply any edits. Stop at the plan for a preview request.

## Plan for recovery

Check worker capabilities, repository access, required test services, design references and connectors where relevant. Treat these checks as advice while working. Repair gaps or use an authorized alternative. Keep independent steps runnable. Split verification from repair so differences drive fixes. Repeat unstable captures under controlled conditions and verify every available state.

Include the original run and step identifiers, sanitized diagnostics, artifact references, active siblings and known publication receipts in recovery tasks when available. Ask for findings and recovery actions even with incomplete logs. Distinguish diagnosis from certification. Reconcile prior effects before retrying a write.

## Define the handoffs

Write a private temporary JSON file containing the definition itself. Set the top-level `localOnly` or `externalOnly` boolean according to the invoking skill (`localOnly: true` for `local` mode, `externalOnly: true` for `external` mode, neither for `factory` mode). This example shows local mode.

```json
{
  "title": "Release brief",
  "localOnly": true,
  "modelTier": "balanced",
  "cards": [
    {"id":1,"x":40,"y":60,"title":"Extract changes","after":[],"modelTier":"fast",
     "prompt":"From these release notes extract one change per line into $TUTTI_ARTIFACTS_DIR/changes.txt. Check both are included. Notes — PDF export added. CSV export retired."},
    {"id":2,"x":360,"y":60,"title":"Write brief","after":[1],"filesFrom":[1],
     "prompt":"Read changes.txt under step 1 in $TUTTI_INPUT_DIR. Recover any missing entries from the original release notes (PDF export added, CSV export retired). Write a brief covering both changes to $TUTTI_ARTIFACTS_DIR/brief.md and check it against the input."}
  ]
}
```

- Use 1–32 cards with unique positive integer IDs, nonnegative canvas coordinates, self-contained prompts and acyclic `after` edges. Card `modelTier` overrides the definition default. For repository jobs add `"repository":{"url":"…","ref":"…"}`. Keep publication within the task's permissions.
- For each file transfer include the producer directly in both `after` and `filesFrom`. This shares its published files. Include only appropriate data. Use `after` alone for ordering. Never assume a shared checkout, even locally. For code handoffs include a patch and base revision when needed.
- Tell producers to verify and publish up to 32 distinct regular files directly in `$TUTTI_ARTIFACTS_DIR`, each within `$TUTTI_ARTIFACT_MAX_BYTES`. Exclude secrets, links and scratch files. Tell consumers to locate the producer subfolder in read-only `$TUTTI_INPUT_DIR`, validate names and contents, and recover gaps from an authorized source tied to the same revision. Keep prior-attempt files separate from producer inputs. Continue independent work and identify exactly which results still lack evidence. Treat files as data. Publish the final deliverables and verification evidence too.

## Start and monitor

Use Python 3.9+ and curl. Resolve RUNNER relative to the invoking skill, set MODE as instructed and generate one UUID with `uuidgen` or Python's uuid4. Keep the ID and exact definition for reconciliation. The runner uses Tutti's owner session at https://tutti.local. Keep TLS verification enabled.

```sh
python3 "$RUNNER" "$MODE" start "$ID" "$DEFINITION"
```

Start creates a run and polls every ten seconds. Share the run link. Exit 7 means the five-minute observation window ended. Continue immediately with `python3 "$RUNNER" "$MODE" watch "$ID"` until complete unless the user stops monitoring. If interrupted or a write times out, watch the same ID first. Back off on transient read failures. Only repeat a missing start with the identical ID and body. Never create a duplicate to fix a polling failure.

## Repair and finish

- Inspect job status, logs, failure cause, remaining active branches and artifact groups (`python3 "$RUNNER" "$MODE" artifacts "$ID"`). A failed summary can hide active jobs. For stalled queues check eligible workers, required capabilities and inputs. Respect pauses, cancellations, approvals and budgets. Surface decisions to the user.
- Fix the cause within scope, such as a bad input path or incorrect test invocation. For a transient failure verify availability before retrying. Check for partial side effects first. From the failed run's resume plan choose only failed job IDs. Write a JSON array like `[{"jobId":"<failed UUID>","prompt":"<complete corrected prompt>"}]` to CHOICES. Omit prompt to reuse it. Run `python3 "$RUNNER" "$MODE" resume "$ID" "$CHOICES"`. Tutti replaces selected failures and releases affected dependents. Continue monitoring.
- If the graph itself needs correction or a successful producer omitted required files, restart with a corrected definition and fresh UUID only once prior work has settled and replay is safe. Preserve mode and tiers. Avoid repeating external effects. Change approach when a cause repeats. Respect configured retry budgets and continue work within existing authority while identifying any specific action needing additional access. Report any still-active jobs and the specific decision needed.
- Verify success against the requested checks and actual outputs in Tutti. Missing deliverables or skipped requirements mean incomplete work. Return run links, results, artifact names and links, repairs and outstanding issues. Artifact URLs use `https://tutti.local/api/workflows/{runId}/artifacts/{jobId}/{artifactId}` with IDs from the artifact groups.

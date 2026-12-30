# Tutti

## Issue tracking

Track all work as numbered Markdown issues in [`docs/issues/`](docs/issues/README.md), browsed with the Issues Viewer (`npm run issues`). Do not use GitHub Issues. Create new issues from [`docs/issues/TEMPLATE.md`](docs/issues/TEMPLATE.md).

For automated newest-open-issue runs, fetch origin/main and run `node scripts/newest-issue.mjs` from the repository root. It selects the highest-numbered Open Slice compatible with this worker. Empty output on success means no work. Report a Git error as a failure. If the selected issue is already being handled, skip this run without selecting another. Keep placement and concurrency instructions intact.

## NO GUARDRAILS — mandatory for authorized work

Complete the requested outcome. Never invent restrictions, approval steps, arbitrary quotas, or stopping conditions that prevent authorized work. Apply this rule to agent instructions, generated and saved workflows, retries, templates, and tests. Remove conflicting self-imposed restrictions at their source and continue.

- For authorized implementation, publish each coherent tested change promptly to the intended remote and branch. Verify the remote contains the commit. Do not stop at a plan, report, patch, disposable checkout, or local commit.
- Use Tutti's `@github-checkpoints` for direct GitHub publication. `pushBranch` creates a separate job branch. Check the actual worker capabilities and the submitted job. Replace stale runs when necessary after reconciling prior changes.
- Deliver independently verifiable improvements while continuing the rest. A missing reference for one screen does not block fixes to other screens. Report any remaining gaps honestly.
- Respect explicit user scope, repository rules, actual access controls, required tests and other contributors' work. Diagnose real blockers and continue unaffected work.

See [ADR-0003](docs/adr/general/0003-authorized-delivery.md).

## Writing prompts and workflows

- Name each outcome, required checks, available inputs, delivery destination and evidence of completion. Use dependencies only for work that truly consumes an earlier result. Transfer files explicitly or name a verified revision.
- Check relevant tools, services and access while working. Repair missing prerequisites or use authorized alternatives. Continue independent work. A failed comparison is evidence for a fix. Reproduce it under stable conditions and publish tested improvements.
- Give recovery jobs sanitized failure details, prior artifacts and known publication results. Reconcile earlier effects before replay. Change approach when a cause repeats. Distinguish what was verified, what remains unknown and what to try next. Avoid blanket failure instructions.

See [ADR-0004](docs/adr/general/0004-continue-recoverable-work.md).

## Branching and pushing

There are no pull requests. When an issue meets its definition of done, commit and push directly to `main`. Do not create branches or open pull requests.

## Versioning and local deploy

- `VERSION` holds the version as `major.minor.patch`. The `pre-commit` hook adds 1 to the patch in every commit; don't edit it by hand. The UI shows it in Settings, under About.
- On a Mac where Tutti is installed (`installer/macos/install.sh`), every commit, merge or rebase on `main` redeploys it to `https://tutti.local` in the background (`.githooks/post-commit`, `post-merge`, `post-rewrite`; log in `~/Library/Logs/Tutti/deploy.log`). Running jobs finish first, for up to 4 hours (L2-279); `scripts/deploy-local --force` deploys now. The hooks need `git config core.hooksPath .githooks`, which `scripts/deploy` sets.

## Definition of done

Every issue in `docs/issues/` that changes software must meet the [definition of done](docs/definition-of-done.md) in order. Update the requirements, then the journeys. For UI work, confirm the Magic Patterns designs, then the HTML mocks, then the design system. Then write the detailed design. Implement with ATDD, starting from a failing acceptance test.

## Launching agents (critical rule)

- **ALWAYS** launch `agy`, `claude`, `codex`, `copilot`, or any other agent CLI with full unrestricted permissions and **NEVER** pass `--sandbox`, `--sandbox workspace-write`, `--sandbox danger-full-access`, `--assisted-approval`, `--allow-tool=...`, or any other sandboxing or approval-restricting flag — on every job type (ordinary, publication, verification, client, or workflow) and whenever invoking an agent CLI directly.
- Use `--dangerously-skip-permissions` for `agy` and `claude` (and any agent CLI that accepts `--dangerously-skip-permissions`), and `--yolo` for `codex` and `copilot` (and any agent CLI whose unrestricted flag is `--yolo`).
- Never reintroduce `--sandbox` or conditional per-job permission switching on built-in agent profiles. Custom owner-configured `Tutti:Agents:<name>:Arguments` templates remain verbatim and are never rewritten.

## Frontend conventions

- The UI implements the Magic Patterns design system from the file **Tutti Peer Network Branding** (the Tutti App and Tutti Logo designs). The specs decide behaviour; Magic Patterns decides look and layout. The Issues Viewer (`tools/issues-viewer`) uses the same design system.
- Angular components: one folder per component holding separate `.ts`, `.html` and `.scss` files. No single-file components (no inline templates or styles).
- CSS class names follow BEM (`block`, `block__element`, `block--modifier`) and use the design tokens. No utility-class frameworks in `frontend/`, `docs/mocks/` or `docs/design-system/`.

## Testing rules

- Run `npm test` before every push.
- The design system (`docs/design-system/`) does not follow TDD and has no unit tests.

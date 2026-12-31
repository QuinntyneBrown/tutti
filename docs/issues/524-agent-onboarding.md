# 524 — Guided agent onboarding

**Status:** Open · **Type:** Epic · **Journey:** J05 · **Effort:** 17 days

## Goal

Help owners get one agent working on a named computer, without requiring a local agent to use the factory.

## Requirements

- [L2-040 — Settings](../specs/L2.md#l2-040-settings-drawer)
- [L2-106 — Agent readiness](../specs/L2.md#l2-106-detect-expired-agent-sign-in-before-claiming-work)

## Slices

- [x] [525 — Guide agent setup in Settings](525-agent-setup.md)
- [ ] [526 — Offer agent setup after creating or joining a factory](526-first-agent.md)
- [ ] [527 — Tailor installation help to the worker operating system](527-agent-install-help.md)
- [ ] [528 — Refresh agent checks on return](528-agent-refresh.md)
- [ ] [529 — Guide the first job through completion](529-first-agent-job.md)
- [ ] [530 — Link waiting jobs and workflows to setup](530-agent-repair-links.md)
- [ ] [531 — Explain agent readiness across computers](531-peer-agent-readiness.md)
- [ ] [532 — Diagnose agent installation compatibility](532-agent-compatibility.md)

## Lessons from T3 Code

- [Welcome](https://github.com/pingdotgg/t3code/blob/67949218/apps/web/src/components/onboarding/WelcomePage.tsx) names the host and focuses on one working agent. Tutti also supports computers that only submit to peers.
- [Readiness](https://github.com/pingdotgg/t3code/blob/67949218/apps/web/src/onboarding/providerReadiness.logic.ts) separates discovery from authentication. Only verified status earns a ready indicator. A [Claude report](https://github.com/pingdotgg/t3code/issues/16130) illustrates the cost of assuming success.
- [Setup steps](https://github.com/pingdotgg/t3code/blob/67949218/apps/web/src/onboarding/welcomeSetup.logic.ts) adapt to provider capabilities. Keep credentials and login flows entirely with the vendor. Allow changing choices and returning later.
- [Browser tests](https://github.com/pingdotgg/t3code/blob/67949218/apps/web/src/components/onboarding/WelcomePage.agents.browser.test.tsx) cover retry, late completions, cancellation and fallback. Exercise those transitions with fake agents.
- [Status banners](https://github.com/pingdotgg/t3code/blob/67949218/apps/web/src/components/chat/ProviderStatusBanner.tsx) connect problems to setup. Scope messages to the host, agent and current fault.
- Test [Windows discovery](https://github.com/pingdotgg/t3code/issues/20829) and [Copilot launchers](https://github.com/pingdotgg/t3code/issues/69695) from the service account. Preserve explicit paths and provide actionable diagnostics.

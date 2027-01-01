# 545 — Investigate failed job cafaade8-e7be-4a9a-a567-6abf68ddd20c

**Status:** Open · **Type:** Slice · **Journey:** J14 · **Effort:** TBD

## Goal

Investigate the report below and document the resolution.

## Requirements

To be determined during triage.

## Design

To be determined during triage.

## Definition of done

- [ ] 1. Update requirements
- [ ] 2. Update journeys
- [ ] 3. Confirm UI designs if applicable
- [ ] 4. Update HTML mocks if applicable
- [ ] 5. Update the design system if applicable
- [ ] 6. Write detailed design
- [ ] 7. Add failing acceptance coverage, implement and run npm test
- [ ] 8. Update status and push to main

## Notes

    Job: cafaade8-e7be-4a9a-a567-6abf68ddd20c
    Run: 330d6c57-7183-4753-8855-a31479213530
    Step: Prove the live runners in the browser
    Worker: b1651684-7857-4557-94fa-b21ab51b5c7a
    Tutti version: 0.1.381
    Completed: 2027-01-01T09:13:06.0540850+00:00
    Attempts: 1
    Cause: evaluation
    Exit code: unknown
    Owner: Unassigned
    Occurrences: 1
    
    ## Impact
    Step "Prove the live runners in the browser" in workflow 330d6c57-7183-4753-8855-a31479213530; downstream dependent steps stay Blocked until resolved.
    
    ## Reproduction
    Re-run step "Prove the live runners in the browser" with sanitized inputs and observe cause `evaluation`.
    
    ## Regression test requirement
    Add an automated test reproducing `evaluation` on "Prove the live runners in the browser" verifying downstream steps stay Blocked, checkpoints persist, and resume runs exactly once.
    
    ## Sanitized diagnostics
    FIX. VERIFIED GOOD: all 24 checkpoint commits are ancestors of GitHub main; main was 278e94a when first checked and has since moved on through another step. Fresh clone of 278e94a: npm test exit 0 (18 issue-viewer, 395 mock, 154 design-system, 170 unit, 15 check and 36 app e2e tests, plus server and course tests); the world page's own e2e 9 passed. Eight runner GLBs hold skinned bodies, normal and occlusion maps, 7 cloth shapes and three detail levels; sources and licences are recorded. Course choice compares 14 places and U-03 is settled. My own speed check at 1920x1200 on Apple Metal WebGPU (not a fallback adapter): low 544, high 325, ultra 284 fps, in line with the report. All seven stills and the 28 s film are real and were viewed. The report is honest about what fails.
    GAPS: 
    (1) L2-114 AC4 is not met, and the task says to keep improving until every score is 4. Face and hands is 3 in all ten rounds, and the approved Sky is preferred. I agree after viewing Front at full size: helmet-like hair with a hard edge, mask-like faces, fixed stare, hands in one pose. This is not shown to be impossible: the README names the next steps (scanned or sculpted heads, hair strands or cards, moving faces and hands, real plants on far slopes) but records no attempt at any of them. In the files, skin has 0 morph targets, so faces cannot move; gait.py drops the captured finger motion (HANDS) although the skeleton has finger and thumb bones.
    (2) The reviewers' own reports are not kept in the repository or artifacts, only a table of scores, so the independent scores cannot be checked.
    (3) L2-050 AC2: sections 2, 12, 15, 16 and 18 lack reference pictures from two directions (the manifest confirms: 1, 0, 1, 1 and 1 known directions).
    (4) Smaller faults the README lists remain: smeared, ragged shorts hem, skin flap at runner 12's armhole, flat lake strip in Duel, blocky shoes.
    REPAIR: change the method, not the tuning. a) Hands: animate the existing finger and thumb bones and wrists through the stride, with a different relaxed pose per runner; add a build check that they move. b) Faces: use freely licensed scanned or properly sculpted heads, or sculpt and bake pores, folds and asymmetry per runner; add blink, gaze and breathing/effort shapes to the skin, eyes, lashes and teeth; replace the layered hair cap with strand cards and a broken hairline. Keep the licences recorded and the speed and file budgets. c) Sky: put instanced grass, shrubs and stones on slopes out to about 400 m, blend a detail texture over the stretched air photo, add larch and pine variety. d) Fix the smaller faults. e) Search further licensed sources for the five sections, and record each search if none exists. f) Recapture all seven shots and the film, have a new independent reviewer score them against the approved pictures, and commit each reviewer's full report. Repeat until every score is at least 4 and no approved picture is preferred. If one approach truly cannot reach it, record each alternative tried with its picture and score. Then run npm test and the world page e2e, push and verify.
    
    ## Occurrences
    - 2027-01-01T09:13:06.0540850+00:00 · job `cafaade8-e7be-4a9a-a567-6abf68ddd20c` (attempt 1) · run `330d6c57-7183-4753-8855-a31479213530` · worker `b1651684-7857-4557-94fa-b21ab51b5c7a`

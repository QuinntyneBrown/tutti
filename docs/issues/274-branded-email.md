# 274 — Send Tutti-branded HTML email

**Status:** Completed · **Type:** Slice · **Journey:** J24 · **Effort:** 2 days

## Goal

Give every Tutti email a distinctive, polished design. When work pauses, the owner can recognize Tutti in their inbox, see which workflow and step need them and open the correct run.

## Requirements

- [L2-257](../specs/L2.md#l2-257-workflow-pauses) — Workflow pauses
- [L2-258](../specs/L2.md#l2-258-branded-email) — Branded email

## Design

- [Magic Patterns · Tutti workflow email](https://www.magicpatterns.com/os/jfw7pqSfpTiVt7hto7gYNw?file=m1FggRCv2NoRMdEhCFWYVg) with HTML, images off and plain text.
- [Email](../mocks/notifications/workflow-email/default.html), [blocked images](../mocks/notifications/workflow-email/images-off.html) and [plain text](../mocks/notifications/workflow-email/plain-text.html)
- [Email pattern](../design-system/patterns/notifications.html#email)
- [Detailed design](../detailed-designs/workflows/send-branded-email/README.md) and [delivered email preview](../detailed-designs/workflows/send-branded-email/preview.jpg)

## Definition of done

See [the definition of done](../definition-of-done.md). Mark steps that don't apply as N/A, with the reason.

- [x] 1. L1/L2 requirements added or updated
- [x] 2. Journeys updated at start
- [x] 3. Magic Patterns design confirmed (UI)
- [x] 4. HTML mocks match the design (UI)
- [x] 5. Design system updated (UI)
- [x] 6. Detailed design written
- [x] 7. Acceptance tests written and failing, then passing; `npm test` green
- [x] 8. Requirement statuses, journeys and this issue's status updated; pushed to `main`

## Notes

The [pause alert](273-workflow-pause.md) is Tutti’s only outgoing email. It uses the existing account and delivery rules. The HTML and plain-text versions open the same run. Only **Continue** in Tutti releases work.

The artwork combines the original lockup with a 3D pause dial that echoes the five Signal nodes. The email embeds a PNG and a JPEG and uses installed fonts. The previews simulate a disabled image by showing the logo text and omitting the dial. Some inboxes show a blocked-image icon. The plain-text preview and HTML button lead to the static run mock.

The [acceptance tests](../../backend/tests/Tutti.Acceptance/WorkflowEmailContentTests.cs) check the sender, subject, text, HTML, embedded images, message size and retry behavior. A local STARTTLS server received the email used in the preview. No test used an external mailbox.

Chromium, WebKit and Firefox passed 540 phone and desktop layouts from 320 to 1280 px and 630 reading pane layouts. Checks covered both themes, disabled images, stripped style blocks, Unicode, markup in titles and the maximum title length. Each **Open workflow** click requested the run once with a GET. The 20 automated accessibility checks found no violations.

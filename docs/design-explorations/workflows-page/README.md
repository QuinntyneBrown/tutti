# Workflows page: five designs

The Workflows page has become hard to navigate and make sense of. These are five ways to fix it, each a working prototype. Open [index.html](index.html) from disk to compare them.

**Recommendation:** make [1, Needs you first](1-needs-you-first.html) the page, with the table from [2, Tabs and table](2-tabs-and-table.html) behind its "All runs" and "All workflows" links. Build the table first: it fixes search and scrolling with little or no work on the node.

These are proposals. The product has not changed. All workflow names, projects and figures in the prototypes are invented.

## What is wrong today

Measured on a busy factory on 2026-12-27, in a window 962 px high.

| Problem | Evidence |
| --- | --- |
| Too long to scan | The page is 9,069 px high, more than 9 screens. Recent runs start 3 screens down. |
| No way to find anything | 25 templates and more than 60 runs, with no search, filter, sort or pages. |
| What matters is buried | Running, failed and finished runs look the same. Status is grey text in the middle of a line. |
| The same workflow is scattered | A template, its schedule and its runs are in three unrelated lists. One workflow's name can appear eight times. |
| Everything has equal weight | Every row is a full-width card. Delete is on every template, one step from Download. |
| Old failures look current | A failed run looks the same after a later run has succeeded. |
| Names don't help | Some runs are titled with the start of their prompt, including Markdown such as `#`. |

## The designs

### 1. Needs you first

[Open](1-needs-you-first.html). Sorted by urgency: what needs you, what is running, what finished today. Pinned workflows and the next scheduled runs are at the side.

![Needs you first](screenshots/1-needs-you-first.png)

- Each item says why it needs you and has one button for the next step.
- Only a workflow's newest run can need you, so a later success clears an old failure.
- **Best for** opening the page several times a day. **Weak at** finding an old run, so it needs the table behind it.

### 2. Tabs and table

[Open](2-tabs-and-table.html). Runs, Templates and Schedules each get a tab. One table has search, project and status filters, sorting and pages.

![Tabs and table](screenshots/2-tabs-and-table.png)

- Status filters show their counts before you choose one.
- Filters are kept in the address, so Back, reload and shared links keep them.
- **Best for** finding and comparing. **Weak at** showing what to do next.

### 3. Workflow library

[Open](3-workflow-library.html). One row per workflow, grouped by project, with its schedule, last result and Start button. Open a row to see its runs.

![Workflow library](screenshots/3-workflow-library.png)

- The strip shows the last 8 results. Height and colour both carry the result.
- The side list has saved views, such as Needs you and Never run, then the projects.
- **Best for** many workflows that repeat. **Weak at** one-off runs that have no template.

### 4. List and detail

[Open](4-list-and-detail.html). Workflows on the left, the chosen one on the right. Up and Down move through the list.

![List and detail](screenshots/4-list-and-detail.png)

- The failure, progress, schedule and earlier runs show without leaving the page.
- On a phone the list and the detail are separate screens.
- **Best for** working through several workflows in a row. **Weak at** comparing them, and it is the most work to build.

### 5. Timeline

[Open](5-timeline.html). Runs as bars on a day, or as marks on a week, with scheduled runs ahead of the "now" line.

![Timeline](screenshots/5-timeline.png)

- Shows overlaps, long runs and gaps that a list hides.
- List shows the same runs as text. It is the default on phones.
- **Best for** overnight and scheduled work. **Weak at** starting or finding a workflow, so it suits a second view.

## Comparison

These ratings are a design judgement, not user test results.

| | 1 Needs you | 2 Table | 3 Library | 4 Detail | 5 Timeline |
| --- | --- | --- | --- | --- | --- |
| See what needs you | Best | Good | Good | Good | Fair |
| Find one run | Fair | Best | Good | Good | Fair |
| Start a workflow | Good | Good | Best | Good | Fair |
| See a workflow's reliability | Fair | Fair | Best | Good | Good |
| See schedules and overlaps | Fair | Fair | Fair | Fair | Best |
| Phone | Good | Good | Fair | Good | Fair |
| Work on the node | Medium | Small | Medium | Medium | Medium |

## Improvements in all five

- **Find or start** (⌘K or Ctrl+K) searches every workflow from the keyboard. New workflow opens the same dialog, with Upload and Blank in it.
- One primary button per page. Download, Schedule and Delete are in each row's menu, and Delete still asks first.
- Status is always an icon, a colour and a word. Running and Failed no longer look alike.
- Days read as Today or Yesterday. The full date is in the tooltip.
- Workflows belong to a project.
- Loading, empty and error states look the same everywhere. See them from the bar at the bottom of a prototype.

## What the node would need

`GET /api/workflows` gives each run's title, start, job count, status and pauses, for the newest 100 runs.

| Missing | Used by | Until then |
| --- | --- | --- |
| End time | Duration in 1 to 5; bars in 5 | Leave the column out of 2 |
| Jobs done | Progress in 1, 2 and 4 | Show the job count |
| Template of a run | 3, 4, and clearing old failures in 1 | Match on the title, which breaks after a rename |
| Reason a run waits or failed | 1 and 4 | Show the status only |
| Project | Grouping and filters | Read it from titles such as "Harbour · Visual research" |
| Pinned | 1, 3 and 4 | Leave it out |
| Runs older than the newest 100 | Search in 2 | Say that search covers the newest 100 |

## Order of work

1. **Table.** Tabs, search, status filters, sorting, pages and the row menu, with the data there is today.
2. **Node data.** End time, jobs done, template and reason.
3. **Needs you first** as the page, with the table behind it.
4. **Later, if wanted.** The library's result strip as a column in Templates, and the timeline as a view of Schedules.

Before building, the chosen design goes through the [definition of done](../../definition-of-done.md), including Magic Patterns, mocks and the design system. The new parts are the status icon, result strip and row menu.

## Practices followed

- Overview first, then filter, then details on demand: [Shneiderman, *The Eyes Have It*](https://webspace.science.uu.nl/~telea001/uploads/VACourse/Shneiderman96.pdf).
- A table should help people find, compare, view and act on records: [Nielsen Norman Group, *Data Tables*](https://www.nngroup.com/articles/data-tables/).
- Status uses shape and a label as well as colour: [Carbon, *Status indicators*](https://carbondesignsystem.com/patterns/status-indicator-pattern/).
- Filters add and remove items by known attributes: [Carbon, *Filtering*](https://carbondesignsystem.com/patterns/filtering/).
- Recent results and a grid of runs over time are familiar from schedulers: [Apache Airflow, *UI*](https://airflow.apache.org/docs/apache-airflow/2.11.0/ui.html).
- Accessible contrast, targets, focus and keyboard use: [WCAG 2.2](https://www.w3.org/TR/WCAG22/).

## Checks

All five were opened at 1440 and 390 px. None scrolls sideways as a page. The desktop layouts pass axe's WCAG 2.2 A and AA rules in both themes. Automated rules find only some problems, and no one has tested the designs with a screen reader or with users.

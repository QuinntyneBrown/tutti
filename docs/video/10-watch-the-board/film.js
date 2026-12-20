// J09 · Watch the job board live
import { journey } from '../assets/journey.js';

journey({
  "open": {
    "tag": "Journey 09",
    "title": "Watch the|job board",
    "mode": "all"
  },
  "tabs": {
    "tag": "Jobs · status counts",
    "title": "Done includes three outcomes",
    "shot": "tabs",
    "note": "All returns you to the full list of statuses.",
    "point": [
      0.91,
      0.48
    ]
  },
  "waiting": {
    "tag": "Before completion",
    "title": "Why is the job waiting?",
    "cards": [
      [
        "Blocked",
        "Check Runs after."
      ],
      [
        "Queued",
        "Check the capabilities and free slots."
      ],
      [
        "Running",
        "Follow the output on the job page."
      ]
    ]
  },
  "filter": {
    "tag": "Jobs · filters",
    "title": "Narrow the list",
    "shot": "kinds",
    "note": "Search and kind work together.",
    "point": [
      0.24,
      0.46
    ]
  },
  "empty": {
    "tag": "Live search",
    "title": "No matching|jobs",
    "shot": "empty",
    "note": "This example searches for a deliberately unmatched title."
  },
  "row": {
    "tag": "Jobs · names hidden",
    "title": "Open the job page",
    "shot": "jobs",
    "note": "Look for the status track beside the computer.",
    "point": [
      0.26,
      0.58
    ]
  },
  "close": {
    "tag": "Journey 09 · remember",
    "title": "Find the job.|Check how it ended.",
    "mode": "end"
  }
});

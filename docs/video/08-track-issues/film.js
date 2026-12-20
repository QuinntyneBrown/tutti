// J01 · Track implementation progress
import { journey } from '../assets/journey.js';

journey({
  "open": {
    "tag": "Journey 01",
    "title": "Track a change|through the issues",
    "mode": "all"
  },
  "find": {
    "tag": "issues.tutti.local",
    "title": "Search by|feature",
    "shot": "rail",
    "host": "issues.tutti.local",
    "note": "The counts shown here are a snapshot.",
    "point": [
      0.43,
      0.12
    ]
  },
  "select": {
    "tag": "Selected issue",
    "title": "Check the number and title",
    "shot": "issue",
    "host": "issues.tutti.local",
    "note": "The issue describes Codex alongside Claude Code."
  },
  "scope": {
    "tag": "Filter the list",
    "title": "Focus on|slices",
    "shot": "rail",
    "host": "issues.tutti.local",
    "note": "Use Open for unfinished work.",
    "point": [
      0.82,
      0.27
    ]
  },
  "count": {
    "tag": "Progress measures",
    "title": "Three ways to read progress",
    "cards": [
      [
        "Slices",
        "Completed pieces of work."
      ],
      [
        "Effort",
        "Estimated days in completed slices."
      ],
      [
        "Checklist",
        "Checked items across the work."
      ]
    ]
  },
  "trace": {
    "tag": "Viewer toolbar",
    "title": "Follow the evidence",
    "shot": "filters",
    "host": "issues.tutti.local",
    "note": "The linked specification opens in the viewer."
  },
  "close": {
    "tag": "Journey 01 · remember",
    "title": "Find the change.|Read the requirement.",
    "mode": "end"
  }
});

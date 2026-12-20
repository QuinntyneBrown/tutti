// J12 · Run a multi-stage pipeline
import { journey } from '../assets/journey.js';

journey({
  "open": {
    "tag": "Journey 12",
    "title": "Build a|job pipeline",
    "mode": "join"
  },
  "first": {
    "tag": "New job · first stage",
    "title": "Start with|a clear title",
    "shot": "draft",
    "note": "Choose Spec for the first job. Each stage gets its own draft."
  },
  "after": {
    "tag": "New job · dependency picker",
    "title": "Connect the next stage",
    "shot": "after",
    "note": "The design waits for the specification to succeed.",
    "point": [
      0.28,
      0.5
    ]
  },
  "chain": {
    "tag": "Five stages · example",
    "title": "Build the|chain",
    "host": "Runs after  /  example",
    "code": "Spec         starts first\nDesign       after Spec\nImplement    after Design\nTest         after Implement\nReview       after Test"
  },
  "watch": {
    "tag": "Jobs · status tabs",
    "title": "Watch for the next stage",
    "shot": "tabs",
    "note": "The previous results are included in the next agent’s context."
  },
  "fail": {
    "tag": "Failure path · example",
    "title": "Repair the chain",
    "cards": [
      [
        "Test fails",
        "Review is cancelled."
      ],
      [
        "Retry Test",
        "Keep the new job identifier."
      ],
      [
        "New Review",
        "Choose the retried Test in Runs after."
      ]
    ]
  },
  "close": {
    "tag": "Journey 12 · remember",
    "title": "One prerequisite|at a time",
    "mode": "end"
  }
});

// J11 · Cancel or retry a job
import { journey } from '../assets/journey.js';

journey({
  "open": {
    "tag": "Journey 11",
    "title": "Cancel or|retry a job",
    "mode": "drop"
  },
  "find": {
    "tag": "Jobs · status",
    "title": "Check whether work has started",
    "shot": "tabs",
    "note": "Choose the job itself to see the available actions."
  },
  "cancel": {
    "tag": "Cancellation · illustrated",
    "title": "Wait for confirmation",
    "cards": [
      [
        "Blocked or queued",
        "The job becomes Cancelled immediately."
      ],
      [
        "Running",
        "Tutti asks the computer to stop the agent process tree."
      ]
    ]
  },
  "stop": {
    "tag": "Running job · illustrated",
    "title": "Stopping takes|time",
    "host": "Worker  /  cancellation",
    "code": "Cancel requested\n       ↓\nGraceful stop\n       ↓  after 5 s if needed\nForce stop",
    "note": "Cancellation cannot undo external changes."
  },
  "success": {
    "tag": "Live job · final state",
    "title": "Why is Retry missing?",
    "shot": "status",
    "note": "Check the outcome before looking for actions."
  },
  "retry": {
    "tag": "Retry · example",
    "title": "Keep both records",
    "cards": [
      [
        "Original",
        "Failed or Cancelled. The history remains."
      ],
      [
        "Retry",
        "A new job starts from the same request."
      ]
    ]
  },
  "close": {
    "tag": "Journey 11 · remember",
    "title": "Stop the current run.|Retry the same draft.",
    "mode": "end"
  }
});

// J10 · Follow a job's live output
import { journey } from '../assets/journey.js';

journey({
  "open": {
    "tag": "Journey 10",
    "title": "Follow live|job output",
    "mode": "all"
  },
  "row": {
    "tag": "Jobs · private titles hidden",
    "title": "Open one job",
    "shot": "jobs",
    "note": "A job can run here or on a peer.",
    "point": [
      0.34,
      0.5
    ]
  },
  "log": {
    "tag": "Output · private text hidden",
    "title": "Read the time on each line",
    "shot": "output",
    "note": "During a run, new lines arrive from the executing computer."
  },
  "scroll": {
    "tag": "Running job · illustrated",
    "title": "Stay in control of scrolling",
    "cards": [
      [
        "Follow",
        "New output appears at the bottom."
      ],
      [
        "Scroll up",
        "Read an earlier message at your own pace."
      ],
      [
        "Jump to latest",
        "Return to the newest line."
      ]
    ]
  },
  "audit": {
    "tag": "Job history · text hidden",
    "title": "Match events to output",
    "shot": "history",
    "note": "The timeline and the agent log answer different questions."
  },
  "result": {
    "tag": "Job facts · private fields hidden",
    "title": "Read the|result",
    "shot": "attempt",
    "note": "Use the final job status to confirm success."
  },
  "close": {
    "tag": "Journey 10 · remember",
    "title": "Follow the lines.|Verify the result.",
    "mode": "end"
  }
});

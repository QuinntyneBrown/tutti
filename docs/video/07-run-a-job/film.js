// J08 · Run a job on a free computer
import { journey } from '../assets/journey.js';

journey({
  "open": {
    "tag": "Journey 08",
    "title": "Run a job on a|free computer",
    "mode": "join"
  },
  "queue": {
    "tag": "New job · unsent draft",
    "title": "Start with|the request",
    "shot": "draft",
    "note": "The title describes the task. Required capabilities constrain where it can run."
  },
  "filter": {
    "tag": "Eligibility",
    "title": "Find a computer with room",
    "cards": [
      [
        "Accepting",
        "The owner has opted in."
      ],
      [
        "Capacity",
        "At least one slot is free."
      ],
      [
        "Capabilities",
        "The requested tools and agent are available."
      ]
    ]
  },
  "claim": {
    "tag": "Claim window · example",
    "title": "One winning|claim",
    "host": "Claim intents  /  example",
    "code": "Computer A     first intent\nComputer B     later intent\n\n300 ms         compare timestamps\nComputer A     claims the job"
  },
  "workspace": {
    "tag": "Execution",
    "title": "Inside the job workspace",
    "cards": [
      [
        "Prepare",
        "A new folder for the job."
      ],
      [
        "Clone if needed",
        "Use the requested repository and revision."
      ],
      [
        "Run",
        "Send the prompt and the job context."
      ]
    ]
  },
  "result": {
    "tag": "Completed job · identifying details hidden",
    "title": "Check the final outcome",
    "shot": "status",
    "note": "A branch push applies only when requested and there are new commits."
  },
  "close": {
    "tag": "Journey 08 · remember",
    "title": "One agent|per run",
    "mode": "end"
  }
});

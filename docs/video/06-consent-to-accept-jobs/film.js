// J06 · Consent to accept jobs
import { journey } from '../assets/journey.js';

journey({
  "open": {
    "tag": "Journey 06",
    "title": "Consent to|accept jobs",
    "mode": "single"
  },
  "off": {
    "tag": "After joining · illustrated",
    "title": "Choose a role",
    "cards": [
      [
        "Submit only",
        "Leave acceptance off."
      ],
      [
        "Run jobs here",
        "Review the warning before opting in."
      ]
    ]
  },
  "risk": {
    "tag": "Before you agree",
    "title": "Whose access|does a job use?",
    "host": "Execution context",
    "code": "Account     Your signed-in user\nWorkspace   One folder per job\nAccess      Local credentials",
    "note": "Only accept jobs from a factory you trust."
  },
  "allow": {
    "tag": "Settings · consent already granted",
    "title": "Accept jobs on this computer",
    "shot": "accept",
    "note": "This live switch is already on. The factory name is hidden.",
    "point": [
      0.95,
      0.52
    ]
  },
  "limit": {
    "tag": "Capacity",
    "title": "Limit simultaneous work",
    "shot": "slots",
    "note": "A busy slot frees up when the job finishes."
  },
  "pause": {
    "tag": "Settings · pause",
    "title": "Keep the current job running",
    "shot": "accept",
    "note": "Pause affects future claims."
  },
  "close": {
    "tag": "Journey 06 · remember",
    "title": "You control when|this computer takes work.",
    "mode": "end"
  }
});

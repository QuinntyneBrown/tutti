// J07 · Submit a job
import { journey } from '../assets/journey.js';

journey({
  "open": {
    "tag": "Journey 07",
    "title": "Submit|a job",
    "mode": "all"
  },
  "form": {
    "tag": "Jobs · unsent draft",
    "title": "Name the|task",
    "shot": "draft",
    "note": "For a review, choose Review in the kind selector."
  },
  "prompt": {
    "tag": "Write the request",
    "title": "Describe the expected answer",
    "shot": "prompt",
    "note": "If the tests live in a repository, add its address and revision below."
  },
  "cap": {
    "tag": "Required capabilities",
    "title": "Target a provider",
    "shot": "needs",
    "note": "Leave this empty to allow any eligible agent.",
    "point": [
      0.13,
      0.57
    ]
  },
  "options": {
    "tag": "Before submission",
    "title": "Check attempts and branch settings",
    "shot": "attempts",
    "note": "The branch switch shown here is still on."
  },
  "duplicate": {
    "tag": "Default matching · example",
    "title": "One active job",
    "cards": [
      [
        "First submission",
        "Job queued. Follow its link."
      ],
      [
        "Same work again",
        "Already queued. The link points to the original."
      ]
    ]
  },
  "close": {
    "tag": "Journey 07 · remember",
    "title": "Check the draft.|Follow the job link.",
    "mode": "end"
  }
});

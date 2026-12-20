// J05 · Configure this computer
import { journey } from '../assets/journey.js';

journey({
  "open": {
    "tag": "Journey 05",
    "title": "Configure|this computer",
    "mode": "single"
  },
  "slots": {
    "tag": "Settings · capacity",
    "title": "Choose a slot count",
    "shot": "slots",
    "note": "One slot allows one job at a time.",
    "point": [
      0.07,
      0.5
    ]
  },
  "kinds": {
    "tag": "Settings · kinds",
    "title": "Select the kinds of work",
    "shot": "kindsAllowed",
    "note": "Use labels for extra requirements such as special hardware."
  },
  "agents": {
    "tag": "Settings · Agents",
    "title": "Read each|probe result",
    "shot": "agents",
    "note": "Check again looks for the installed commands. Paths are hidden.",
    "point": [
      0.89,
      0.12
    ]
  },
  "model": {
    "tag": "Agent settings",
    "title": "Three separate checks",
    "cards": [
      [
        "Installed",
        "Can Tutti find the command?"
      ],
      [
        "Signed in",
        "Can this account run a model?"
      ],
      [
        "Timeout",
        "How long can a job run?"
      ]
    ]
  },
  "select": {
    "tag": "New job · unsent draft",
    "title": "Require a specific provider",
    "shot": "needs",
    "note": "agent:claude   ·   agent:codex   ·   agent:agy   ·   agent:copilot",
    "point": [
      0.12,
      0.52
    ]
  },
  "close": {
    "tag": "Journey 05 · remember",
    "title": "Set capacity here.|Choose the agent per job.",
    "mode": "end"
  }
});

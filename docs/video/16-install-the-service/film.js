// J16 · Install the node service
import { journey } from '../assets/journey.js';

journey({
  "open": {
    "tag": "Journey 16",
    "title": "Install the|node service",
    "mode": "single"
  },
  "setup": {
    "tag": "Before installing · terminal",
    "title": "Check your|tools",
    "host": "From the repository root",
    "code": "dotnet --version\nnpm --version\ngit --version"
  },
  "mac": {
    "tag": "macOS · example",
    "title": "Start at|sign-in",
    "host": "Terminal",
    "code": "./installer/macos/install.sh\n\n# Open in a browser\nhttps://tutti.local"
  },
  "others": {
    "tag": "Choose your platform",
    "title": "Use one|installer",
    "host": "Linux shell or Windows PowerShell",
    "code": "# Linux\n./installer/linux/install.sh\n\n# Windows\n./installer/windows/install.ps1"
  },
  "about": {
    "tag": "Settings · About",
    "title": "Verify the running version",
    "shot": "version"
  },
  "agents": {
    "tag": "Settings · paths hidden",
    "title": "Inspect the|agent list",
    "shot": "agents"
  },
  "close": {
    "tag": "Journey 16 · remember",
    "title": "Install once.|Verify at sign-in.",
    "mode": "end"
  }
});

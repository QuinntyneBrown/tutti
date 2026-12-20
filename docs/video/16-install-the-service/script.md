# 16 · Install the node service

Run Tutti in your own session so your jobs can use the same credentials as your terminal.

From the checkout, check that the dot net SDK and npm are available. Sign in to your chosen agent before relying on unattended jobs.

On a Mac, run the installation script as the signed in user. Review the prompt to trust the local certificate authority for the secure address.

On Linux, the installer creates a system d user service. On Windows, a logon task starts the tray app, which supervises the node.

Open Settings and find About. This version comes from the installed node. Compare it with the release you expected to install.

Now check which agents the service can find. If a tool is missing, check its installation and the search path used by the service.

Sign in again and check that Tutti starts on its own. One node runs per user.

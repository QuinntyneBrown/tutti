# 22 · Run jobs with the tutti command

Use the Tutti command to send a prompt from your terminal and save just the answer to a file.

Create a client for your script and load its token into the environment. The command reads the token from there.

Open a new terminal and check the installed command. It targets the local Mac by default. Override the address to reach another computer.

Capture the identifier printed by submit. List your active jobs to check the queue. Use that same identifier in the next commands.

Follow prints the agent’s lines as they arrive, like this output panel. Pressing Control C stops the viewer while the job keeps running.

Wait sends status updates to standard error. Redirect standard output to save only the final answer. A timeout just stops waiting.

To stop an active job instead, run cancel with the wait option. Check the job list to confirm its final state.

Keep the job identifier. Follow for progress, wait for output, or cancel to stop the run.

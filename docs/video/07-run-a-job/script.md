# 07 · Run a job on a free computer

Journey eight is the heart of Tutti: a job runs on the first free computer that can take it.

Pick a kind and a priority, write a prompt, name a repository if you like, and queue the job.

Every free, capable computer announces an intent to claim it, then waits three hundred milliseconds.

The earliest intent wins, with the node ID breaking ties. The winner writes Job Claimed; the others move on.

The job gets its own folder. The repository is cloned with your own git credentials, and the agent starts.

Exit code zero means success. The last lines of output become the summary, and new commits are pushed to a tutti branch.

That's journey eight. Queue it anywhere, and it runs where there's room.

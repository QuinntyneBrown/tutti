# 07 · Run a job on a free computer

You queue a job on one computer. How does Tutti decide which computer will actually run it?

Here is a draft for a review. It asks for Codex. Only computers advertising that capability can take the job.

A computer must be accepting jobs, have a free slot, and support this kind of work. Every required capability must match.

Eligible computers announce their intent to take the job. They wait three hundred milliseconds. The earliest timestamp wins, with the computer identifier breaking a tie.

The winner prepares a separate folder. If you supplied a repository, it clones the requested revision. Then the selected agent receives the prompt.

Exit code zero is only the first check. Invalid required output or a failed branch push can still fail the job. Check the final status.

The worker selects an agent before starting. If that agent hits a usage limit, the job cannot switch providers mid-run.

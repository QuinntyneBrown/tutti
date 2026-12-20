# 14 · Recover interrupted jobs

A laptop loses power halfway through a job. How do you know whether Tutti will try again?

Start with the attempts setting on a new job. Three means one initial run and up to two more tries.

During a run, the computer sends a heartbeat every five seconds. After more than twenty seconds of silence, the lease expires.

The online computer with the lowest node identifier records the decision. With attempts left, the job returns to the queue for an eligible computer.

A restarting node checks its own unfinished jobs before taking new work. An interrupted run can also return to the queue.

Open the job and check the attempt number against the limit. Here the job finished on its first try.

After the last attempt, an expired lease ends in failure. Read the history before retrying.

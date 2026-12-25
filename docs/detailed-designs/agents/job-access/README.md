# Job access

## Overview

A job normally sees its own checkout and nothing else that Tutti gives it. Some work needs more, such as a photo library that is too large to publish. The owner names what jobs on this computer may use, in Settings under **Job access**. A step asks for it by name.

## Description

**A name is a capability.** A folder called "Photo library" becomes `folder:photo-library`. Computers already announce capabilities, and jobs already list the ones they need ([L2-022](../../../specs/L2.md)). So matching, waiting and the "no computer can take this job" message work as for any other need. An older Tutti never has the capability, so it never takes such a job.

**Only the owner asks.** A step's `access` becomes required capabilities when the run starts. A client's job that lists one is refused, and a worker ignores one that arrives another way.

### Local folders

`JobFolders` keeps name, path and access in `job_folders` ([L2-288](../../../specs/L2.md#l2-288-local-folders-for-jobs)).

- **Checks.** Every link on the way to the folder is followed first, so the stored path is the real one. Then a drive root, Tutti's data folder, anything around or inside it, and an overlap with another named folder are refused. So is a link inside that leads out. The checks run again for every job, because the folder can change after it was saved. Someone could still add a link while a job runs.
- **One writer.** The worker doesn't take a job while another job on this computer uses the same writable folder. Folders with the same name on two computers are different folders.
- **Who gets the path.** The instructions of that attempt and `TUTTI_FOLDER_<NAME>`. The stored prompt doesn't have it. The redactor replaces it with `[folder Photo library]` in output, answers and logs, however the path is written. A published file that has it is refused, because replacing bytes in a file could break it. Text in other encodings, and commits, are not checked; the agent is told not to write the path there.

![A job uses a folder](diagrams/sequence-folder.png)

### What read only means

Agents run without a sandbox, as the owner ([L2-030](../../../specs/L2.md)). Nothing on Windows, macOS or Linux stops a program from changing a file that its own user may change, short of a sandbox or another account. So Tutti does not promise that.

Read only means that **the job gets a copy**. The agent isn't told where the original is, and the copy is deleted after the attempt. This prevents mistakes. An agent that goes looking for the original could still change it. Settings say the same.

A copy needs time and space. Tutti refuses it if it would leave less than 1 GB free. File systems that share blocks between copies, such as APFS, make it cheap. For a large library, choose **Read and write**, or name a smaller folder.

### Sign-ins

`SignIns` keeps names, variables and allowed workflows in `sign_ins`, and the values in the credential store ([L2-289](../../../specs/L2.md#l2-289-named-sign-ins-for-jobs)). Every save writes the values to a new entry and then deletes the old one, so a failure on the way loses nothing.

- **Which workflow a job is from.** A run holds a copy of its steps, not a link to the saved workflow. So `WorkflowTemplates.Find` compares the steps with every saved workflow when a run starts or is scheduled. It ignores titles, kinds and positions, because Tutti can make up titles and kinds again for each run. `WorkflowSignIns.Mark` then writes the workflow's ID on the steps. A mark in a request or a file is taken out first. Repeats and nested runs copy the marked steps. A resumed step keeps its mark, even with a changed prompt, because only the owner can resume.
- **Capabilities.** A computer has `sign-in:studio`, and `sign-in:studio:1a2b3c4d` for each allowed workflow. The last part is the start of a hash of the workflow's ID. A step needs the second kind.
- **Other computers.** A workflow saved on another computer isn't in the list here. But its waiting job is in the ledger, so the owner can allow it from there.
- **Trust.** Every computer in the factory has the factory's secret, and could ask for a sign-in with a made-up job. Only the owner's own computers should be in a factory that has sign-ins.
- **Hiding.** `Redactor.CoverValues` hides each value in the ways that programs commonly write it. An agent can still change a value beyond recognition, commit it, or send it somewhere. Use an account with the least access that works.

![A job gets a sign-in](diagrams/sequence-sign-in.png)

### Room for names

An announcement is one datagram of 1,200 bytes. One that is too long isn't sent, and the computer would leave the factory. `AccessRoom` lets all offered names together use 400 bytes. That is about 16 sign-ins with one workflow each.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [L2-288](../../../specs/L2.md#l2-288-local-folders-for-jobs) | [L1-026](../../../specs/L1.md#l1-026-workflows) | A job uses a folder that its computer offers by name. |
| [L2-289](../../../specs/L2.md#l2-289-named-sign-ins-for-jobs) | [L1-026](../../../specs/L1.md#l1-026-workflows) | Jobs of chosen workflows get a sign-in by name. |

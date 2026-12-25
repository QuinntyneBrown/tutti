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

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [L2-288](../../../specs/L2.md#l2-288-local-folders-for-jobs) | [L1-026](../../../specs/L1.md#l1-026-workflows) | A job uses a folder that its computer offers by name. |

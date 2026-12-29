# Job access

## Overview

A job normally sees its own checkout and nothing else that Tutti gives it. Some work needs more, such as a photo library that is too large to publish. The owner names what jobs on this computer may use, in Settings under **Job access**. A step asks for it by name.

## Description

**A name is a capability.** A folder called "Photo library" becomes `folder:photo-library`. Computers already announce capabilities, and jobs already list the ones they need ([L2-022](../../../specs/L2.md)). So matching, waiting and the "no computer can take this job" message work as for any other need. An older Tutti never has the capability, so it never takes such a job.

**Only the owner asks.** A step's `access` becomes required capabilities when the run starts. A client's job that lists one is refused, and a worker ignores one that arrives another way.

### Local folders

`JobFolders` keeps name, path and access in `job_folders` ([L2-288](../../../specs/L2.md#l2-288-local-folders-for-jobs)).

- **Checks.** Every link on the way to the folder is followed first, so the stored path is the real one. Then a drive root, Tutti's data folder, anything around or inside it, and an overlap with another named folder are refused. So is a link inside that leads out. The checks run again for every job, because the folder can change after it was saved. Someone could still add a link while a job runs.
- **Destination check.** Before external changes, the preamble asks the agent to compare required destinations with its workspace and the writable folders provided by JobInputs. Missing access requires a blocker and an explanation of the named folder needed. An artifact is an alternative only when the requested destination is optional. This is guidance for the agent and grants no new permissions.
- **One writer.** The worker doesn't take a job while another job on this computer uses the same writable folder. Folders with the same name on two computers are different folders.
- **System aliases.** On macOS the output and artifact checks recognize both the resolved path under `/private` and its equivalent under `/var`, `/tmp` or `/etc`. Folder grants still use the resolved path.
- **Who gets the path.** The instructions of that attempt and `TUTTI_FOLDER_<NAME>`. The stored prompt doesn't have it. The redactor replaces it with `[folder Photo library]` in output, answers and logs, however the path is written. A published file that has it is refused, because replacing bytes in a file could break it. Text in other encodings, and commits, are not checked; the agent is told not to write the path there.

![A job uses a folder](diagrams/sequence-folder.png)

### What read only means

Agents run without a sandbox, as the owner ([L2-030](../../../specs/L2.md)). Nothing on Windows, macOS or Linux stops a program from changing a file that its own user may change, short of a sandbox or another account. So Tutti does not promise that.

Read only means that **the job gets a copy**. The agent isn't told where the original is, and the copy is deleted after the attempt. This prevents mistakes. An agent that goes looking for the original could still change it. Settings say the same.

A copy needs time and space. Tutti refuses it if it would leave less than 1 GB free. File systems that share blocks between copies, such as APFS, make it cheap. For a large library, choose **Read and write**, or name a smaller folder.

### Sign-ins

`SignIns` keeps names, variables and allowed workflows in `sign_ins`, and the values in the credential store ([L2-289](../../../specs/L2.md#l2-289-named-sign-ins-for-jobs)). Every save writes the values to a new entry and then deletes the old one, so a failure on the way loses nothing.

- **Which workflow a job is from.** A run holds a copy of its steps, not a link to the saved workflow. So `WorkflowTemplates.Find` compares the steps with every saved workflow when a run starts or is scheduled. It ignores titles and positions, because Tutti can make up titles again for each run. `WorkflowSignIns.Mark` then writes the workflow's ID on the steps. A mark in a request or a file is taken out first. Repeats and nested runs copy the marked steps. A resumed step keeps its mark, even with a changed prompt, because only the owner can resume.
- **Capabilities.** A computer has `sign-in:studio`, and `sign-in:studio:1a2b3c4d` for each allowed workflow. The last part is the start of a hash of the workflow's ID. A step needs the second kind.
- **Other computers.** A workflow saved on another computer isn't in the list here. But its waiting job is in the ledger, so the owner can allow it from there.
- **Trust.** Every computer in the factory has the factory's secret, and could ask for a sign-in with a made-up job. Only the owner's own computers should be in a factory that has sign-ins.
- **Hiding.** `Redactor.CoverValues` hides each value in the ways that programs commonly write it. An agent can still change a value beyond recognition, commit it, or send it somewhere. Use an account with the least access that works.

![A job gets a sign-in](diagrams/sequence-sign-in.png)

### Tool servers

Tutti stands between the agent and the server ([L2-290](../../../specs/L2.md#l2-290-tool-servers-for-jobs)). It connects to each server itself, and the agent connects to Tutti.

- **Why not give the server to the agent.** The agent would need the sign-in. Each agent would start the program in its own way, report calls in its own way or not at all, and go on without a server that failed. With Tutti in between, a server that fails stops the job before the agent starts, every call is seen, and Tutti stops the program.
- **Connect.** `ToolConnection` does the MCP start, then lists the tools. `ToolTransport` runs a program and talks over its input and output, or posts to an address and reads JSON or an event stream. A redirect is refused, because it could carry the sign-in elsewhere. Only tools are passed on: no resources, prompts or requests from the server to the model.
- **Sign-in.** A program gets the values as its environment variables. An address gets one value as a bearer token, or two as a user name and password, where the name of one variable ends in `USER`, `USERNAME`, `EMAIL` or `LOGIN`.
- **The agent's side.** `/job-tools/<server>` on Tutti's own port answers with a 256-bit key that belongs to one attempt. The gateway for the home network passes on only `/api`, so other devices cannot reach it.
- **Trust.** Attaching a sign-in to a tool server lets every step that asks for the server use it, also from an unsaved workflow. The step never sees the values, but it can do what the tools can do. Use an account with the least access that works.
- **Programs.** They start in an empty folder of Tutti's, not in the checkout, so a repository cannot change what `npx` starts. `ToolProcesses` notes each one in a file. At the next start, Tutti stops those that a crash left behind.
- **Record.** `ToolSession` keeps the last 20 calls. They travel with the run's other facts on heartbeats and the final event ([L2-272](../../../specs/L2.md)). Arguments and results can hold a client's details, so they are not kept.

How each agent is told. Tutti writes the files to `<checkout>.tools`, and deletes them after the attempt:

| Agent | How | Checked with the real program |
|---|---|---|
| Claude Code 2.1.358 | `--mcp-config <file>` | Yes, as a Tutti job. It called a tool and used the answer. |
| Codex 0.179.0 | `-c mcp_servers.tutti-<name>.url=…`, with the key in `TUTTI_TOOLS_TOKEN` | In part. It signed in and listed the tools. The account was at its usage limit, so no call was made. |
| Antigravity 1.6.4 | `--add-dir <folder>`, which has `.agents/mcp_config.json` | Yes, as a Tutti job. It called a tool and used the answer. |
| GitHub Copilot 1.0.129 | `--additional-mcp-config @<file>` | Not in a run: it was not signed in on this computer. The option is in its help, and it read the same entry from a file. |

An agent with the owner's own arguments is not supported, because Tutti never rewrites those. `GET /api/node/access` lists each installed agent and whether it is supported.

![A job uses a tool server](diagrams/sequence-tool-server.png)

### Room for names

An announcement is one datagram of 1,200 bytes. One that is too long isn't sent, and the computer would leave the factory. `AccessRoom` lets all offered names together use 400 bytes. That is about 16 sign-ins with one workflow each.

## Requirements

| L2 ID | Refines (L1) | Requirement |
| --- | --- | --- |
| [L2-288](../../../specs/L2.md#l2-288-local-folders-for-jobs) | [L1-026](../../../specs/L1.md#l1-026-workflows) | A job uses a folder that its computer offers by name. |
| [L2-289](../../../specs/L2.md#l2-289-named-sign-ins-for-jobs) | [L1-026](../../../specs/L1.md#l1-026-workflows) | Jobs of chosen workflows get a sign-in by name. |
| [L2-290](../../../specs/L2.md#l2-290-tool-servers-for-jobs) | [L1-026](../../../specs/L1.md#l1-026-workflows) | Jobs use an app through its own tools. |

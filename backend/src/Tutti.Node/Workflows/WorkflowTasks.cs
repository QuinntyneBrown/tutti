using System.Text;
using System.Text.Json;
using Tutti.Node.Factory;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Worker;

namespace Tutti.Node.Workflows;

/// <summary>Processes task lists on the computer that started the workflow, independently of the browser (L2-093).</summary>
public sealed class WorkflowTasks(WorkflowTaskStore store, LedgerStore jobs, LocalLedger ledger,
    CurrentFactory factory, ILogger<WorkflowTasks> logger)
{
    public static readonly JobOutputSpec Output = new()
    {
        Format = OutputFormat.Json,
        Schema = JsonSerializer.Deserialize<JsonElement>("""
            {
              "type": "object", "required": ["tasks"], "additionalProperties": false,
              "description": "Return one self-contained task per follow-up job. Use an empty list if no work remains.",
              "properties": {
                "tasks": {
                  "type": "array", "maxItems": 20,
                  "items": {
                    "type": "object", "required": ["title", "kind", "prompt"], "additionalProperties": false,
                    "properties": {
                      "title": { "type": "string", "maxLength": 200, "pattern": "\\S" },
                      "kind": { "enum": ["spec", "design", "implement", "test", "review", "custom"] },
                      "prompt": { "type": "string", "maxLength": 8192, "pattern": "\\S" }
                    }
                  }
                }
              }
            }
            """),
    };

    // The worker validates its file. Check the received result independently, including results from peers.
    private static WorkflowTaskItem[]? Read(JsonElement? output)
    {
        if (output is not { ValueKind: JsonValueKind.Object } root ||
            root.EnumerateObject().Count() != 1 || !root.TryGetProperty("tasks", out var list) ||
            list.ValueKind != JsonValueKind.Array || list.GetArrayLength() > 20) return null;
        // The worker caps the file. For peer output, count decoded fields so JSON escaping in the ledger
        // doesn't count a non-ASCII character as six bytes.
        var bytes = 0;
        var tasks = new List<WorkflowTaskItem>();
        foreach (var item in list.EnumerateArray())
        {
            // Reject duplicate keys before passing JSON to the schema library.
            if (item.ValueKind != JsonValueKind.Object || item.EnumerateObject().Count() != 3 ||
                !item.TryGetProperty("title", out _) || !item.TryGetProperty("kind", out _) ||
                !item.TryGetProperty("prompt", out _)) return null;
            var draft = JobDraftParser.Parse(item).Draft;
            if (draft is null) return null;
            bytes += Encoding.UTF8.GetByteCount(draft.Title) + Encoding.UTF8.GetByteCount(draft.Prompt);
            if (bytes > JobOutputReader.MaxBytes) return null;
            tasks.Add(new(draft.Title, draft.Kind.ToString().ToLowerInvariant(), draft.Prompt));
        }
        return OutputSchemas.Check(root, Output.Schema!.Value).Count == 0 ? tasks.ToArray() : null;
    }

    public void Process(FactoryMembership member)
    {
        foreach (var (batch, mode) in store.Ready())
        {
            try
            {
                if (factory.Membership != member) return;
                var parent = jobs.GetJob(batch.ParentId);
                if (parent is null || !parent.Status.IsTerminal()) continue;
                if (parent.Status != JobStatus.Succeeded)
                {
                    store.Transition(batch, parent.Status.ToString());
                    continue;
                }
                var tasks = Read(parent.Result?.Output);
                if (tasks is null) store.Transition(batch, "Failed");
                else if (tasks.Length == 0) store.Transition(batch, "Empty");
                else if (mode == "review") store.Transition(batch, "Review", tasks);
                else Queue(member, parent, batch, tasks);
            }
            catch (Exception ex)
            {
                // A failed transaction remains pending. Allow other batches and loops to run.
                logger.LogWarning(ex, "Could not process the tasks from job {Id}", batch.ParentId);
            }
        }
    }

    public bool Decide(FactoryMembership member, Guid id, int cardId, bool approve)
    {
        var batch = store.ForRun(id, cardId).SingleOrDefault();
        if (batch is null) return false;
        if (batch.State == (approve ? "Queued" : "Dismissed")) return true;
        if (batch.State != "Review") throw new WorkflowException("These tasks are not awaiting review.", conflict: true);
        if (!approve) store.Transition(batch, "Dismissed");
        else if (jobs.GetJob(batch.ParentId) is { Status: JobStatus.Succeeded } parent)
            Queue(member, parent, batch, batch.Tasks);
        else throw new WorkflowException("The parent job is unavailable.", conflict: true);
        return true;
    }

    private void Queue(FactoryMembership member, JobState parent, WorkflowTaskBatch batch, WorkflowTaskItem[] tasks)
    {
        var children = tasks.Select(t => t with { JobId = Guid.NewGuid() }).ToArray();
        var events = children.Select(t => new JobCreated
        {
            JobId = t.JobId!.Value,
            Draft = new JobDraft
            {
                Title = t.Title,
                Kind = Enum.Parse<JobKind>(t.Kind, ignoreCase: true),
                Prompt = t.Prompt,
                RequiredCapabilities = parent.Draft.RequiredCapabilities,
                Repository = parent.Draft.Repository,
                PushBranch = parent.Draft.PushBranch,
                DependsOn = [parent.JobId],
                DedupKey = $"workflow:{t.JobId:N}",
            },
        }).ToArray();
        ledger.RecordBatch(events, (connection, tx) =>
        {
            if (factory.Membership != member) throw new WorkflowException("Factory membership changed.", conflict: true);
            WorkflowTaskStore.Transition(connection, tx, batch, "Queued", children);
        });
    }
}

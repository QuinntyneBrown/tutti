using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Tutti.Node.Factory;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Worker;

namespace Tutti.Node.Workflows;

/// <summary>Processes task lists on the computer that started the workflow, independently of the browser (L2-093).</summary>
public sealed class WorkflowTasks(WorkflowTaskStore store, WorkflowStore runs, LedgerStore jobs, LocalLedger ledger,
    CurrentFactory factory, IssueReview reviews, WorkflowBudgets budgets, TimeProvider time, ILogger<WorkflowTasks> logger)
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
                    "type": "object", "required": ["title", "prompt"], "additionalProperties": false,
                    "properties": {
                      "title": { "type": "string", "maxLength": 200, "pattern": "\\S" },
                      "prompt": { "type": "string", "maxLength": 8192, "pattern": "\\S" }
                    }
                  }
                }
              }
            }
            """),
    };

    private const int MaxIssues = 256;
    private static readonly JobOutputSpec IssueGraph = GraphSchema();

    private static readonly JobOutputSpec Publishing = GitHubCheckpoints.WithTasks(Output);

    public static JobOutputSpec OutputFor(string prompt) =>
        prompt is "@issue-graph" || prompt.StartsWith("@issue-graph\n", StringComparison.Ordinal) ||
        prompt.StartsWith("@issue-graph\r\n", StringComparison.Ordinal) ? IssueGraph :
        GitHubCheckpoints.Prefix(prompt) is not null ? Publishing : Output;

    // Reuse the ordinary generator's title and prompt rules. Only the owner can opt into graph output.
    private static JobOutputSpec GraphSchema()
    {
        var schema = JsonNode.Parse(Output.Schema!.Value.GetRawText())!;
        schema["description"] = "Return one task per selected open issue. IDs are positive issue numbers. " +
            "List direct prerequisite IDs in after, or [] for roots. Include every referenced ID in this batch.";
        var tasks = schema["properties"]!["tasks"]!;
        tasks["maxItems"] = MaxIssues;
        var task = tasks["items"]!;
        task["required"]!.AsArray().Add("id");
        task["required"]!.AsArray().Add("after");
        var id = new { type = "integer", minimum = 1, maximum = int.MaxValue };
        task["properties"]!["id"] = JsonSerializer.SerializeToNode(id);
        task["properties"]!["after"] = JsonSerializer.SerializeToNode(new
        {
            type = "array", items = id, uniqueItems = true, maxItems = JobDraftParser.MaxDependencies - 1
        });
        return Output with { Schema = schema.Deserialize<JsonElement>() };
    }

    private static string SharedInstructions(string prompt)
    {
        const string marker = "\n@each-issue\n";
        var text = prompt.ReplaceLineEndings("\n");
        var at = text.IndexOf(marker, StringComparison.Ordinal);
        return at < 0 ? "" : text[(at + marker.Length)..].Trim();
    }

    // Recheck peer results before passing them to the ledger. Count decoded text after adding shared instructions.
    internal static bool InvalidGraph(JobDraft draft, JsonElement? output) =>
        draft.Output?.Schema is { } schema && OutputFor(draft.Prompt).Schema is { } expected &&
        JsonElement.DeepEquals(schema, expected) && Read(output, draft.Prompt) is null;

    private static WorkflowTaskItem[]? Read(JsonElement? output, string prompt)
    {
        var spec = OutputFor(prompt);
        var graph = spec == IssueGraph;
        var policy = spec == Publishing ? GitHubCheckpoints.Prefix(prompt) : null;
        if (output is not { ValueKind: JsonValueKind.Object } root ||
            root.EnumerateObject().Count() != (policy is null ? 1 : 2) ||
            (policy is not null && !root.TryGetProperty("checkpoints", out _)) ||
            !root.TryGetProperty("tasks", out var list) ||
            list.ValueKind != JsonValueKind.Array || list.GetArrayLength() > (graph ? MaxIssues : 20)) return null;
        foreach (var item in list.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object || item.EnumerateObject().Count() != (graph ? 4 : 2) ||
                item.EnumerateObject().Select(p => p.Name).Distinct().Count() != (graph ? 4 : 2)) return null;
        }
        if (OutputSchemas.Check(root, spec.Schema!.Value).Count != 0) return null;
        var common = graph ? SharedInstructions(prompt) : "";
        var quality = graph && IssueReview.Enabled(prompt);
        var bytes = 0;
        var tasks = new List<WorkflowTaskItem>();
        foreach (var item in list.EnumerateArray())
        {
            int? issue = null;
            int[]? after = null;
            if (graph)
            {
                if (!item.GetProperty("id").TryGetInt32(out var n)) return null;
                issue = n;
                var dependencies = new List<int>();
                foreach (var edge in item.GetProperty("after").EnumerateArray())
                {
                    if (!edge.TryGetInt32(out var target)) return null;
                    dependencies.Add(target);
                }
                after = dependencies.ToArray();
            }
            var text = policy + item.GetProperty("prompt").GetString()!;
            if (common.Length > 0) text += "\n\n" + common;
            if (text.Length > 8192) return null;
            var draft = JobDraftParser.Parse(JsonSerializer.SerializeToElement(new
            {
                title = item.GetProperty("title"), prompt = text
            })).Draft;
            if (draft is null) return null;
            bytes += Encoding.UTF8.GetByteCount(draft.Title) + Encoding.UTF8.GetByteCount(draft.Prompt);
            if (bytes > JobOutputReader.MaxBytes) return null;
            tasks.Add(new(draft.Title, draft.Prompt, Id: issue, After: after,
                Check: quality ? new WorkflowCheck("work") : null));
        }
        return graph ? Order(tasks) : tasks.ToArray();
    }

    // Validate the entire graph first. Topological order affects insertion only, never the set of dependencies.
    private static WorkflowTaskItem[]? Order(List<WorkflowTaskItem> tasks)
    {
        var items = new Dictionary<int, WorkflowTaskItem>();
        foreach (var task in tasks)
            if (!items.TryAdd(task.Id!.Value, task)) return null;
        var plan = new List<WorkflowTaskItem>();
        var visiting = new HashSet<int>();
        var added = new HashSet<int>();
        foreach (var id in items.Keys)
            if (!Visit(id)) return null;
        return plan.ToArray();

        bool Visit(int id)
        {
            if (added.Contains(id)) return true;
            if (!visiting.Add(id) || !items.TryGetValue(id, out var task)) return false;
            foreach (var dependency in task.After!)
                if (!Visit(dependency)) return false;
            visiting.Remove(id);
            added.Add(id);
            plan.Add(task);
            return true;
        }
    }

    public void Process(FactoryMembership member)
    {
        foreach (var (runId, card) in store.AwaitingChecks())
        {
            try
            {
                if (factory.Membership != member) return;
                if (store.ForRun(runId, card).SingleOrDefault() is { State: "Auditing" } current &&
                    jobs.GetJob(current.ParentId) is { Status: JobStatus.Succeeded } parent)
                    reviews.Advance(member, runId, parent, current, PolicyOf(runId));
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Could not review workflow {Run} card {Card}", runId, card);
            }
        }
        foreach (var (runId, batch, mode) in store.Ready())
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
                if (parent.Findings is { Length: > 0 } findings && findings.All(f => f.Outcome == "descope"))
                {
                    store.Transition(batch, "Empty");
                    continue;
                }
                var tasks = Read(parent.Result?.Output, parent.Draft.Prompt);
                if (tasks is null) store.Transition(batch, "Failed");
                else if (tasks.Length == 0) store.Transition(batch, "Empty");
                else if (mode == "review" && PolicyOf(runId).Release?.First == true)
                    Queue(member, parent, Released(batch, "policy"), tasks, runId); // L2-277
                else if (mode == "review") store.Transition(batch, "Review", tasks);
                else Queue(member, parent, batch, tasks, runId);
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
        if (approve && batch.State == "Auditing" && batch.Tasks.Any(t => t.Check!.Hold) && jobs.GetJob(batch.ParentId) is { } planner)
            reviews.Advance(member, id, planner, batch, PolicyOf(id), approve: true); // Other tasks go on meanwhile (L2-277 AC3).
        if (approve && batch.State is "Auditing" or "Verified") return true;
        if (!approve && batch.State == "Cancelled") return true;
        if (batch.State != "Review") throw new WorkflowException("These tasks are not awaiting review.", conflict: true);
        if (!approve && batch.Tasks.Any(t => t.Check is not null))
            store.Transition(batch, "Cancelled", batch.Tasks.Where(t => t.JobId is not null).ToArray());
        else if (!approve) store.Transition(batch, "Dismissed");
        else if (jobs.GetJob(batch.ParentId) is { Status: JobStatus.Succeeded } parent)
            Queue(member, parent, batch.Tasks.Any(t => t.Check!= null && t.JobId is not null) ? batch : Released(batch, "owner"), batch.Tasks, id);
        else throw new WorkflowException("The parent job is unavailable.", conflict: true);
        return true;
    }

    /// <summary>The run's lists that can still start something.</summary>
    internal IEnumerable<WorkflowTaskBatch> Open(Guid run) => store.ForRun(run).Where(b => b.State is "Waiting" or "Review" or "Auditing");

    private WorkflowTaskBatch Released(WorkflowTaskBatch batch, string by) =>
        batch with { Releases = [.. batch.Releases ?? [], new("first", by, time.GetUtcNow())] };

    private WorkflowPolicy PolicyOf(Guid runId) => runs.Get(runId)?.Definition.Unattended ?? new();

    private void Queue(FactoryMembership member, JobState parent, WorkflowTaskBatch batch, WorkflowTaskItem[] tasks, Guid runId)
    {
        if (IssueReview.Enabled(parent.Draft.Prompt))
        {
            reviews.Advance(member, runId, parent, batch with { Tasks = tasks }, PolicyOf(runId), approve: true);
            return;
        }
        var children = tasks.Select(t => t with { JobId = Guid.NewGuid() }).ToArray();
        var ids = children.Where(t => t.Id.HasValue).ToDictionary(t => t.Id!.Value, t => t.JobId!.Value);
        // Only the owner's generator can opt into the child contract, never a generated prompt.
        var output = GitHubCheckpoints.Prefix(parent.Draft.Prompt) is null ? null : GitHubCheckpoints.Evidence;
        var events = children.Select(t => new JobCreated
        {
            JobId = t.JobId!.Value,
            Draft = new JobDraft
            {
                Title = t.Title,
                Prompt = t.Prompt,
                Output = output,
                LocalOnly = parent.Draft.LocalOnly,
                ExternalOnly = parent.Draft.ExternalOnly,
                TargetComputer = parent.Draft.TargetComputer,
                ModelTier = parent.Draft.ModelTier,
                RequiredCapabilities = parent.Draft.RequiredCapabilities,
                Repository = parent.Draft.Repository,
                PushBranch = parent.Draft.PushBranch,
                DependsOn = [parent.JobId, .. (t.After ?? []).Select(id => ids[id])],
                DedupKey = $"workflow:{t.JobId:N}",
            },
        }).ToArray();
        ledger.RecordBatch(budgets.Hold(runId, events), (connection, tx) =>
        {
            if (factory.Membership != member) throw new WorkflowException("Factory membership changed.", conflict: true);
            WorkflowTaskStore.Transition(connection, tx, batch, "Queued", children);
        });
    }
}

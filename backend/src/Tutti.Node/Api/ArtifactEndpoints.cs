using Tutti.Node.Clients;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Security;
using Tutti.Node.Workflows;

namespace Tutti.Node.Api;

/// <summary>L2-097. Scope every request before resolving a file. URLs contain only opaque IDs.</summary>
internal static class ArtifactEndpoints
{
    internal sealed record Group(Guid JobId, string Title, IReadOnlyList<ArtifactInfo> Files, int? CardId = null, int? TaskNumber = null);

    public static void MapJobArtifacts(this RouteGroupBuilder api)
    {
        var routes = api.MapGroup("/jobs/{id:guid}/artifacts");
        routes.AddEndpointFilter(async (context, next) =>
        {
            var http = context.HttpContext;
            http.Response.Headers.CacheControl = "no-store";
            if (http.Client() is null && !http.RequestServices.GetRequiredService<LocalSession>().HasValidSession(http.Request))
                return Results.Unauthorized();
            return await next(context);
        });

        routes.MapGet("", (HttpContext http, Guid id, LedgerStore store) =>
            JobEndpoints.Visible(http, store.GetJob(id)) is { } job
                ? Results.Ok(ArtifactStore.List(job) is { Count: > 0 } files
                    ? new[] { new Group(id, job.Draft.Title, files) } : []) : JobEndpoints.JobNotFound(id));
        routes.MapGet("/{artifactId:guid}", async (HttpContext http, Guid id, Guid artifactId, LedgerStore store, ArtifactTransfers transfers, CancellationToken ct) =>
            JobEndpoints.Visible(http, store.GetJob(id)) is { } job
                ? await Download(job, artifactId, transfers, ct) : JobEndpoints.JobNotFound(id));
    }

    // Mounted inside the owner-only workflow group. Do not trust a job ID provided by a caller.
    public static void MapRunArtifacts(this RouteGroupBuilder workflows)
    {
        var routes = workflows.MapGroup("/{id:guid}/artifacts");
        routes.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            return await next(context);
        });
        routes.MapGet("", (Guid id, WorkflowStore runs, LedgerStore ledger) =>
            runs.Get(id) is { } run ? Results.Ok(RunGroups(run, runs, ledger)) : Results.NotFound());
        routes.MapGet("/{jobId:guid}/{artifactId:guid}", async (Guid id, Guid jobId, Guid artifactId, WorkflowStore runs,
            LedgerStore ledger, ArtifactTransfers transfers, CancellationToken ct) =>
            runs.Get(id) is { } run && Members(run, runs).Any(m => m.JobId == jobId) && ledger.GetJob(jobId) is { } job
                ? await Download(job, artifactId, transfers, ct) : Results.NotFound());
    }

    private static IEnumerable<(Guid JobId, int CardId, int? TaskNumber)> Members(WorkflowRun run, WorkflowStore runs)
    {
        foreach (var card in run.Jobs)
        {
            yield return (card.JobId, card.CardId, null);
            var batch = run.TaskLists?.FirstOrDefault(b => b.ParentId == card.JobId);
            if (batch is null) continue;
            for (var i = 0; i < batch.Jobs.Length; i++)
                if (batch.Jobs[i].JobId is { } child) yield return (child, card.CardId, i + 1);
        }
        foreach (var sub in run.SubRuns ?? [])
        {
            if (sub.Deferred || runs.Get(sub.RunId) is not { } childRun) continue;
            foreach (var member in Members(childRun, runs))
                yield return (member.JobId, sub.CardId, member.TaskNumber);
        }
    }

    private static IEnumerable<Group> RunGroups(WorkflowRun run, WorkflowStore runs, LedgerStore ledger)
    {
        foreach (var (id, card, task) in Members(run, runs))
            if (ledger.GetJob(id) is { } job && ArtifactStore.List(job) is { Count: > 0 } files)
                yield return new(id, job.Draft.Title, files, card, task);
    }

    private static IResult MissingFile() => Results.Problem(statusCode: 404, title: "File not found");

    private static async Task<IResult> Download(JobState job, Guid artifactId, ArtifactTransfers transfers, CancellationToken ct)
    {
        var json = ArtifactStore.SavedJson(job);
        var info = json?.Info ?? job.Result?.Artifacts?.FirstOrDefault(f => f.Id == artifactId);
        if (info is null || info.Id != artifactId) return MissingFile();
        var (bytes, unavailable) = json is null
            ? await transfers.FetchAsync(job, info, ct) : (json.Content, false);
        if (unavailable || bytes is not null && !info.Matches(bytes))
            return Results.Problem(statusCode: 503, title: "File unavailable", detail: "Check that the computer that ran the job is online and try again.");
        if (bytes is null) return MissingFile();
        return Results.File(bytes, "application/octet-stream", info.Name);
    }
}

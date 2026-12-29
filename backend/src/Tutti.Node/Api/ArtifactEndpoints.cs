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
        routes.MapGet("/{jobId:guid}/{artifactId:guid}", (Guid id, Guid jobId, Guid artifactId, WorkflowStore runs,
            LedgerStore ledger, ArtifactTransfers transfers, CancellationToken ct) => FileOf(id, jobId, artifactId, runs, ledger, transfers, ct, preview: false));
        // L2-286 AC2: a picture to choose from.
        routes.MapGet("/{jobId:guid}/{artifactId:guid}/preview", (Guid id, Guid jobId, Guid artifactId, WorkflowStore runs,
            LedgerStore ledger, ArtifactTransfers transfers, CancellationToken ct) => FileOf(id, jobId, artifactId, runs, ledger, transfers, ct, preview: true));

        static async Task<IResult> FileOf(Guid id, Guid jobId, Guid artifactId, WorkflowStore runs, LedgerStore ledger, ArtifactTransfers transfers,
            CancellationToken ct, bool preview) =>
            runs.Get(id) is { } run && (WorkflowStore.Members(run, runs.Get).Any(m => m.JobId == jobId) || run.Inherited?.After.Contains(jobId) == true) && ledger.GetJob(jobId) is { } job
                ? await Download(job, artifactId, transfers, ct, preview) : Results.NotFound();
    }

    /// <summary>The type of a picture, from its first bytes and never from its name; null when it is not one a page may show.</summary>
    private static string? ImageType(ReadOnlySpan<byte> bytes) =>
        bytes.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]) ? "image/jpeg" :
        bytes.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47]) ? "image/png" :
        bytes.StartsWith("GIF8"u8) ? "image/gif" :
        bytes.Length > 12 && bytes.StartsWith("RIFF"u8) && bytes[8..].StartsWith("WEBP"u8) ? "image/webp" : null;

    private static IEnumerable<Group> RunGroups(WorkflowRun run, WorkflowStore runs, LedgerStore ledger)
    {
        foreach (var (id, card, task) in WorkflowStore.Members(run, runs.Get))
            if (ledger.GetJob(id) is { } job && ArtifactStore.List(job) is { Count: > 0 } files)
                yield return new(id, job.Draft.Title, files, card, task);
    }

    private static IResult MissingFile() => Results.Problem(statusCode: 404, title: "File not found");

    private static async Task<IResult> Download(JobState job, Guid artifactId, ArtifactTransfers transfers, CancellationToken ct, bool preview = false)
    {
        var json = ArtifactStore.SavedJson(job);
        var info = json?.Info ?? job.Result?.Artifacts?.FirstOrDefault(f => f.Id == artifactId);
        if (info is null || info.Id != artifactId) return MissingFile();
        if (transfers.Deleted(info.Id)) return MissingFile();
        if (info.Size > Worker.ArtifactCollector.MaxFile)
        {
            var path = await transfers.Original(job, info, ct);
            if (path is null) return Results.StatusCode(503);
            if (!preview) return Results.File(path, "application/octet-stream", info.Name, enableRangeProcessing: true);
            using var input = File.OpenRead(path);
            var header = new byte[16];
            input.ReadExactly(header);
            return ImageType(header) is { } mime ? Results.File(path, mime) : Results.StatusCode(415);
        }
        var (bytes, unavailable) = json is null
            ? await transfers.FetchAsync(job, info, ct) : (json.Content, false);
        if (unavailable || bytes is not null && !info.Matches(bytes))
            return Results.Problem(statusCode: 503, title: "File unavailable", detail: "Check that the computer that ran the job is online and try again.");
        if (bytes is null) return MissingFile();
        if (preview) return ImageType(bytes) is { } type ? Results.File(bytes, type) : Results.Problem(statusCode: 415, title: "This file has no preview");
        return Results.File(bytes, "application/octet-stream", info.Name);
    }
}

using Tutti.Node.Health;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;

namespace Tutti.Node.Api;

public static class JobEndpoints
{
    public static RouteGroupBuilder MapJobEndpoints(this RouteGroupBuilder api)
    {
        // L2-020: submit a job draft.
        api.MapPost("/jobs", async (HttpContext context, JobSubmission submission, NodeHealth health) =>
        {
            if (health.Storage.Status == HealthState.Unhealthy)
                return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Storage is unavailable");

            var (document, error) = await JsonBody.ReadAsync(context);
            if (error is not null) return error;
            using (document)
            {
                var validation = JobDraftParser.Parse(document!.RootElement);
                if (!validation.IsValid) return Invalid(validation.Errors, validation.Code);

                var result = submission.Submit(validation.Draft!);
                return Results.Accepted($"/api/jobs/{result.JobId}", new
                {
                    jobId = result.JobId,
                    status = result.Status.ToString(),
                    deduplicated = result.Deduplicated,
                });
            }
        });

        // L2-036 AC3: list jobs with filters and cursor paging.
        api.MapGet("/jobs", (string? status, string? kind, Guid? node, string? q, int? limit, string? cursor, JobQueries queries) =>
        {
            var errors = new Dictionary<string, string[]>();
            if (status is not null && !JobQueries.StatusGroups.ContainsKey(status))
                errors["status"] = [$"Must be one of {string.Join(", ", JobQueries.StatusGroups.Keys)}."];
            JobKind? parsedKind = null;
            if (kind is not null)
            {
                if (Enum.TryParse<JobKind>(kind, ignoreCase: true, out var k)) parsedKind = k;
                else errors["kind"] = ["Unknown job kind."];
            }
            if (limit is < 1 or > JobQueries.MaxLimit) errors["limit"] = [$"Must be from 1 to {JobQueries.MaxLimit}."];
            if (cursor is not null && !JobQueries.IsValidCursor(cursor)) errors["cursor"] = ["Unknown cursor."];
            if (errors.Count > 0) return Results.ValidationProblem(errors, title: "The query is not valid");

            return Results.Ok(queries.List(new JobQuery(status, parsedKind, node, q, limit ?? 50, cursor)));
        });

        api.MapGet("/jobs/{id:guid}", (Guid id, LedgerStore store) =>
            store.GetJob(id) is { } job ? Results.Ok(job) : JobNotFound(id));

        // L2-053 AC2: the job's full event history in ledger order.
        api.MapGet("/jobs/{id:guid}/events", (Guid id, LedgerStore store) =>
        {
            var events = store.EventsFor(id);
            return events.Count == 0 ? JobNotFound(id) : Results.Ok(events);
        });

        // L2-030: the job's recorded output (streamed live from slice 062).
        api.MapGet("/jobs/{id:guid}/output", (Guid id, LedgerStore store, Worker.OutputLog output) =>
            store.GetJob(id) is null ? JobNotFound(id) : Results.Text(output.Read(id) ?? "", "text/plain; charset=utf-8"));

        return api;
    }

    public static IResult JobNotFound(Guid id) =>
        Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Job not found", detail: $"There is no job {id}.");

    /// <summary>A 400 problem listing each invalid field, with an optional machine-readable error code.</summary>
    public static IResult Invalid(IDictionary<string, string[]> errors, string? code = null) =>
        Results.ValidationProblem(errors, title: "The job draft is not valid",
            extensions: code is null ? null : new Dictionary<string, object?> { ["code"] = code });
}

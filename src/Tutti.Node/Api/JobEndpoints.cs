using Tutti.Node.Health;
using Tutti.Node.Jobs;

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

        return api;
    }

    /// <summary>A 400 problem listing each invalid field, with an optional machine-readable error code.</summary>
    public static IResult Invalid(IDictionary<string, string[]> errors, string? code = null) =>
        Results.ValidationProblem(errors, title: "The job draft is not valid",
            extensions: code is null ? null : new Dictionary<string, object?> { ["code"] = code });
}

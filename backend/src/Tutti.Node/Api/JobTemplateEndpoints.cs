using Tutti.Node.Factory;
using Tutti.Node.Health;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Security;
using Tutti.Node.Workflows;

namespace Tutti.Node.Api;

/// <summary>Owner routes for reusable job templates, parameterized execution and .job.json file exchange (L2-314).</summary>
public static class JobTemplateEndpoints
{
    private sealed record JobFile(string Format, int Version, JobTemplateDefinition Definition);
    private const string Format = "tutti.job";
    private const int Version = 1;

    public static RouteGroupBuilder MapJobTemplateEndpoints(this RouteGroupBuilder api)
    {
        var owner = api.MapGroup("/jobs").RequireOwner();
        owner.AddEndpointFilter(async (context, next) =>
        {
            var services = context.HttpContext.RequestServices;
            if (services.GetRequiredService<NodeHealth>().Storage.Status == HealthState.Unhealthy)
                return Results.Problem(statusCode: 503, title: "Storage is unavailable");
            if (services.GetRequiredService<CurrentFactory>().Membership is null)
                return Results.Problem(statusCode: 409, title: "Join a factory first");
            try { return await next(context); }
            catch (WorkflowException ex) { return Results.Problem(statusCode: ex.Conflict ? 409 : 400, title: ex.Message); }
        });

        owner.MapPost("/templated", Read<TemplatedJobRequest>((HttpContext context, TemplatedJobRequest request) =>
        {
            if (request.Definition is null) throw new WorkflowException("The job template definition is missing.");
            var rawDeps = (request.DependsOn?.Length ?? 0) + (request.DependsOnWorkflows?.Length ?? 0);
            if (rawDeps > JobDraftParser.MaxDependencies)
                return JobEndpoints.Invalid(new Dictionary<string, string[]>
                {
                    ["dependsOn"] = [$"Choose at most {JobDraftParser.MaxDependencies} prerequisites."],
                }, WorkflowChaining.InvalidDependency);
            var depJobs = (request.DependsOn ?? []).Distinct().ToArray();
            var depWorkflows = (request.DependsOnWorkflows ?? []).Distinct().ToArray();
            var services = context.RequestServices;
            var draft = request.Definition.Resolve(request.Values) with
            {
                DependsOn = depJobs,
                DependsOnWorkflows = depWorkflows.Length == 0 ? null : depWorkflows,
            };
            var result = services.GetRequiredService<JobSubmission>().Submit(draft);
            if (result.Refused)
                return JobEndpoints.Invalid(new Dictionary<string, string[]> { ["dependsOn"] = [result.Message!] }, result.Code);
            return Results.Accepted($"/api/jobs/{result.JobId}", new
            {
                jobId = result.JobId,
                status = result.Status.ToString(),
                deduplicated = result.Deduplicated,
                waiting = services.GetRequiredService<Scheduling.UnrunnableJobs>()
                    .WaitingFor(services.GetRequiredService<LedgerStore>().GetJob(result.JobId)),
            });
        }));

        var templates = owner.MapGroup("/templates");
        templates.MapGet("", (JobTemplates store) => Results.Ok(store.List()));
        templates.MapGet("/{id:guid}", (Guid id, JobTemplates store) =>
            store.Get(id) is { } item ? Results.Ok(item) : Results.NotFound());
        templates.MapPost("", (HttpContext context, JobTemplates store) =>
            WorkflowEndpoints.Read<JobTemplate>(context, item => Results.Ok(store.Save(item))));
        templates.MapDelete("/{id:guid}", (Guid id, int revision, JobTemplates store) =>
        {
            store.Delete(id, revision);
            return Results.NoContent();
        });

        var files = templates.MapGroup("");
        files.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            return await next(context);
        });
        files.MapGet("/{id:guid}/download", (Guid id, JobTemplates store) =>
            store.Get(id) is { } item ? Download(item.Definition) : Results.NotFound());
        files.MapPost("/download", Read<JobTemplateDefinition>(Download, WorkflowFileEndpoints.FileJson));
        files.MapPost("/upload", Read<JobFile>(file =>
        {
            if (file.Format != Format || file.Version != Version)
                throw new WorkflowException("Choose a version 1 Tutti job file.");
            if (file.Definition is null) throw new WorkflowException("The job template definition is missing.");
            file.Definition.Validate();
            return Results.Ok(file.Definition);
        }, WorkflowFileEndpoints.FileJson));

        return api;
    }

    private static Func<HttpContext, Task<IResult>> Read<T>(Func<T, IResult> action, System.Text.Json.JsonSerializerOptions? options = null) =>
        http => WorkflowEndpoints.Read(http, action, options);

    private static Func<HttpContext, Task<IResult>> Read<T>(Func<HttpContext, T, IResult> action, System.Text.Json.JsonSerializerOptions? options = null) =>
        http => WorkflowEndpoints.Read<T>(http, value => action(http, value), options);

    private static IResult Download(JobTemplateDefinition definition)
    {
        if (definition is null) throw new WorkflowException("The job template definition is missing.");
        definition.Validate();
        return WorkflowFileEndpoints.Attachment(new JobFile(Format, Version, definition), definition.Title, "job");
    }
}

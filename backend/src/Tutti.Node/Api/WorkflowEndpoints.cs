using System.Text.Json;
using Tutti.Node.Factory;
using Tutti.Node.Health;
using Tutti.Node.Security;
using Tutti.Node.Workflows;

namespace Tutti.Node.Api;

public static class WorkflowEndpoints
{
    internal const int BodyLimit = 1024 * 1024;

    public static RouteGroupBuilder MapWorkflowEndpoints(this RouteGroupBuilder api)
    {
        var owner = api.MapGroup("").RequireOwner();
        owner.AddEndpointFilter(async (context, next) =>
        {
            var services = context.HttpContext.RequestServices;
            if (services.GetRequiredService<NodeHealth>().Storage.Status == HealthState.Unhealthy)
                return Results.Problem(statusCode: 503, title: "Storage is unavailable");
            if (services.GetRequiredService<CurrentFactory>().Membership is null)
                return Results.Problem(statusCode: 409, title: "Join a factory first");
            try { return await next(context); }
            catch (DecisionException ex)
            {
                return Results.ValidationProblem(ex.Errors.ToDictionary(e => e.Key, e => new[] { e.Value }), title: ex.Message);
            }
            catch (WorkflowException ex)
            {
                return Results.Problem(statusCode: ex.Conflict ? 409 : 400, title: ex.Message,
                    extensions: ex.Code is null ? null : new Dictionary<string, object?> { ["code"] = ex.Code });
            }
        });
        // L2-349. Reader-only annotations never enter the workflow or job ledger.
        owner.MapGet("/prompt-explanations/{digest}", async (string digest, Storage.IAppDataPaths paths, HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            if (digest.Length != 64 || !digest.All(char.IsAsciiHexDigit)) return Results.BadRequest();
            var path = Path.Combine(paths.DataDirectory, "prompt-explanations", digest.ToLowerInvariant() + ".txt");
            if (!File.Exists(path)) return Results.NoContent();
            var text = await File.ReadAllTextAsync(path, context.RequestAborted);
            return Results.Json(text);
        });

        var schedules = owner.MapGroup("/schedules");
        schedules.MapGet("", (WorkSchedules work) => Results.Ok(work.List()));
        schedules.MapPost("", (HttpContext context, WorkSchedules work) =>
            Read<ScheduleRequest>(context, request =>
            {
                var summary = work.Create(request);
                return Results.Created("/api/schedules", summary);
            }));
        schedules.MapDelete("/{id:guid}", (Guid id, WorkSchedules work) =>
            work.Stop(id) ? Results.NoContent() : Results.NotFound());

        var routes = owner.MapGroup("/workflows");
        routes.MapGet("/report-cards", (WorkflowReports reports, bool? controls) => Results.Ok(reports.List(controls == true)));
        routes.MapPost("/{id:guid}/restart", (HttpContext context, Guid id, WorkflowService service) =>
            Read<RestartRequest>(context, request => service.Restart(id, request) is { } state
                ? Results.Accepted(value: state.View) : Results.NotFound()));
        routes.MapPost("/{id:guid}/restart/{requestId:guid}/cancel", (Guid id, Guid requestId, WorkflowService service) =>
            service.CancelRestart(id, requestId) ? Results.NoContent() : Results.NotFound());
        routes.MapRunArtifacts();
        routes.MapWorkflowFiles();
        routes.MapWorkflowEmail();
        routes.MapGet("", (WorkflowFacts facts, WorkflowStore store, bool? active) =>
            Results.Ok(active == true ? store.Recent(active: true) : facts.Recent()));
        routes.MapGet("/{id:guid}", (Guid id, WorkflowStore store, WorkflowChaining chaining, Ledger.LedgerStore ledger) =>
            store.Get(id) is { } run ? Results.Ok(chaining.Annotate(run.WithEvidence(store, ledger))) : Results.NotFound());
        routes.MapPost("/{id:guid}/dismiss", (Guid id, WorkflowFacts facts) => facts.Dismiss(id) ? Results.NoContent() : Results.NotFound());
        routes.MapGet("/{id:guid}/notices", (Guid id, WorkflowNotices notices) =>
            notices.ForRun(id) is { } found ? Results.Ok(found) : Results.NotFound());
        // L2-275: what stopped the run, and running it again from there.
        routes.MapGet("/{id:guid}/resume", (Guid id, WorkflowService service) =>
            service.PlanResume(id) is { } plan ? Results.Ok(plan) : Results.NotFound());
        routes.MapPost("/{id:guid}/resume", (HttpContext context, Guid id, WorkflowService service) =>
            Read<ResumeRequest>(context, request => service.Resume(id, request) is { } run ? Results.Ok(run) : Results.NotFound()));
        // L2-269: how much work each run finished between the owner's interventions.
        routes.MapGet("/{id:guid}/score", (Guid id, WorkflowScores scores) =>
            scores.ForRun(id) is { } score ? Results.Ok(score) : Results.NotFound());
        // L2-343: suggest safe, allowlisted improvements for a finished run's saved template.
        routes.MapPost("/{id:guid}/suggest-improvements", (Guid id, TemplateImprovements improvements) =>
            improvements.Start(id) is { } started ? Results.Accepted($"/api/workflows/{id}/improvements", started) : Results.NotFound());
        routes.MapGet("/{id:guid}/improvements", (Guid id, TemplateImprovements improvements) =>
            improvements.Get(id) is { } found ? Results.Ok(found) : Results.NotFound());
        routes.MapGet("/score", (HttpContext context, WorkflowScores scores, int days = 7, bool download = false) =>
        {
            if (days is not (7 or 30)) return Results.Problem(statusCode: 400, title: "Choose 7 or 30 days.");
            if (download) context.Response.Headers.ContentDisposition = $"attachment; filename=\"tutti-score-{days}-days.json\"";
            return Results.Ok(scores.Since(days));
        });
        routes.MapPost("", (HttpContext context, WorkflowService service, WorkflowChaining chaining) =>
            Read<WorkflowRequest>(context, request =>
            {
                var run = service.Start(request);
                return Results.Accepted($"/api/workflows/{run.Id}", chaining.Annotate(run));
            }));

        routes.MapGet("/loops", (WorkflowSchedules schedules) => Results.Ok(schedules.Active()));
        routes.MapPost("/loops/{id:guid}/stop", (Guid id, WorkflowService service) =>
            service.Stop(id) ? Results.NoContent() : Results.NotFound());

        routes.MapPost("/{id:guid}/pauses/{cardId:int}/continue", (Guid id, int cardId, WorkflowService service) =>
            service.Continue(id, cardId) ? Results.NoContent() : Results.NotFound());
        // L2-286: a pause that asks for approval or answers.
        routes.MapGet("/{id:guid}/pauses/{cardId:int}", (Guid id, int cardId, PauseDecisions decisions) =>
            decisions.Form(id, cardId) is { } form ? Results.Ok(form) : Results.NotFound());
        routes.MapPut("/{id:guid}/pauses/{cardId:int}/draft", (HttpContext context, Guid id, int cardId, PauseDecisions decisions) =>
            Read<DecisionDraft>(context, draft => decisions.Keep(id, cardId, draft) ? Results.NoContent() : Results.Problem(statusCode: 409, title: "This step is not paused.")));
        routes.MapPost("/{id:guid}/pauses/{cardId:int}/decide", (HttpContext context, Guid id, int cardId, WorkflowService service) =>
            Read<DecisionRequest>(context, request => service.Decide(id, cardId, request) ? Results.NoContent() : Results.NotFound()));
        routes.MapPost("/{id:guid}/pauses/{cardId:int}/retry-email", (Guid id, int cardId, WorkflowNotifications queue) =>
        {
            queue.Retry(id, cardId);
            return Results.NoContent();
        });

        // L2-282: what the run used, and what to do when that reached a limit.
        routes.MapGet("/{id:guid}/limits", (Guid id, WorkflowBudgets budgets) =>
            budgets.Of(id) is { } state ? Results.Ok(state) : Results.NotFound());
        routes.MapPost("/{id:guid}/limits", (HttpContext context, Guid id, WorkflowService service) =>
            Read<LimitPolicy>(context, limits => service.Limit(id, limits) is { } state ? Results.Ok(state) : Results.NotFound()));
        routes.MapPost("/{id:guid}/stop", (Guid id, WorkflowService service) =>
            service.StopRun(id) ? Results.NoContent() : Results.NotFound());
        // L2-281: emails about the run that did not go out.
        routes.MapPost("/{id:guid}/retry-email", (Guid id, WorkflowEvents events) =>
        {
            events.Retry(id);
            return Results.NoContent();
        });

        var tasks = routes.MapGroup("/{id:guid}/tasks/{cardId:int}");
        tasks.MapPost("/approve", (Guid id, int cardId, WorkflowService service) =>
            service.Decide(id, cardId, approve: true) ? Results.NoContent() : Results.NotFound());
        tasks.MapPost("/dismiss", (Guid id, int cardId, WorkflowService service) =>
            service.Decide(id, cardId, approve: false) ? Results.NoContent() : Results.NotFound());

        var templates = routes.MapGroup("/templates");
        templates.MapGet("", (WorkflowFacts facts) => Results.Ok(facts.Templates()));
        templates.MapGet("/{id:guid}", (Guid id, WorkflowTemplates store) =>
            store.Get(id) is { } item ? Results.Ok(item) : Results.NotFound());
        templates.MapGet("/{id:guid}/previous", (Guid id, WorkflowTemplates store) =>
            store.PreviousVersion(id) is { } previous ? Results.Ok(previous) : Results.NotFound());
        templates.MapPost("/{id:guid}/revert", (HttpContext context, Guid id, WorkflowTemplates store) =>
            Read<RevertTemplateRequest>(context, request =>
                store.Revert(id, request.Revision) is { } reverted ? Results.Ok(reverted) : Results.NotFound()));
        templates.MapPost("", (HttpContext context, WorkflowTemplates store) =>
            Read<WorkflowTemplate>(context, item => Results.Ok(store.Save(item))));
        templates.MapDelete("/{id:guid}", (Guid id, int revision, WorkflowTemplates store) =>
        {
            store.Delete(id, revision);
            return Results.NoContent();
        });
        return api;
    }

    internal static async Task<IResult> Read<T>(HttpContext context, Func<T, IResult> submit,
        JsonSerializerOptions? options = null)
    {
        var (document, error) = await JsonBody.ReadAsync(context, BodyLimit);
        if (error is not null) return error;
        using (document)
        {
            T? request;
            try { request = document!.Deserialize<T>(options ?? WorkflowDefinition.Json); }
            catch (JsonException) { return Results.Problem(statusCode: 400, title: "Check the workflow fields."); }
            return request is null ? Results.BadRequest() : submit(request);
        }
    }
}

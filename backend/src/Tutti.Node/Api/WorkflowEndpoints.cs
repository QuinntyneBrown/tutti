using System.Text.Json;
using Tutti.Node.Factory;
using Tutti.Node.Health;
using Tutti.Node.Security;
using Tutti.Node.Workflows;

namespace Tutti.Node.Api;

public static class WorkflowEndpoints
{
    public static RouteGroupBuilder MapWorkflowEndpoints(this RouteGroupBuilder api)
    {
        var routes = api.MapGroup("/workflows").RequireOwner();
        routes.AddEndpointFilter(async (context, next) =>
        {
            var services = context.HttpContext.RequestServices;
            if (services.GetRequiredService<NodeHealth>().Storage.Status == HealthState.Unhealthy)
                return Results.Problem(statusCode: 503, title: "Storage is unavailable");
            if (services.GetRequiredService<CurrentFactory>().Membership is null)
                return Results.Problem(statusCode: 409, title: "Join a factory first");
            try { return await next(context); }
            catch (WorkflowException ex) { return Results.Problem(statusCode: ex.Conflict ? 409 : 400, title: ex.Message); }
        });
        routes.MapGet("", (WorkflowStore store) => Results.Ok(store.Recent()));
        routes.MapGet("/{id:guid}", (Guid id, WorkflowStore store) =>
            store.Get(id) is { } run ? Results.Ok(run) : Results.NotFound());
        routes.MapPost("", async (HttpContext context, WorkflowService service) =>
        {
            var (document, error) = await JsonBody.ReadAsync(context, 1024 * 1024);
            if (error is not null) return error;
            using (document)
            {
                WorkflowRequest? request;
                try { request = document!.Deserialize<WorkflowRequest>(WorkflowDefinition.Json); }
                catch (JsonException) { return Results.Problem(statusCode: 400, title: "Check the workflow fields."); }
                if (request is null) return Results.BadRequest();
                var run = service.Start(request);
                return Results.Accepted($"/api/workflows/{run.Id}", run);
            }
        });
        return api;
    }
}

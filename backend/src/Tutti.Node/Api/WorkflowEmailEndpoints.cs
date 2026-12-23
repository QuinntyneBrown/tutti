using System.Text.Json;
using Tutti.Node.Workflows;

namespace Tutti.Node.Api;

internal static class WorkflowEmailEndpoints
{
    private static readonly JsonSerializerOptions AccountJson = new(WorkflowDefinition.Json)
    {
        AllowDuplicateProperties = false,
        PropertyNameCaseInsensitive = false,
    };

    internal static void MapWorkflowEmail(this RouteGroupBuilder routes)
    {
        var settings = routes.MapGroup("/email");
        settings.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            try { return await next(context); }
            catch (WorkflowException) { throw; }
            catch (Exception) when (!context.HttpContext.RequestAborted.IsCancellationRequested)
            {
                // Credential store errors may contain sensitive command output.
                return Results.Problem(statusCode: 503, title: "Unlock this computer’s credential store and try again.");
            }
        });
        settings.MapGet("", async (WorkflowEmailSettings store, CancellationToken ct) =>
        {
            var account = await store.ReadAsync(ct);
            return account is null ? Results.Ok(new { configured = false })
                : Results.Ok(new { configured = true, account.Email, account.Host, account.Port, account.Username });
        });
        settings.MapPut("", async (HttpContext context, WorkflowEmailSettings store, CancellationToken ct) =>
        {
            var (document, error) = await JsonBody.ReadAsync(context, 8192);
            if (error is not null) return error;
            using (document)
            {
                WorkflowEmailAccount? account;
                try { account = document!.Deserialize<WorkflowEmailAccount>(AccountJson); }
                catch (JsonException) { account = null; }
                if (account is null) return Results.Problem(statusCode: 400, title: "Check the email settings.");
                await store.SaveAsync(account, ct);
                return Results.NoContent();
            }
        });
        settings.MapDelete("", async (WorkflowEmailSettings store, CancellationToken ct) =>
        {
            await store.SaveAsync(null, ct);
            return Results.NoContent();
        });
    }
}

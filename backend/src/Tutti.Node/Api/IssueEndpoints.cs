using System.Text.Json;
using Tutti.Node.Observability;
using Tutti.Node.Security;

namespace Tutti.Node.Api;

public static class IssueEndpoints
{
    public static void MapIssueEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/issues").RequireOwner();
        group.AddEndpointFilter(async (context, next) =>
        {
            try { return await next(context); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return Results.Problem(statusCode: 503, title: "Issue storage is unavailable");
            }
        });
        group.MapGet("", (IssueStore store) => store.List().Select(Location));
        group.MapGet("/status", (IssueStore store) => Results.Ok(store.PendingStatus()));
        group.MapGet("/{name}", (string name, IssueStore store) =>
            store.Read(name) is { } text ? Results.Text(text) : Results.NotFound());
        group.MapPost("", async (HttpContext context, IssueStore store) =>
        {
            var (document, error) = await JsonBody.ReadAsync(context, 32 * 1024);
            if (error != null) return error;
            using (document)
            {
                var root = document!.RootElement;
                string? Field(string key) => root.ValueKind == JsonValueKind.Object &&
                    root.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String
                    ? value.GetString()?.Trim() : null;
                var title = Field("title");
                var description = Field("description");
                if (title is not { Length: >= 1 and <= 160 } || title.Any(char.IsControl) ||
                    description is not { Length: >= 1 and <= 4096 })
                    return Results.BadRequest("Provide a one-line title (1–160 characters) and description (1–4096).");
                var url = Location(store.Create(title, description));
                return Results.Created(url, new { url });
            }
        });
    }

    private static string Location(string name) => $"/api/issues/{name}";
}

using System.Text.Json;
using System.Text.Json.Nodes;
using Tutti.Node.Tools;

namespace Tutti.Node.Api;

/// <summary>
/// Where a running agent finds the tool servers of its job (L2-290), as a Model Context Protocol server over HTTP. The
/// token is only for this attempt. Not under /api, so the home network never reaches it (L2-076).
/// </summary>
public static class JobToolEndpoints
{
    private const long MaxBody = 32 * 1024 * 1024;

    public static void MapJobTools(this IEndpointRouteBuilder app) =>
        app.Map(AgentTools.Path + "/{server}", async (HttpContext context, string server, ToolSessions sessions) =>
        {
            const string scheme = "Bearer ";
            var token = context.Request.Headers.Authorization.ToString();
            if (!token.StartsWith(scheme, StringComparison.OrdinalIgnoreCase) || sessions.Find(token[scheme.Length..].Trim()) is not { } session) return Results.Unauthorized();
            if (!session.Servers.TryGetValue(server, out var connection)) return Results.NotFound();
            // Nothing is sent on Tutti's own account, so there is no stream to listen to.
            if (!HttpMethods.IsPost(context.Request.Method)) return Results.StatusCode(StatusCodes.Status405MethodNotAllowed);
            if (context.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } size) size.MaxRequestBodySize = MaxBody;
            JsonObject? message;
            try { message = await JsonNode.ParseAsync(context.Request.Body, cancellationToken: context.RequestAborted) as JsonObject; }
            catch (JsonException) { message = null; }
            if (message is null) return Results.BadRequest();
            try
            {
                return await session.AnswerAsync(connection, message, context.RequestAborted) is { } answer
                    ? Results.Text(answer.ToJsonString(), "application/json") : Results.StatusCode(StatusCodes.Status202Accepted);
            }
            catch (OperationCanceledException) { return Results.StatusCode(StatusCodes.Status503ServiceUnavailable); } // the attempt ended
            catch (InvalidOperationException) { return Results.BadRequest(); } // a field isn't what it should be
        });
}

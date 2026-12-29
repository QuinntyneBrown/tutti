using Microsoft.AspNetCore.Http.Features;
using Tutti.Node.Jobs;
using Tutti.Node.Security;

namespace Tutti.Node.Api;

internal static class LibraryEndpoints
{
    internal sealed record Edit(string Name, string Description);

    public static void MapArtifactLibrary(this RouteGroupBuilder api)
    {
        var routes = api.MapGroup("/artifacts").RequireOwner();
        routes.MapGet("", Search);
        routes.MapPost("", (HttpContext http, ArtifactLibrary library, string name) => Upload(http, library, name, null));
        routes.MapGet("/{id:guid}", (Guid id, ArtifactLibrary library) =>
            library.Find(id) is { } file ? Results.Ok(file) : Results.NotFound());
        routes.MapPut("/{id:guid}/content", (Guid id, HttpContext http, ArtifactLibrary library) =>
            library.Find(id) is { } file ? Upload(http, library, file.Name, file) : Task.FromResult(Results.NotFound()));
        routes.MapGet("/{id:guid}/content", Download);
        routes.MapPatch("/{id:guid}", (Guid id, Edit edit, ArtifactLibrary library) =>
        {
            if (library.Find(id) is not { } file) return Results.NotFound();
            if (edit.Name is null || edit.Description is null || !library.Valid(edit.Name, edit.Description)) return Results.BadRequest();
            var changed = file with { Name = edit.Name, Description = edit.Description, Updated = DateTimeOffset.UtcNow };
            library.Save(changed);
            return Results.Ok(changed);
        });
        routes.MapDelete("/{id:guid}", (Guid id, ArtifactLibrary library) =>
        {
            if (library.Find(id) is not { } file) return Results.NotFound();
            library.Save(file with { Deleted = true, Updated = DateTimeOffset.UtcNow });
            return Results.NoContent();
        });
    }

    private static IResult Search(ArtifactLibrary library, string? q, string? type, Guid? node, long? min, long? max,
        DateTimeOffset? since, DateTimeOffset? until, bool? available, int? skip, int? take, string? sort)
    {
        var files = library.Searchable().GroupBy(x => x.File.Id)
            .Select(g => g.OrderByDescending(x => x.File.Deleted).ThenByDescending(x => x.File.Updated).ThenByDescending(x => x.File.Version).First())
            .Where(x => !x.File.Deleted)
            .Select(x => new { file = x.File, x.Titles, available = File.Exists(library.Location(x.File.Version)) })
            .Where(x => (available == null || x.available == available) && (node == null || x.file.Node == node)
                && (min == null || x.file.Size >= min) && (max == null || x.file.Size <= max)
                && (since == null || x.file.Created >= since) && (until == null || x.file.Created <= until)
                && (string.IsNullOrEmpty(type) || x.file.Name.EndsWith("." + type, StringComparison.OrdinalIgnoreCase)
                    || x.file.ContentType.StartsWith(type, StringComparison.OrdinalIgnoreCase))
                && $"{x.file.Name} {x.file.Description} {x.file.JobId} {x.file.WorkflowId} {x.file.Id} {x.Titles}".Contains(q ?? "", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        var ordered = sort switch
        {
            "name" => files.OrderBy(x => x.file.Name, StringComparer.OrdinalIgnoreCase),
            "size" => files.OrderByDescending(x => x.file.Size),
            _ => files.OrderByDescending(x => x.file.Updated)
        };
        return Results.Ok(new { total = files.Length, items = ordered.ThenBy(x => x.file.Id).Skip(Math.Max(0, skip ?? 0)).Take(Math.Clamp(take ?? 50, 1, 200)).Select(x => new { x.file, x.available }) });
    }

    private static async Task<IResult> Upload(HttpContext http, ArtifactLibrary library, string name, LibraryFile? previous)
    {
        if (!library.Valid(name, "")) return Results.BadRequest();
        if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } feature) feature.MaxRequestBodySize = library.Limit;
        if (http.Request.ContentLength > library.Limit) return Results.StatusCode(413);
        try
        {
            var file = await library.Upload(http.Request.Body, name, http.Request.ContentType ?? "application/octet-stream", previous, http.RequestAborted);
            return Results.Created($"/api/artifacts/{file.Id}", file);
        }
        catch (BadHttpRequestException ex) { return Results.StatusCode(ex.StatusCode); }
        catch (InvalidDataException ex) { return Results.Problem(statusCode: 400, title: ex.Message); }
        catch (IOException) { return Results.Problem(statusCode: 507, title: "Unable to store this file."); }
    }

    internal static async Task<IResult> SharedDownload(Guid id, Guid? version, ArtifactLibrary library, ArtifactTransfers transfers, HttpContext http)
    {
        http.Response.Headers.CacheControl = "no-store";
        if (library.Find(id, version) is not { } file) return Results.NotFound();
        try
        {
            if (!await transfers.EnsureCopyAsync(file, http.RequestAborted))
                return Results.Problem(statusCode: 503, title: "File unavailable", detail: "Reconnect the computer that has this file and retry.");
        }
        catch (IOException) { return Results.Problem(statusCode: 503, title: "Unable to retrieve the file."); }
        return Download(id, file.Version, library, http);
    }

    internal static IResult Download(Guid id, Guid? version, ArtifactLibrary library, HttpContext http)
    {
        http.Response.Headers.CacheControl = "no-store";
        if (library.Find(id, version) is not { } file) return Results.NotFound();
        var path = library.Location(file.Version);
        if (!File.Exists(path)) return Results.StatusCode(503);
        return Results.File(path, "application/octet-stream", file.Name, enableRangeProcessing: true);
    }
}

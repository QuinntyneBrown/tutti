using System.Text.Json;
using Tutti.Node.Presence;
using Tutti.Node.Seams;
using Tutti.Node.Security;
using Tutti.Node.Settings;

namespace Tutti.Node.Api;

/// <summary>What jobs on this computer may use (L2-288). Owner routes: only they show a path.</summary>
public static class JobAccessEndpoints
{
    public const string Scope = "job-access";

    private sealed record FolderBody(string? Path, string? Access, string? Name = null);

    public static RouteGroupBuilder MapJobAccessEndpoints(this RouteGroupBuilder api)
    {
        var access = api.MapGroup("/node/access").RequireOwner();
        access.MapGet("", (JobFolders folders) => Results.Ok(new { folders = folders.All.Select(Body) }));

        // The body's name renames the folder.
        access.MapPut("/folders/{name}", async (HttpContext context, string name, JobFolders folders, IRealtimeNotifier notifier) =>
        {
            var (document, error) = await JsonBody.ReadAsync(context);
            if (error is not null) return error;
            using (document)
            {
                FolderBody? body;
                try { body = document!.RootElement.Deserialize<FolderBody>(JsonSerializerOptions.Web); }
                catch (JsonException) { body = null; }
                if (body?.Access is not ("read" or "write")) return Invalid("access", "Choose read or write.");
                var called = (body.Name ?? name).Trim();
                if (!JobAccess.IsName(called)) return Invalid("name", JobAccess.NameRule);
                try
                {
                    var saved = await Task.Run(() => folders.Save(called, body.Path ?? "", body.Access == "write", replaces: body.Name is null ? null : name));
                    notifier.Publish([Scope]);
                    return Results.Ok(Body(saved));
                }
                catch (JobFolderException ex) { return Invalid("path", ex.Message); }
            }
        });
        access.MapDelete("/folders/{name}", (string name, JobFolders folders, IRealtimeNotifier notifier) =>
        {
            if (!folders.Remove(name)) return Results.NotFound();
            notifier.Publish([Scope]);
            return Results.NoContent();
        });

        // What a step can ask for: the names that this computer and those online offer. No paths.
        api.MapGroup("/workflows/access").RequireOwner().MapGet("", (JobFolders folders, PeerTable peers, NodeSettingsStore settings) =>
        {
            var online = peers.Snapshot().Where(p => p.Status == PeerStatus.Online).ToArray();
            object[] Names(string prefix, IEnumerable<string> own) => [.. own.Select(n => (Name: n, Computer: settings.Current.Name))
                .Concat(online.SelectMany(p => p.Capabilities.Where(c => c.StartsWith(prefix, StringComparison.Ordinal)).Select(c => (Name: c[prefix.Length..], Computer: p.Name))))
                .GroupBy(n => JobAccess.Key(n.Name)).OrderBy(g => g.Key, StringComparer.Ordinal)
                .Select(g => new { name = g.First().Name, computers = g.Select(n => n.Computer).ToArray() })];
            return Results.Ok(new { folders = Names(JobAccess.Folder, folders.All.Select(f => f.Name)) });
        });
        return api;
    }

    private static object Body(JobFolder folder) => new { name = folder.Name, path = folder.Path, access = folder.Write ? "write" : "read" };

    private static IResult Invalid(string field, string message) => Results.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });
}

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

    private sealed record SignInBody(Dictionary<string, string?>? Values, string[]? Workflows, string? Name = null);

    private sealed record FolderBody(string? Path, string? Access, string? Name = null);

    public static RouteGroupBuilder MapJobAccessEndpoints(this RouteGroupBuilder api)
    {
        var access = api.MapGroup("/node/access").RequireOwner();
        access.MapGet("", (JobFolders folders, SignIns signIns) => Results.Ok(new
        {
            folders = folders.All.Select(Body),
            signIns = signIns.All.Select(s => Body(s, signIns)),
            workflows = signIns.Options(signIns.All.SelectMany(s => s.Workflows)),
        }));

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

        // L2-289: values go in and never come out.
        access.MapPut("/sign-ins/{name}", async (HttpContext context, string name, SignIns signIns, IRealtimeNotifier notifier, CancellationToken ct) =>
        {
            var (document, error) = await JsonBody.ReadAsync(context);
            if (error is not null) return error;
            using (document)
            {
                SignInBody? body;
                try { body = document!.RootElement.Deserialize<SignInBody>(JsonSerializerOptions.Web); }
                catch (JsonException) { body = null; }
                if (body?.Values is null) return Invalid("values", "Enter the values.");
                try
                {
                    var saved = await signIns.SaveAsync((body.Name ?? name).Trim(), body.Name is null ? null : name, body.Values, body.Workflows ?? [], ct);
                    notifier.Publish([Scope]);
                    return Results.Ok(Body(saved, signIns));
                }
                catch (SignInException ex) { return Invalid(ex.Field, ex.Message); }
                catch (SecretStoreException) { return Results.Problem(statusCode: 503, title: "This computer's credential store can't be used now."); }
            }
        });
        access.MapDelete("/sign-ins/{name}", async (string name, SignIns signIns, IRealtimeNotifier notifier, CancellationToken ct) =>
        {
            try { if (!await signIns.RemoveAsync(name, ct)) return Results.NotFound(); }
            catch (SecretStoreException) { return Results.Problem(statusCode: 503, title: "This computer's credential store can't be used now."); }
            notifier.Publish([Scope]);
            return Results.NoContent();
        });

        // What a step can ask for: the names that this computer and those online offer. No paths.
        api.MapGroup("/workflows/access").RequireOwner().MapGet("", (JobFolders folders, SignIns signIns, PeerTable peers, NodeSettingsStore settings, Guid? workflow) =>
        {
            var online = peers.Snapshot().Where(p => p.Status == PeerStatus.Online).ToArray();
            object[] Names(string prefix, IEnumerable<string> own) => [.. own.Select(n => (Name: n, Computer: settings.Current.Name))
                .Concat(online.SelectMany(p => p.Capabilities.Where(c => c.StartsWith(prefix, StringComparison.Ordinal) && !c.AsSpan(prefix.Length).Contains(':')).Select(c => (Name: c[prefix.Length..], Computer: p.Name))))
                .GroupBy(n => JobAccess.Key(n.Name)).OrderBy(g => g.Key, StringComparer.Ordinal)
                .Select(g => new { name = g.First().Name, computers = g.Select(n => n.Computer).ToArray() })];
            // The sign-ins that some computer lets this workflow use.
            var mark = workflow is { } id ? ":" + JobAccess.WorkflowKey(id) : null;
            var allowed = mark is null ? [] : signIns.Capabilities.Concat(online.SelectMany(p => p.Capabilities))
                .Where(c => c.StartsWith(JobAccess.SignIn, StringComparison.Ordinal) && c.EndsWith(mark, StringComparison.Ordinal))
                .Select(c => c[JobAccess.SignIn.Length..^mark.Length]).Distinct().ToArray();
            return Results.Ok(new
            {
                folders = Names(JobAccess.Folder, folders.All.Select(f => f.Name)),
                signIns = Names(JobAccess.SignIn, signIns.All.Select(s => s.Name)),
                allowed,
            });
        });
        return api;
    }

    private static object Body(JobFolder folder) => new { name = folder.Name, path = folder.Path, access = folder.Write ? "write" : "read" };

    private static object Body(SignIn signIn, SignIns signIns) =>
        new { name = signIn.Name, variables = signIn.Variables, workflows = signIn.Workflows, uses = signIns.Uses(signIn) };

    private static IResult Invalid(string field, string message) => Results.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });
}

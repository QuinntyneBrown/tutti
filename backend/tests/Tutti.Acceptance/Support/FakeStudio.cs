using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Tutti.Acceptance.Support;

/// <summary>The studio app that the shared workflows run (L2-291), in memory, with the routes, versions and refusals of the real one.</summary>
public sealed partial class FakeStudio
{
    public sealed record Request(string Method, string Path);

    private static readonly string[] Lists = ["studios", "photographers", "equipment", "vendors", "print-options", "promotions", "sessions", "public-galleries", "clients", "inquiries", "print-requests"];
    private readonly Dictionary<string, List<JsonObject>> _lists = Lists.ToDictionary(l => "/api/admin/" + l, _ => new List<JsonObject>());
    private readonly Dictionary<string, JsonObject> _single = [];
    private readonly List<JsonObject> _photos = [];
    private readonly List<JsonObject> _uploads = [];
    private readonly Lock _lock = new();

    /// <summary>Every request that changed something, in order. A refused one is not here.</summary>
    public List<Request> Changes { get; } = [];

    /// <summary>The next change whose path has this text is refused once.</summary>
    public string? RefuseOnce { get; set; }

    [GeneratedRegex(@"^(/api/admin/[a-z-]+)/([0-9a-f-]{36})$")] private static partial Regex Item { get; }

    public IReadOnlyList<JsonObject> List(string name) => name == "photos" ? _photos : name == "articles" ? Articles : _lists["/api/admin/" + name];
    private List<JsonObject> Articles { get; } = [];
    public JsonObject Single(string name) => _single["/api/admin/" + name];

    public JsonObject Add(string list, JsonObject record)
    {
        record["id"] = Guid.NewGuid().ToString();
        record["version"] = 1;
        (list == "photos" ? _photos : _lists["/api/admin/" + list]).Add(record);
        return record;
    }

    public JsonNode Send(string method, string path, JsonNode? body = null)
    {
        lock (_lock)
        {
            if (method != "GET" && RefuseOnce is { } text && path.Contains(text, StringComparison.Ordinal))
            {
                RefuseOnce = null;
                throw new InvalidOperationException($"503 at {method} {path}");
            }
            var answer = Answer(method, path, body as JsonObject ?? []);
            if (method != "GET") Changes.Add(new(method, path));
            return answer.DeepClone();
        }
    }

    private JsonNode Answer(string method, string path, JsonObject body)
    {
        string[] parts = path.Trim('/').Split('/');
        if (path == "/api/auth/session") return new JsonObject { ["authenticated"] = true };
        if (path == "/api/auth/recovery") return new JsonObject();
        if (path == "/api/admin/invitations")
        {
            var email = body["email"]!.GetValue<string>();
            if (!_lists["/api/admin/clients"].Any(c => c["email"]!.GetValue<string>() == email)) Add("clients", new() { ["email"] = email });
            return new JsonObject { ["status"] = "Queued" };
        }
        if (path is "/api/admin/studio-details" or "/api/admin/rates" or "/api/admin/discounts" || path.StartsWith("/api/admin/content/", StringComparison.Ordinal) || path.EndsWith("/schedule", StringComparison.Ordinal))
        {
            if (!_single.TryGetValue(path, out var one)) _single[path] = one = new() { ["version"] = 0 };
            if (method == "GET") return one;
            if (path.StartsWith("/api/admin/content/", StringComparison.Ordinal))
            {
                one["pageKey"] = parts[^1];
                if (body["publish"]!.GetValue<bool>()) one["publishedHeading"] = body["heading"]!.DeepClone();
            }
            return Save(one, body);
        }
        if (path == "/api/admin/content") return new JsonArray([.. _single.Where(s => s.Key.StartsWith("/api/admin/content/", StringComparison.Ordinal)).Select(s => s.Value.DeepClone())]);
        if (path.StartsWith("/blog/api/articles", StringComparison.Ordinal))
        {
            if (parts.Length == 3 && method == "GET") return new JsonObject { ["items"] = new JsonArray([.. Articles.Select(a => a.DeepClone())]) };
            if (parts.Length == 3)
            {
                var made = (JsonObject)body.DeepClone();
                (made["articleId"], made["published"], made["version"]) = (Guid.NewGuid().ToString(), false, 1);
                Articles.Add(made);
                return made;
            }
            var article = Articles.Single(a => a["articleId"]!.GetValue<string>() == parts[3]);
            if (method == "PATCH") article["published"] = body["published"]!.GetValue<bool>();
            return article;
        }
        if (path.StartsWith("/api/admin/uploads/", StringComparison.Ordinal))
        {
            var photo = _uploads.Single(p => p["id"]!.GetValue<string>() == parts[5]);
            photo["state"] = "Ready";
            _photos.Add(photo);
            return new JsonObject { ["state"] = "Processing" };
        }
        if (path.StartsWith("/api/admin/analysis/", StringComparison.Ordinal)) return new JsonObject { ["photos"] = new JsonArray() };
        if (path.StartsWith("/api/admin/photos/", StringComparison.Ordinal)) return new JsonObject();
        if (_lists.TryGetValue(path, out var list))
        {
            if (method == "GET") return new JsonArray([.. list.Select(r => r.DeepClone())]);
            var made = (JsonObject)body.DeepClone();
            if (path.EndsWith("/sessions", StringComparison.Ordinal)) (made["clientIds"], made["state"]) = (new JsonArray(), "Active");
            return Add(parts[^1], made);
        }
        if (Item.Match(path) is { Success: true } item)
        {
            var record = _lists[item.Groups[1].Value].Single(r => r["id"]!.GetValue<string>() == item.Groups[2].Value);
            return method == "GET" ? record : Save(record, body);
        }
        // Below one record: /api/admin/<list>/<id>/<what>
        var owner = _lists["/api/admin/" + parts[2]].Single(r => r["id"]!.GetValue<string>() == parts[3]);
        switch (parts[4])
        {
            case "review": return Save(owner, new() { ["state"] = "Reviewed", ["expectedVersion"] = body["expectedVersion"]?.DeepClone() });
            case "clients": return Save(owner, body);
            case "photos": return new JsonObject { ["photos"] = new JsonArray([.. _photos.Where(p => p["sessionId"]!.GetValue<string>() == parts[3]).Select(p => p.DeepClone())]) };
            case "analysis": return new JsonObject { ["id"] = Guid.NewGuid().ToString() };
            case "retention" when method == "GET":
                return new JsonObject { ["state"] = owner["state"]?.DeepClone(), ["version"] = owner["version"]!.DeepClone(), ["impactRevision"] = "r" + owner["version"], ["expiresAt"] = owner["expiresAt"]?.DeepClone() };
            case "retention": return Save(owner, body);
            case "photo-deletion":
                if (body["confirm"]?.GetValue<bool>() != true || body["impactRevision"]?.GetValue<string>() != "r" + owner["version"]) throw new InvalidOperationException("409 References changed.");
                foreach (var photo in _photos.Where(p => p["sessionId"]!.GetValue<string>() == parts[3])) photo["state"] = "Deleted";
                return Save(owner, new() { ["state"] = "Deleted", ["expectedVersion"] = owner["version"]!.DeepClone() });
            case "uploads":
                var files = body["files"]!.AsArray().Select(f =>
                {
                    var photo = new JsonObject { ["id"] = Guid.NewGuid().ToString(), ["name"] = f!["name"]!.DeepClone(), ["sessionId"] = parts[3], ["state"] = "Uploading" };
                    _uploads.Add(photo);
                    return (JsonNode)new JsonObject { ["name"] = f["name"]!.DeepClone(), ["photoId"] = photo["id"]!.DeepClone() };
                });
                return new JsonObject { ["id"] = Guid.NewGuid().ToString(), ["files"] = new JsonArray([.. files]) };
            default: throw new InvalidOperationException($"404 {method} {path}");
        }
    }

    private static JsonObject Save(JsonObject record, JsonObject change)
    {
        if (change["expectedVersion"]?.GetValue<int>() != record["version"]!.GetValue<int>()) throw new InvalidOperationException("409 Someone else changed this record.");
        foreach (var (name, value) in change) if (name is not ("expectedVersion" or "id" or "version")) record[name] = value?.DeepClone();
        record["version"] = record["version"]!.GetValue<int>() + 1;
        return record;
    }
}

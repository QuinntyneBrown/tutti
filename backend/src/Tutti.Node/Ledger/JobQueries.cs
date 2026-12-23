using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Tutti.Node.Jobs;
using Tutti.Node.Storage;

namespace Tutti.Node.Ledger;

/// <summary>Filters for listing jobs (L2-036). <see cref="Status"/> is a status name, <c>done</c> or <c>active</c>.</summary>
/// <param name="Client">Only the jobs this client sent (L2-062): set for a client's request, never from the query string.</param>
public sealed record JobQuery(string? Status = null, JobKind? Kind = null, Guid? Node = null, string? Text = null, int Limit = 50, string? Cursor = null, Guid? Client = null);

/// <summary>A card on the board: the fields a list needs, without the prompt. <see cref="Repository"/> gives the row its <c>repo@ref</c>.</summary>
public sealed record JobSummary(
    Guid JobId, JobKind Kind, string Title, JobPriority Priority, [property: System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<JobStatus>))] JobStatus Status,
    Guid? Node, int AttemptCount, int MaxAttempts, bool CancelRequested, string? Reason,
    DateTimeOffset CreatedAt, DateTimeOffset? StartedAt, DateTimeOffset? CompletedAt, IReadOnlyList<Guid> DependsOn,
    IReadOnlyList<string>? MissingCapabilities = null, JobRepository? Repository = null, Jobs.JobClient? Client = null,
    bool? OutputMismatched = null, Jobs.JobClient? CancelledBy = null, int? Received = null, Scheduling.JobWaiting? Waiting = null,
    string? CallbackState = null, bool? LocalOnly = null)
{
    /// <summary>
    /// The row for <paramref name="s"/>; <see cref="Client"/> is the client that sent it, for the Jobs page (L2-063 AC1);
    /// <see cref="CallbackState"/> is its callback's state, for "callback retrying" and "callback failed" (L2-074).
    /// </summary>
    public static JobSummary From(JobState s) => new(
        s.JobId, s.Draft.Kind, s.Draft.Title, s.Draft.Priority, s.Status, s.Node, s.AttemptCount, s.Draft.MaxAttempts,
        s.CancelRequested, s.Reason, s.CreatedAt, s.StartedAt, s.CompletedAt, s.Draft.DependsOn, Repository: s.Draft.Repository,
        Client: s.Client, OutputMismatched: s.Result?.OutputErrors is { Count: > 0 } ? true : null, CancelledBy: s.CancelledBy, Received: s.ReceivedAt is { Count: > 1 } r ? r.Count : null,
        CallbackState: s.Callback?.State, LocalOnly: s.Draft.LocalOnly ? true : null);
}

public sealed record JobPage(IReadOnlyList<JobSummary> Items, int Total, string? NextCursor);

/// <summary>Reads the jobs read model with keyset (cursor) paging, newest first (L2-036 AC3).</summary>
public sealed class JobQueries(NodeDatabase database)
{
    public const int MaxLimit = 200;

    public static readonly IReadOnlyDictionary<string, JobStatus[]> StatusGroups = new Dictionary<string, JobStatus[]>(StringComparer.OrdinalIgnoreCase)
    {
        ["done"] = [JobStatus.Succeeded, JobStatus.Failed, JobStatus.Cancelled],
        ["active"] = [JobStatus.Blocked, JobStatus.Queued, JobStatus.Running],
        ["blocked"] = [JobStatus.Blocked],
        ["queued"] = [JobStatus.Queued],
        ["running"] = [JobStatus.Running],
        ["succeeded"] = [JobStatus.Succeeded],
        ["failed"] = [JobStatus.Failed],
        ["cancelled"] = [JobStatus.Cancelled],
    };

    public JobPage List(JobQuery query)
    {
        var statuses = query.Status is null ? null : StatusGroups[query.Status];
        // Done jobs sort by when they ended (updated_hlc); everything else by when it was created.
        var key = statuses is not null && statuses.All(s => s.IsTerminal()) ? "updated_hlc" : "created_hlc";
        var where = new List<string>();
        var args = new List<(string, object?)>();
        if (statuses is not null)
        {
            where.Add($"status IN ({string.Join(", ", statuses.Select((_, i) => $"$s{i}"))})");
            args.AddRange(statuses.Select((s, i) => ($"$s{i}", (object?)s.ToString())));
        }
        if (query.Kind is { } kind) { where.Add("kind = $kind"); args.Add(("$kind", kind.ToString())); }
        if (query.Node is { } node) { where.Add("node_id = $node"); args.Add(("$node", node.ToString())); }
        if (query.Client is { } client) { where.Add("client_id = $client"); args.Add(("$client", client.ToString())); }
        if (!string.IsNullOrWhiteSpace(query.Text))
        {
            where.Add(@"title LIKE $q ESCAPE '\'");
            args.Add(("$q", "%" + query.Text.Trim().Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_") + "%"));
        }

        using var connection = database.Open();
        var filter = where.Count == 0 ? "" : "WHERE " + string.Join(" AND ", where);
        int total;
        using (var count = LedgerStore.Command(connection, null, $"SELECT COUNT(*) FROM jobs {filter};", [.. args]))
            total = Convert.ToInt32(count.ExecuteScalar());

        if (query.Cursor is not null && DecodeCursor(query.Cursor) is var (k, id))
        {
            where.Add($"({key} < $ck OR ({key} = $ck AND job_id < $cid))");
            args.Add(("$ck", k));
            args.Add(("$cid", id));
            filter = "WHERE " + string.Join(" AND ", where);
        }

        var limit = Math.Clamp(query.Limit, 1, MaxLimit);
        var items = new List<(JobState State, long Key)>();
        using (var select = LedgerStore.Command(connection, null,
                   $"SELECT state, {key} FROM jobs {filter} ORDER BY {key} DESC, job_id DESC LIMIT {limit + 1};", [.. args]))
        using (var reader = select.ExecuteReader())
            while (reader.Read())
                items.Add((JsonSerializer.Deserialize<JobState>(reader.GetString(0), LedgerJson.Options)!, reader.GetInt64(1)));

        string? next = null;
        if (items.Count > limit)
        {
            items.RemoveAt(limit);
            var last = items[^1];
            next = EncodeCursor(last.Key, last.State.JobId.ToString());
        }
        return new JobPage(items.Select(i => JobSummary.From(i.State)).ToList(), total, next);
    }

    public static bool IsValidCursor(string cursor) => DecodeCursor(cursor) is not null;

    private static string EncodeCursor(long key, string jobId) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes($"{key}:{jobId}"));

    private static (long, string)? DecodeCursor(string cursor)
    {
        try
        {
            var parts = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(cursor)).Split(':', 2);
            return parts.Length == 2 && long.TryParse(parts[0], out var k) && Guid.TryParse(parts[1], out var id) ? (k, id.ToString()) : null;
        }
        catch (FormatException) { return null; }
    }
}

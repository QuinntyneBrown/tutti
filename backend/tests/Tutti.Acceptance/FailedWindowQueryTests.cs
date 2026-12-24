// Traces to: L2-264, L2-262
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Storage;
using Tutti.Testing;

namespace Tutti.Acceptance;

/// <summary>The server side of Failed within and the computer groups on /jobs (L2-264).</summary>
public class FailedWindowQueryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Peer = Guid.Parse("22222222-2222-4222-8222-222222222222");
    private long _sequence;

    private static TestNode NewNode()
    {
        var time = new FakeTimeProvider(Now);
        return new TestNode().OnNetwork(new SimulatedNetwork(time, seed: 1), time, "node");
    }

    private Guid Fail(TestNode node, double minutesAgo, Guid? on, bool localOnly = false)
    {
        var store = node.Services.GetRequiredService<LedgerStore>();
        var self = node.Services.GetRequiredService<CurrentNode>().Identity!.NodeId;
        var id = Guid.NewGuid();
        long At(double ago) => HybridTimestamp.Pack(Now.AddMinutes(-ago).ToUnixTimeMilliseconds(), 0);
        store.Append(new JobCreated
        {
            JobId = id, Origin = self, Sequence = 1000 + ++_sequence, Timestamp = At(minutesAgo + 600),
            Draft = new JobDraft { Kind = JobKind.Test, Title = $"Failed {minutesAgo} min ago", Prompt = "p", LocalOnly = localOnly },
        });
        if (on is { } claimed)
            store.Append(new JobClaimed { JobId = id, Origin = claimed, Sequence = 1000 + ++_sequence, Timestamp = At(minutesAgo + 1), Node = claimed });
        store.Append(new JobCompleted
        {
            JobId = id, Origin = on ?? self, Sequence = 1000 + ++_sequence, Timestamp = At(minutesAgo), Node = on ?? self,
            Outcome = JobOutcome.Failed, Summary = "boom", ExitCode = 1,
        });
        return id;
    }

    private static async Task<(int Total, Guid[] Ids, string? Cursor)> Get(HttpClient client, string query)
    {
        var response = await client.GetAsync("/api/jobs?" + query);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.Content.ReadFromJsonAsync<JsonElement>();
        return (page.GetProperty("total").GetInt32(),
            page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("jobId").GetGuid()).ToArray(),
            page.TryGetProperty("nextCursor", out var c) ? c.GetString() : null);
    }

    // AC1, AC3: the window counts from when the job failed, though all of these were queued hours earlier.
    [Fact]
    public async Task Within_keeps_only_jobs_that_completed_inside_the_window_and_pages_them()
    {
        await using var node = NewNode();
        var client = node.CreateClient();
        var self = node.Services.GetRequiredService<CurrentNode>().Identity!.NodeId;
        var old = Fail(node, 45, self);
        var twenty = Fail(node, 20, Peer);
        var ten = Fail(node, 10, self);
        var five = Fail(node, 5, Peer);

        Assert.Equal([five, ten], (await Get(client, "status=failed&within=15")).Ids);
        Assert.Equal([five, ten, twenty], (await Get(client, "status=failed&within=30")).Ids);
        Assert.Equal([five, ten, twenty, old], (await Get(client, "status=failed")).Ids);

        var first = await Get(client, "status=failed&within=30&limit=2");
        Assert.Equal(3, first.Total);
        Assert.Equal([twenty], (await Get(client, $"status=failed&within=30&limit=2&cursor={first.Cursor}")).Ids);
    }

    // AC3: a later update to the job, such as a callback attempt, does not bring it back into the window.
    [Fact]
    public async Task A_later_update_does_not_move_a_job_into_the_window()
    {
        await using var node = NewNode();
        var client = node.CreateClient();
        var id = Fail(node, 45, Peer);
        using (var connection = node.Services.GetRequiredService<NodeDatabase>().Open())
        using (var touch = connection.CreateCommand())
        {
            touch.CommandText = "UPDATE jobs SET updated_hlc = $u WHERE job_id = $id;";
            touch.Parameters.AddWithValue("$u", HybridTimestamp.Pack(Now.ToUnixTimeMilliseconds(), 0));
            touch.Parameters.AddWithValue("$id", id.ToString());
            Assert.Equal(1, touch.ExecuteNonQuery());
        }
        Assert.Empty((await Get(client, "status=failed&within=15")).Ids);
    }

    // AC2: other computers leaves out unclaimed jobs; local-only follows the job's own restriction.
    [Fact]
    public async Task Place_selects_other_computers_or_this_computer_only_jobs()
    {
        await using var node = NewNode();
        var client = node.CreateClient();
        var self = node.Services.GetRequiredService<CurrentNode>().Identity!.NodeId;
        var here = Fail(node, 40, self);
        var there = Fail(node, 30, Peer);
        var local = Fail(node, 20, self, localOnly: true);

        Assert.Equal([there], (await Get(client, "status=failed&place=others")).Ids);
        Assert.Equal([local], (await Get(client, "status=failed&place=local-only")).Ids);
        Assert.Equal([local, here], (await Get(client, $"status=failed&node={self}")).Ids);
        Assert.Empty((await Get(client, "status=failed&place=others&within=15")).Ids);
    }

    [Theory]
    [InlineData("within=0", "within")]
    [InlineData("within=525601", "within")]
    [InlineData("place=here", "place")]
    public async Task Values_out_of_range_are_rejected_by_name(string query, string field)
    {
        await using var node = NewNode();
        var response = await node.CreateClient().GetAsync("/api/jobs?" + query);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("errors").TryGetProperty(field, out _));
    }
}

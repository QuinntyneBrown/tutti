// Traces to: L2-033
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Realtime;

namespace Tutti.Acceptance;

public class RealtimeEventsTests
{
    private static async Task<(HttpClient Client, SseReader Events)> ConnectAsync(TestNode node)
    {
        var client = await node.CreateSessionClientAsync();
        var response = await client.GetAsync("/api/events", HttpCompletionOption.ResponseHeadersRead);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/event-stream", response.Content.Headers.ContentType?.MediaType);
        return (client, new SseReader(await response.Content.ReadAsStreamAsync()));
    }

    // L2-033 AC1 (local change; the peer case is re-run in slice 044): ready at once, then
    // data-changed with jobs and job:<id> promptly after the POST.
    [Fact]
    public async Task Local_job_creation_is_announced()
    {
        using var node = new TestNode();
        var (client, events) = await ConnectAsync(node);
        using var _ = events;
        Assert.Equal("ready", (await events.NextAsync()).Name);

        var clock = Stopwatch.StartNew();
        var posted = await client.PostAsJsonAsync("/api/jobs", SubmitJobTests.ValidDraft());
        var jobId = (await posted.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();

        var (name, data) = await events.NextAsync();
        Assert.True(clock.ElapsedMilliseconds < 1000, $"took {clock.ElapsedMilliseconds} ms");
        Assert.Equal("data-changed", name);
        var scopes = JsonDocument.Parse(data).RootElement.GetProperty("scopes").EnumerateArray().Select(s => s.GetString()).ToArray();
        Assert.Contains("jobs", scopes);
        Assert.Contains($"job:{jobId}", scopes);
    }

    // L2-033 AC2: a keep-alive comment every 20 s when nothing changes.
    [Fact]
    public async Task Idle_stream_sends_keepalive_every_20_seconds()
    {
        using var node = new TestNode();
        var (_, events) = await ConnectAsync(node);
        using var __ = events;
        Assert.Equal("ready", (await events.NextAsync()).Name);

        var time = node.Services.GetRequiredService<FakeTimeProvider>();
        var next = events.NextAsync();
        await Task.Delay(100);
        Assert.False(next.IsCompleted);
        time.Advance(TimeSpan.FromSeconds(20));
        Assert.Equal(": keepalive", (await next).Name);
    }

    // L2-033 AC3: a subscriber that reads nothing keeps only the 64 newest events.
    [Fact]
    public async Task Slow_subscriber_keeps_the_64_newest_events()
    {
        using var node = new TestNode();
        var hub = node.Services.GetRequiredService<RealtimeHub>();
        using var subscription = hub.Subscribe();

        for (var i = 0; i < 100; i++) hub.Broadcast([$"job:{i}"]);

        var received = new List<string>();
        while (subscription.Reader.TryRead(out var scopes)) received.AddRange(scopes);
        Assert.Equal(Enumerable.Range(36, 64).Select(i => $"job:{i}"), received);
        Assert.Equal(64, RealtimeHub.BufferSize);
    }

    // L2-033 AC4: no stream without a valid session.
    [Fact]
    public async Task Stream_requires_a_valid_session()
    {
        using var node = new TestNode();
        var anonymous = node.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/events")).StatusCode);

        var forged = node.CreateClient();
        forged.DefaultRequestHeaders.Add("Cookie", $"__Host-Tutti={new string('a', 43)}; __Host-Tutti-CSRF=forged");
        Assert.Equal(HttpStatusCode.Unauthorized, (await forged.GetAsync("/api/events")).StatusCode);
    }

    // L2-033 AC5: events carry scope names only, never job content or node names.
    [Fact]
    public async Task Events_carry_scope_names_only()
    {
        using var node = new TestNode();
        var (client, events) = await ConnectAsync(node);
        using var _ = events;
        await events.NextAsync();

        var draft = SubmitJobTests.ValidDraft();
        await client.PostAsJsonAsync("/api/jobs", draft);
        var (_, data) = await events.NextAsync();

        var root = JsonDocument.Parse(data).RootElement;
        Assert.Equal(["scopes"], root.EnumerateObject().Select(p => p.Name));
        foreach (var scope in root.GetProperty("scopes").EnumerateArray())
            Assert.Matches("^(jobs|peers|node|factory|job:[0-9a-f-]{36})$", scope.GetString());
        Assert.DoesNotContain(draft["title"]!.GetValue<string>(), data);
        Assert.DoesNotContain("node", data.Replace("\"scopes\"", ""));
    }

    // Issue 067: joining, a secret that changed (L2-007 AC3) and a rotation each publish the factory scope.
    [Fact]
    public async Task Factory_changes_are_announced()
    {
        using var node = new TestNode();
        var (_, events) = await ConnectAsync(node);
        using var __ = events;
        Assert.Equal("ready", (await events.NextAsync()).Name);
        var factory = node.Services.GetRequiredService<Tutti.Node.Factory.CurrentFactory>();

        async Task ExpectFactoryScope()
        {
            for (var i = 0; i < 5; i++) // other scopes may come first
            {
                var (name, data) = await events.NextAsync(timeoutMs: 2000);
                if (name == "data-changed"
                    && JsonDocument.Parse(data).RootElement.GetProperty("scopes").EnumerateArray().Any(s => s.GetString() == "factory")) return;
            }
            Assert.Fail("No factory scope was published.");
        }

        var studio = new Tutti.Node.Factory.FactoryMembership(Guid.NewGuid(), "Studio", System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
        factory.Set(studio);
        await ExpectFactoryScope();
        factory.MarkSecretChanged();
        await ExpectFactoryScope();
        factory.Rotate(studio with { FactoryId = Guid.NewGuid() });
        await ExpectFactoryScope();
    }
}

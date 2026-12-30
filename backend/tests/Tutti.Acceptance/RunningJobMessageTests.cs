// Traces to: L2-340
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Testing;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

public sealed class RunningJobMessageTests
{
    // L2-340 AC1, AC5, AC6: owner-only, max 4000 chars, redacted, idempotent by messageId.
    [Fact]
    public async Task Messages_require_owner_redact_secrets_and_are_idempotent()
    {
        await using var node = await StartAsync();
        var clientToken = await node.Client.PostAsJsonAsync("/api/client-tokens", new { name = "CLI" });
        var bearer = (await clientToken.Content.ReadFromJsonAsync<JsonObject>())!["token"]!.GetValue<string>();
        var client = node.Node.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", bearer);

        var jobId = Guid.NewGuid();
        var local = node.Node.Services.GetRequiredService<LocalLedger>();
        local.Record(new JobCreated { JobId = jobId, Draft = new() { Title = "Work", Prompt = "Do work." } });
        local.Record(new JobClaimed { JobId = jobId, Node = local.NodeId });

        var denied = await client.PostAsJsonAsync($"/api/jobs/{jobId}/messages", new { messageId = Guid.NewGuid(), text = "hi" });
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        var tooLong = await node.Client.PostAsJsonAsync($"/api/jobs/{jobId}/messages", new { messageId = Guid.NewGuid(), text = new string('x', 4001) });
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);

        var msgId = Guid.NewGuid();
        var secret = "sk-ant-api03-secretvalue1234567890abcdef";
        var r1 = await node.Client.PostAsJsonAsync($"/api/jobs/{jobId}/messages", new { messageId = msgId, text = $"Use {secret}" });
        r1.EnsureSuccessStatusCode();
        var r2 = await node.Client.PostAsJsonAsync($"/api/jobs/{jobId}/messages", new { messageId = msgId, text = $"Use {secret}" });
        r2.EnsureSuccessStatusCode();

        var job = node.Ledger.GetJob(jobId)!;
        var msg = Assert.Single(job.Messages!);
        Assert.Equal(msgId, msg.MessageId);
        Assert.DoesNotContain(secret, msg.Text);
    }

    // L2-340 AC4: message sent after a job ended is marked too-late and starts nothing.
    [Fact]
    public async Task Message_for_finished_job_is_too_late_and_starts_nothing()
    {
        await using var node = await StartAsync();
        node.Agent.Script = Answers("TUTTI_OK\nDone");
        var jobId = Guid.NewGuid();
        node.Node.Services.GetRequiredService<LocalLedger>().Record(new JobCreated { JobId = jobId, Draft = new() { Title = "Quick", Prompt = "Run." } });
        await node.EventuallyAsync(() => node.Ledger.GetJob(jobId)?.Status == JobStatus.Succeeded);
        var runsBefore = node.Agent.Runs.Count;

        var msgId = Guid.NewGuid();
        var res = await node.Client.PostAsJsonAsync($"/api/jobs/{jobId}/messages", new { messageId = msgId, text = "Wait, do X" });
        res.EnsureSuccessStatusCode();

        var job = node.Ledger.GetJob(jobId)!;
        var msg = Assert.Single(job.Messages!);
        Assert.Equal("too-late", msg.Status);
        Assert.Equal(runsBefore, node.Agent.Runs.Count);
    }

    // L2-340 AC2, AC3, AC5, AC6, AC7: running job stops current turn without using an attempt, delivers message, and completes.
    [Fact]
    public async Task Running_job_receives_message_without_consuming_an_attempt()
    {
        await using var node = await StartAsync();
        var started = new TaskCompletionSource();
        var calls = 0;
        var seenPrompts = new List<string>();
        node.Agent.Script = async (req, ct) =>
        {
            calls++;
            seenPrompts.Add(string.Join(' ', req.Arguments));
            if (calls == 1)
            {
                started.TrySetResult();
                await Task.Delay(TimeSpan.FromSeconds(10), ct);
            }
            File.WriteAllText(req.Environment!["TUTTI_OUTPUT_FILE"]!, "TUTTI_OK\nAdjusted");
            return (["done"], new AgentRunResult(0, false));
        };

        var jobId = Guid.NewGuid();
        node.Node.Services.GetRequiredService<LocalLedger>().Record(new JobCreated { JobId = jobId, Draft = new() { Title = "Steered", Prompt = "Original task.", MaxAttempts = 1 } });
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        var msgId = Guid.NewGuid();
        var res = await node.Client.PostAsJsonAsync($"/api/jobs/{jobId}/messages", new { messageId = msgId, text = "Focus on auth.ts only" });
        res.EnsureSuccessStatusCode();

        await node.EventuallyAsync(() => node.Ledger.GetJob(jobId)?.Status == JobStatus.Succeeded);
        var finished = node.Ledger.GetJob(jobId)!;
        Assert.Equal(2, calls);
        Assert.Equal(0, finished.AttemptCount);
        Assert.Contains("Focus on auth.ts only", seenPrompts[1]);
        var msg = Assert.Single(finished.Messages!);
        Assert.Equal("delivered", msg.Status);
    }
}

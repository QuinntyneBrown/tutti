// Traces to: L2-281
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Testing;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

/// <summary>Emails about a run that finishes or needs its owner (L2-281). No provider is contacted.</summary>
public sealed class WorkflowEventEmailTests
{
    private const string Secret = "The database password is swordfish.";

    private static JsonObject With(JsonObject email, params JsonObject[] cards)
    {
        var definition = Definition(cards);
        definition["unattended"] = new JsonObject { ["email"] = email };
        return definition;
    }

    private static async Task ConfigureAsync(WorkingNode node) => (await node.Client.PutAsJsonAsync("/api/workflows/email", new
    {
        email = "owner@example.org", host = "smtp.example.org", port = 587, username = "owner", password = "app-password",
    })).EnsureSuccessStatusCode();

    private static FakeWorkflowMailer Mail(WorkingNode node) => node.Node.Services.GetRequiredService<FakeWorkflowMailer>();

    private static void FailOn(WorkingNode node, params string[] steps) => node.Agent.Script = (request, ct) =>
        Answers(steps.Any(s => request.Arguments[1].EndsWith(s, StringComparison.Ordinal)) ? "TUTTI_FAILED\n" + Secret : "TUTTI_OK\n" + Secret)(request, ct);

    private static async Task<string[]> NoticesAsync(WorkingNode node, Guid run) =>
        [.. JsonNode.Parse(await node.Client.GetStringAsync($"/api/workflows/{run}/notices"))!.AsArray()
            .Where(n => n!["kind"]!.GetValue<string>() == "email").Select(n => n!["cause"]!.GetValue<string>())];

    private static async Task PassAsync(WorkingNode node, TimeSpan time)
    {
        for (var passed = TimeSpan.Zero; passed < time; passed += TimeSpan.FromSeconds(20))
        {
            node.Time.Advance(TimeSpan.FromSeconds(20));
            await Task.Delay(10);
        }
    }

    // AC1, AC3
    [Fact]
    public async Task A_finished_run_sends_its_counts_and_a_link_and_nothing_an_agent_said()
    {
        await using var node = await StartAsync();
        await ConfigureAsync(node);
        string? html = null;
        Mail(node).Send = async (message, ct) =>
        {
            using var reader = new StreamReader(message.AlternateViews.Single().ContentStream, Encoding.UTF8, leaveOpen: true);
            html = await reader.ReadToEndAsync(ct);
        };
        FailOn(node, "Step 2.");
        var optional = Card(2);
        optional["onFailure"] = "continue";
        var definition = With(new() { ["finished"] = true }, Card(1), optional, Card(3, 2));
        definition["title"] = "Crème <b>& more</b>";
        var run = await node.RunDefinitionAsync(definition);
        await node.UntilAsync(run, "Completed with gaps");
        await node.EventuallyAsync(() => !Mail(node).Attempts.IsEmpty && html is not null);
        var sent = Assert.Single(Mail(node).Attempts);
        Assert.Equal("Workflow finished · 2 jobs succeeded", sent.Subject);
        Assert.Contains("Crème <b>& more</b>\n2 succeeded, 0 failed, 1 skipped. Elapsed: ", sent.Body);
        Assert.Contains($"/workflows/{run}", sent.Body);
        Assert.Contains("Crème &lt;b&gt;&amp; more&lt;/b&gt;", html!.Replace("&#232;", "è"));
        Assert.DoesNotContain("workflow-pause", html);
        foreach (var text in new[] { sent.Subject + sent.Body, html })
        {
            Assert.DoesNotContain("swordfish", text);
            Assert.DoesNotContain("Step 1.", text);
        }
        await PassAsync(node, TimeSpan.FromMinutes(12));
        Assert.Single(Mail(node).Attempts);
        Assert.Empty(await NoticesAsync(node, run));
    }

    // AC2, AC4
    [Fact]
    public async Task Failures_close_together_are_one_message_that_names_step_cause_and_action()
    {
        await using var node = await StartAsync();
        await ConfigureAsync(node);
        FailOn(node, "Step 1.", "Step 2.");
        var pause = new JsonObject { ["id"] = 3, ["title"] = "Look", ["kind"] = "pause", ["prompt"] = "Look.", ["x"] = 60, ["y"] = 44, ["after"] = new JsonArray() };
        var run = await node.RunDefinitionAsync(With(new() { ["failed"] = true }, Card(1), Card(2), pause));
        await node.UntilAsync(run, "Failed");
        await PassAsync(node, TimeSpan.FromMinutes(3));
        Assert.Empty(Mail(node).Attempts);
        await node.EventuallyAsync(() => !Mail(node).Attempts.IsEmpty, TimeSpan.FromSeconds(10));
        await PassAsync(node, TimeSpan.FromMinutes(12));
        var sent = Assert.Single(Mail(node).Attempts);
        Assert.Matches("^Workflow needs you · Job [12] and 1 more$", sent.Subject);
        foreach (var job in new[] { "Job 1", "Job 2" })
            Assert.Contains($"{job}\nThe agent reported that it could not finish.\nFix the cause, then choose Resume run.", sent.Body);
        Assert.DoesNotContain("swordfish", sent.Body);
    }

    // AC2
    [Fact]
    public async Task What_was_settled_in_time_is_not_sent_and_a_later_failure_is()
    {
        await using var node = await StartAsync();
        await ConfigureAsync(node);
        FailOn(node, "Step 1.");
        var pause = new JsonObject { ["id"] = 3, ["title"] = "Look", ["kind"] = "pause", ["prompt"] = "Look.", ["x"] = 60, ["y"] = 44, ["after"] = new JsonArray() };
        var run = await node.RunDefinitionAsync(With(new() { ["failed"] = true }, Card(1), pause));
        await node.UntilAsync(run, "Failed");
        await PassAsync(node, TimeSpan.FromMinutes(1));
        FailOn(node);
        await node.PostAsync($"/api/workflows/{run}/resume");
        await node.UntilAsync(run, "Paused");
        await PassAsync(node, TimeSpan.FromMinutes(12));
        Assert.Empty(Mail(node).Attempts);
    }

    // AC1, AC4: a list that waits for approval
    [Fact]
    public async Task A_task_list_that_waits_for_the_owner_is_announced_once_across_a_restart()
    {
        var data = Directory.CreateTempSubdirectory("tutti-events-").FullName;
        Guid run;
        await using (var node = await StartAsync(data))
        {
            await ConfigureAsync(node);
            node.Agent.Script = Answers("""{"tasks":[{"title":"Secret plan","kind":"review","prompt":"Task A."}]}""");
            var list = Card(1);
            list["generation"] = "review";
            run = await node.RunDefinitionAsync(With(new() { ["review"] = true, ["stalled"] = 30 }, list));
            await node.UntilAsync(run, "Needs review");
            await node.EventuallyAsync(() => !Mail(node).Attempts.IsEmpty, TimeSpan.FromSeconds(10));
            var sent = Assert.Single(Mail(node).Attempts);
            Assert.Equal("Workflow needs you · Job 1", sent.Subject);
            Assert.Contains("Job 1\nIts task list waits for approval.\nRead the tasks, then queue or dismiss them.", sent.Body);
        }
        await using var next = await StartAsync(data);
        await ConfigureAsync(next);
        await PassAsync(next, TimeSpan.FromMinutes(50));
        Assert.Empty(Mail(next).Attempts);
        Assert.Equal("Needs review", (await next.RunDetailAsync(run))["status"]!.GetValue<string>());
    }

    // AC1, AC4
    [Fact]
    public async Task A_run_without_progress_says_what_it_waits_for()
    {
        await using var node = await StartAsync(accepting: false);
        await ConfigureAsync(node);
        var run = await node.RunDefinitionAsync(With(new() { ["stalled"] = 30 }, Card(1)));
        await PassAsync(node, TimeSpan.FromMinutes(28));
        Assert.Empty(Mail(node).Attempts);
        await node.EventuallyAsync(() => !Mail(node).Attempts.IsEmpty, TimeSpan.FromSeconds(20));
        await PassAsync(node, TimeSpan.FromMinutes(60));
        var sent = Assert.Single(Mail(node).Attempts);
        Assert.Equal("Workflow needs you · Job 1", sent.Subject);
        Assert.Contains("No progress for 30 minutes. No computer can take this job.", sent.Body);
        Assert.Equal("Queued", (await node.RunDetailAsync(run))["status"]!.GetValue<string>());
    }

    // AC5
    [Fact]
    public async Task An_email_that_does_not_go_out_is_shown_and_can_be_retried()
    {
        await using var node = await StartAsync();
        var run = await node.RunDefinitionAsync(With(new() { ["finished"] = true }, Card(1)));
        await node.UntilAsync(run, "Succeeded");
        await node.EventuallyAsync(async () => await NoticesAsync(node, run) is ["Missing"]);
        await ConfigureAsync(node);
        Mail(node).Send = (_, _) => throw new InvalidOperationException("app-password refused");
        await node.PostAsync($"/api/workflows/{run}/retry-email");
        await node.EventuallyAsync(async () => await NoticesAsync(node, run) is ["Failed"]);
        Mail(node).Send = (_, _) => Task.CompletedTask;
        await node.PostAsync($"/api/workflows/{run}/retry-email");
        await node.EventuallyAsync(async () => await NoticesAsync(node, run) is []);
        Assert.Equal(2, Mail(node).Attempts.Count);
        Assert.Equal(HttpStatusCode.Conflict, (await node.Client.PostAsync($"/api/workflows/{run}/retry-email", null)).StatusCode);
    }

    // AC1
    [Fact]
    public async Task Nothing_is_sent_unless_chosen_and_the_time_is_checked()
    {
        await using var node = await StartAsync();
        await ConfigureAsync(node);
        FailOn(node, "Step 1.");
        var run = await node.RunAsync(Card(1));
        await node.UntilAsync(run, "Failed");
        await PassAsync(node, TimeSpan.FromMinutes(8));
        Assert.Empty(Mail(node).Attempts);
        foreach (var minutes in new[] { 4, 1441, -1 })
        {
            var refused = await node.Client.PostAsJsonAsync("/api/workflows", new JsonObject
            {
                ["id"] = Guid.NewGuid(), ["definition"] = With(new() { ["stalled"] = minutes }, Card(1)),
            });
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        }
    }
}

// Traces to: L2-257 AC4–7. The owner sets up a local account. No test contacts a mail provider.
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Workflows;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed partial class WorkflowTests
{
    private const string EmailUrl = Url + "/email";
    private const string AppPassword = "app-password-do-not-log";
    private static JsonObject Account() => new()
    {
        ["email"] = "owner@example.org", ["host"] = "smtp.example.org", ["port"] = 587,
        ["username"] = "owner", ["password"] = AppPassword,
    };

    private static JsonObject EmailPause(int id, params int[] after)
    {
        var card = Pause(id, after);
        card["emailWhenPaused"] = true;
        return card;
    }

    private static string RetryUrl(Guid id, int card) => $"{Url}/{id}/pauses/{card}/retry-email";

    [Fact]
    public async Task Pause_actions_and_email_settings_reject_client_tokens_and_missing_mutation_protection()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var id = (await Start(owner, Request(EmailPause(1))))["id"]!.GetValue<Guid>();
        var noCsrf = await node.CreateSessionClientAsync();
        noCsrf.DefaultRequestHeaders.Remove("X-CSRF-Token");
        var client = await node.CreateSessionClientAsync();
        var token = await owner.PostAsJsonAsync("/api/client-tokens", new { name = "Pause test" });
        client.DefaultRequestHeaders.Authorization = new("Bearer", (await token.Content.ReadFromJsonAsync<JsonObject>())!["token"]!.ToString());
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(EmailUrl)).StatusCode);
        foreach (var denied in new[] { noCsrf, client })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await denied.PostAsync(ContinueUrl(id, 1), null)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await denied.PostAsync(RetryUrl(id, 1), null)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await denied.PutAsJsonAsync(EmailUrl, Account())).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await denied.DeleteAsync(EmailUrl)).StatusCode);
        }
        Assert.False((await owner.GetFromJsonAsync<JsonObject>(EmailUrl))!["configured"]!.GetValue<bool>());
        Assert.Equal("Paused", node.Services.GetRequiredService<WorkflowStore>().Get(id)!.Status);
    }

    [Fact]
    public async Task Pause_email_account_is_private_to_the_owner_and_separate_from_workflow_files()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var client = await node.CreateSessionClientAsync();
        var guest = node.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.GetAsync(EmailUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await guest.PutAsJsonAsync(EmailUrl, Account())).StatusCode);
        Assert.False((await client.GetFromJsonAsync<JsonObject>(EmailUrl))!["configured"]!.GetValue<bool>());
        foreach (var (key, value) in new (string, JsonNode?)[]
        {
            ("email", "owner"), ("email", "owner@example.org\r\nBcc: other@example.com"),
            ("host", "https://example.org"), ("host", "mail.example.org:587"), ("port", 0), ("port", 65536), ("port", 465),
            ("username", ""), ("password", "  "), ("password", new string('x', 4096)), ("to", "someone@example.org"),
        })
        {
            var invalid = Account();
            invalid[key] = value;
            var rejected = await client.PutAsJsonAsync(EmailUrl, invalid);
            Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
            Assert.DoesNotContain(AppPassword, await rejected.Content.ReadAsStringAsync());
        }
        var ambiguous = Account().ToJsonString().Replace("{", """{"host":"wrong.example.org",""");
        var duplicate = await client.PutAsync(EmailUrl, new StringContent(ambiguous, System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
        node.Secrets.FailWrites = true;
        var unavailable = await client.PutAsJsonAsync(EmailUrl, Account());
        Assert.Equal(HttpStatusCode.ServiceUnavailable, unavailable.StatusCode);
        Assert.DoesNotContain(AppPassword, await unavailable.Content.ReadAsStringAsync());
        node.Secrets.FailWrites = false;
        var saved = await client.PutAsJsonAsync(EmailUrl, Account());
        Assert.Equal(HttpStatusCode.NoContent, saved.StatusCode);
        var response = await client.GetAsync(EmailUrl);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var preview = (await response.Content.ReadFromJsonAsync<JsonObject>())!;
        Assert.True(preview["configured"]!.GetValue<bool>());
        Assert.Equal("owner@example.org", preview["email"]!.ToString());
        Assert.Equal("owner", preview["username"]!.ToString());
        Assert.Equal("smtp.example.org", preview["host"]!.ToString());
        Assert.Equal(587, preview["port"]!.GetValue<int>());
        Assert.False(preview.ContainsKey("password"));
        var body = Request(EmailPause(1));
        (await client.PostAsJsonAsync(Templates, body)).EnsureSuccessStatusCode();
        var file = await client.GetStringAsync($"{Templates}/{body["id"]!.GetValue<Guid>()}/download");
        Assert.DoesNotContain("example.org", file);
        Assert.DoesNotContain(AppPassword, file);
        Assert.DoesNotContain(node.Logs.Messages, m => m.Contains(AppPassword));
        Assert.Equal(HttpStatusCode.Forbidden, (await guest.DeleteAsync(EmailUrl)).StatusCode);
        (await client.DeleteAsync(EmailUrl)).EnsureSuccessStatusCode();
        Assert.False((await client.GetFromJsonAsync<JsonObject>(EmailUrl))!["configured"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Pause_missing_email_setup_does_not_block_continuation_or_release_work()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var client = await node.CreateSessionClientAsync();
        var run = await Start(client, Request(EmailPause(1), Card(2, 1)));
        var id = run["id"]!.GetValue<Guid>();
        var store = node.Services.GetRequiredService<WorkflowStore>();
        await TestNode.Eventually(() => store.Get(id)!.Pauses![0].Email == "Missing",
            node.Services.GetRequiredService<FakeTimeProvider>());
        Assert.Equal("Paused", store.Get(id)!.Status);
        Assert.True(store.Get(id)!.Jobs[0].Deferred);
        (await client.PostAsync(ContinueUrl(id, 1), null)).EnsureSuccessStatusCode();
        Assert.Equal("Queued", store.Get(id)!.Status);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync(RetryUrl(id, 1), null)).StatusCode);
    }

    [Fact]
    public async Task Pause_email_reaches_only_the_configured_owner_once_after_success_with_no_browser()
    {
        var dir = Directory.CreateTempSubdirectory("tutti-email-");
        var secrets = new FakeSecretStore();
        try
        {
            Guid id;
            await using (var node = TestNode.WithData(dir.FullName).WithSecrets(secrets).JoinFactory(Factory))
            {
                var time = node.Services.GetRequiredService<FakeTimeProvider>();
                var mail = node.Services.GetRequiredService<FakeWorkflowMailer>();
                var store = node.Services.GetRequiredService<WorkflowStore>();
                var client = await node.CreateSessionClientAsync();
                (await client.PutAsJsonAsync(EmailUrl, Account())).EnsureSuccessStatusCode();
                var run = await Start(client, Request(Card(1), EmailPause(2, 1), Pause(3)));
                id = run["id"]!.GetValue<Guid>();
                Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync(RetryUrl(id, 2), null)).StatusCode);
                client.Dispose();
                time.Advance(TimeSpan.FromSeconds(5));
                Succeed(node, JobId(run, 1));
                await TestNode.Eventually(() => store.Get(id)!.Pauses![0].Email == "Sent", time);
                Assert.Equal("Paused", store.Get(id)!.Pauses![0].Status);
                var message = Assert.Single(mail.Attempts);
                Assert.Equal("owner@example.org", message.Email);
                Assert.Contains("attention", message.Subject);
                Assert.Contains("Invoice export", message.Body);
                Assert.Contains("Step 2", message.Body);
                Assert.Contains($"/workflows/{id}", message.Body);
                Assert.DoesNotContain("Fix the staging", message.Body);
                Assert.DoesNotContain(AppPassword, message.Body);
            }
            await using var next = TestNode.WithData(dir.FullName).WithSecrets(secrets).JoinFactory(Factory);
            var owner = await next.CreateSessionClientAsync();
            var nextRun = await owner.GetFromJsonAsync<JsonObject>($"{Url}/{id}");
            Assert.Equal("Paused", nextRun!["pauses"]![0]!["status"]!.ToString());
            Assert.Equal("Sent", nextRun["pauses"]![0]!["email"]!.ToString());
            Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsync(RetryUrl(id, 2), null)).StatusCode);
            var more = await Start(owner, Request(EmailPause(1)));
            await TestNode.Eventually(() => next.Services.GetRequiredService<WorkflowStore>()
                .Get(more["id"]!.GetValue<Guid>())!.Pauses![0].Email == "Sent", next.Services.GetRequiredService<FakeTimeProvider>());
            Assert.DoesNotContain(id.ToString(), Assert.Single(next.Services.GetRequiredService<FakeWorkflowMailer>().Attempts).Body);
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public async Task Pause_email_failure_is_private_and_allows_one_explicit_retry_while_paused()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var client = await node.CreateSessionClientAsync();
        var store = node.Services.GetRequiredService<WorkflowStore>();
        var time = node.Services.GetRequiredService<FakeTimeProvider>();
        var mail = node.Services.GetRequiredService<FakeWorkflowMailer>();
        mail.Send = (_, _) => throw new IOException($"Authentication failed with {AppPassword}");
        var run = await Start(client, Request(EmailPause(1)));
        var id = run["id"]!.GetValue<Guid>();
        var retry = RetryUrl(id, 1);
        await TestNode.Eventually(() => store.Get(id)!.Pauses![0].Email == "Missing", time);
        Assert.Empty(mail.Attempts);
        (await client.PutAsJsonAsync(EmailUrl, Account())).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Forbidden, (await node.CreateClient().PostAsync(retry, null)).StatusCode);
        (await client.PostAsync(retry, null)).EnsureSuccessStatusCode();
        await TestNode.Eventually(() => store.Get(id)!.Pauses![0].Email == "Failed", time);
        Assert.DoesNotContain(AppPassword, await client.GetStringAsync($"{Url}/{id}"));
        Assert.DoesNotContain(node.Logs.Messages, m => m.Contains(AppPassword));
        Assert.Equal("Paused", store.Get(id)!.Status);
        mail.Send = (_, _) => Task.CompletedTask;
        var replies = await Task.WhenAll(client.PostAsync(retry, null), client.PostAsync(retry, null));
        Assert.Single(replies, r => r.IsSuccessStatusCode);
        Assert.Single(replies, r => r.StatusCode == HttpStatusCode.Conflict);
        await TestNode.Eventually(() => store.Get(id)!.Pauses![0].Email == "Sent", time);
        Assert.Equal(2, mail.Attempts.Count);
        Assert.Equal("Paused", store.Get(id)!.Status);
    }

    [Fact]
    public async Task Pause_email_times_out_without_holding_the_run_or_sending_cancelled_notifications()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var client = await node.CreateSessionClientAsync();
        var store = node.Services.GetRequiredService<WorkflowStore>();
        var time = node.Services.GetRequiredService<FakeTimeProvider>();
        var mail = node.Services.GetRequiredService<FakeWorkflowMailer>();
        mail.Send = (_, ct) => Task.Delay(Timeout.Infinite, ct);
        (await client.PutAsJsonAsync(EmailUrl, Account())).EnsureSuccessStatusCode();
        var run = await Start(client, Request(EmailPause(1), Card(2, 1)));
        var id = run["id"]!.GetValue<Guid>();
        await TestNode.Eventually(() => mail.Attempts.Count == 1, time);
        Assert.Equal("Sending", store.Get(id)!.Pauses![0].Email);
        (await client.PostAsync(ContinueUrl(id, 1), null).WaitAsync(TimeSpan.FromSeconds(3))).EnsureSuccessStatusCode();
        Assert.Equal("Queued", store.Get(id)!.Status);
        var cancelled = await Start(client, Request(Card(1), EmailPause(2, 1)));
        (await client.PostAsync($"/api/jobs/{JobId(cancelled, 1)}/cancel", null)).EnsureSuccessStatusCode();
        node.Services.GetRequiredService<WorkflowService>().Tick();
        Assert.Equal("Cancelled", store.Get(cancelled["id"]!.GetValue<Guid>())!.Pauses![0].Status);
        time.Advance(TimeSpan.FromSeconds(31));
        await TestNode.Eventually(() => store.Get(id)!.Pauses![0].Email == "Failed", time);
        Assert.Equal("Continued", store.Get(id)!.Pauses![0].Status);
        Assert.Single(mail.Attempts);
    }

    [Fact]
    public async Task Pause_interrupted_send_survives_restart_as_an_explicit_choice_to_retry()
    {
        var dir = Directory.CreateTempSubdirectory("tutti-email-recovery-");
        var secrets = new FakeSecretStore();
        try
        {
            Guid id;
            await using (var node = TestNode.WithData(dir.FullName).WithSecrets(secrets).JoinFactory(Factory))
            {
                var client = await node.CreateSessionClientAsync();
                var mail = node.Services.GetRequiredService<FakeWorkflowMailer>();
                mail.Send = (_, ct) => Task.Delay(Timeout.Infinite, ct);
                (await client.PutAsJsonAsync(EmailUrl, Account())).EnsureSuccessStatusCode();
                id = (await Start(client, Request(EmailPause(1))))["id"]!.GetValue<Guid>();
                await TestNode.Eventually(() => mail.Attempts.Count == 1, node.Services.GetRequiredService<FakeTimeProvider>());
            }
            await using var next = TestNode.WithData(dir.FullName).WithSecrets(secrets).JoinFactory(Factory);
            var owner = await next.CreateSessionClientAsync();
            var runs = next.Services.GetRequiredService<WorkflowStore>();
            var time = next.Services.GetRequiredService<FakeTimeProvider>();
            var attempts = next.Services.GetRequiredService<FakeWorkflowMailer>().Attempts;
            await TestNode.Eventually(() => runs.Get(id)!.Pauses![0].Email == "Failed", time);
            Assert.Empty(attempts);
            (await owner.PostAsync(RetryUrl(id, 1), null)).EnsureSuccessStatusCode();
            await TestNode.Eventually(() => runs.Get(id)!.Pauses![0].Email == "Sent", time);
            Assert.Single(attempts);
            Assert.Equal("Paused", runs.Get(id)!.Status);
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public async Task Pause_email_is_dispatched_as_soon_as_continuation_reaches_the_next_pause()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var client = await node.CreateSessionClientAsync();
        var store = node.Services.GetRequiredService<WorkflowStore>();
        var mail = node.Services.GetRequiredService<FakeWorkflowMailer>();
        (await client.PutAsJsonAsync(EmailUrl, Account())).EnsureSuccessStatusCode();
        var run = await Start(client, Request(EmailPause(1), EmailPause(2, 1)));
        var id = run["id"]!.GetValue<Guid>();
        await TestNode.Eventually(() => store.Get(id)!.Pauses![0].Email == "Sent", node.Services.GetRequiredService<FakeTimeProvider>());
        Assert.Single(mail.Attempts);
        (await client.PostAsync(ContinueUrl(id, 1), null)).EnsureSuccessStatusCode();
        // Reaching the second pause wakes delivery without waiting for another scheduler tick.
        await TestNode.Eventually(() => store.Get(id)!.Pauses![1].Email == "Sent");
        Assert.Equal(2, mail.Attempts.Count);
        Assert.Contains("Step 2", mail.Attempts.Last().Body);
        Assert.Equal("Paused", store.Get(id)!.Status);
    }
}

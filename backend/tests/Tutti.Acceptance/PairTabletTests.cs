// Traces to: L2-304 (AC1 to AC8: pairing a tablet, what it may do, and removing it), L2-076 AC3, L2-047, L2-310
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;

namespace Tutti.Acceptance;

public class PairTabletTests
{
    private const string DeviceCookie = "__Host-Tutti-Device";

    /// <summary>A browser on the home network, as the gateway passes its requests on, with the cookies it was given.</summary>
    private static HttpClient Browser(TestNode node, params string[] cookies)
    {
        var http = node.CreateClient();
        http.DefaultRequestHeaders.Add("Tutti-Network", "home");
        http.DefaultRequestHeaders.Add("X-Forwarded-For", "192.168.1.60");
        if (cookies.Length > 0) http.DefaultRequestHeaders.Add("Cookie", string.Join("; ", cookies));
        return http;
    }

    private static async Task<HttpClient> OwnerAsync(TestNode node)
    {
        var owner = await node.CreateSessionClientAsync();
        (await owner.PutAsJsonAsync("/api/node/network", new { homeNetwork = true })).EnsureSuccessStatusCode();
        return owner;
    }

    private static async Task<string> CodeAsync(HttpClient owner)
    {
        var response = await owner.PostAsync("/api/node/tablets/code", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;
    }

    private static Task<HttpResponseMessage> PairAsync(TestNode node, string code, string name = "Android tablet") =>
        Browser(node).PostAsJsonAsync("/api/pairing", new { code, name });

    /// <summary>Pairs a tablet and returns its device cookie as it sends it.</summary>
    private static async Task<string> PairedAsync(TestNode node, HttpClient owner, string name = "Android tablet")
    {
        var response = await PairAsync(node, await CodeAsync(owner), name);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        return $"{DeviceCookie}={Session.CookiesFrom(response)[DeviceCookie]}";
    }

    /// <summary>The tablet with tablet mode open: its session cookies and CSRF token beside its device cookie.</summary>
    private static async Task<HttpClient> OpenAsync(TestNode node, string device)
    {
        var shell = await Browser(node, device).GetAsync("/tablet");
        Assert.Equal(HttpStatusCode.OK, shell.StatusCode);
        var cookies = Session.CookiesFrom(shell);
        var tablet = Browser(node, [device, .. cookies.Where(c => c.Key != DeviceCookie).Select(c => $"{c.Key}={c.Value}")]);
        tablet.DefaultRequestHeaders.Add("X-CSRF-Token", cookies["__Host-Tutti-CSRF"]);
        return tablet;
    }

    private static async Task<JsonElement> TabletsAsync(HttpClient owner) => await owner.GetFromJsonAsync<JsonElement>("/api/node/tablets");

    private static string Wrong(string code) => code[..5] + (code[5] == '0' ? '1' : '0');

    // AC1, AC8
    [Fact]
    public async Task A_code_from_the_owner_pairs_a_tablet_and_the_owner_sees_it()
    {
        await using var node = new TestNode();
        var owner = await OwnerAsync(node);
        var code = await CodeAsync(owner);
        Assert.Matches("^[0-9]{6}$", code);
        Assert.Equal(code, (await TabletsAsync(owner)).GetProperty("code").GetProperty("code").GetString());

        var response = await PairAsync(node, code[..3] + " " + code[3..], "  iPad ");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var cookie = Assert.Single(Session.SetCookieHeaders(response));
        Assert.StartsWith(DeviceCookie + "=", cookie);
        foreach (var part in new[] { "secure", "httponly", "path=/", "samesite=lax", "max-age=34560000" })
            Assert.Contains(part, cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("domain", cookie, StringComparison.OrdinalIgnoreCase);

        var body = await TabletsAsync(owner);
        Assert.Equal("iPad", Assert.Single(body.GetProperty("tablets").EnumerateArray()).GetProperty("name").GetString());
        Assert.False(body.TryGetProperty("code", out var left) && left.ValueKind != JsonValueKind.Null);

        var secret = Session.CookiesFrom(response)[DeviceCookie];
        Assert.DoesNotContain(node.Logs.Messages, m => m.Contains(secret) || m.Contains(code));
        foreach (var file in Directory.GetFiles(node.DataDirectory, "*.db*"))
        {
            await using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(stream, Encoding.Latin1);
            Assert.DoesNotContain(secret, await reader.ReadToEndAsync());
        }
    }

    // AC2
    [Fact]
    public async Task A_used_cancelled_or_replaced_code_pairs_nothing()
    {
        await using var node = new TestNode();
        var owner = await OwnerAsync(node);

        var used = await CodeAsync(owner);
        await PairAsync(node, used);
        var cancelled = await CodeAsync(owner);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync("/api/node/tablets/code")).StatusCode);
        var afterCancel = await PairAsync(node, cancelled);
        var replaced = await CodeAsync(owner);
        string newer;
        do newer = await CodeAsync(owner); while (newer == replaced);

        foreach (var response in new[] { await PairAsync(node, used == newer ? Wrong(newer) : used), afterCancel, await PairAsync(node, replaced) })
        {
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Empty(Session.SetCookieHeaders(response));
        }
        Assert.Equal(HttpStatusCode.NoContent, (await PairAsync(node, newer)).StatusCode);
    }

    // AC2
    [Fact]
    public async Task A_code_ends_after_five_minutes_and_after_five_wrong_ones()
    {
        await using var node = new TestNode();
        var time = node.Services.GetRequiredService<FakeTimeProvider>();
        var owner = await OwnerAsync(node);

        var late = await CodeAsync(owner);
        time.Advance(TimeSpan.FromMinutes(5));
        Assert.Equal(HttpStatusCode.Forbidden, (await PairAsync(node, late)).StatusCode);

        var guessed = await CodeAsync(owner);
        for (var i = 0; i < 4; i++) Assert.Equal(HttpStatusCode.Forbidden, (await PairAsync(node, Wrong(guessed))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await PairAsync(node, guessed)).StatusCode);

        guessed = await CodeAsync(owner);
        for (var i = 0; i < 5; i++) Assert.Equal(HttpStatusCode.Forbidden, (await PairAsync(node, Wrong(guessed))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PairAsync(node, guessed)).StatusCode);
    }

    // AC1, AC7: no code while the home network can't connect, and turning it off ends one.
    [Fact]
    public async Task There_is_no_code_while_home_network_access_is_off()
    {
        await using var node = new TestNode();
        var owner = await node.CreateSessionClientAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsync("/api/node/tablets/code", null)).StatusCode);

        owner = await OwnerAsync(node);
        var code = await CodeAsync(owner);
        await owner.PutAsJsonAsync("/api/node/network", new { homeNetwork = false });
        Assert.Equal(HttpStatusCode.Forbidden, (await PairAsync(node, code)).StatusCode);
    }

    // AC3
    [Fact]
    public async Task A_paired_tablet_reads_and_starts_work_also_after_the_node_restarts()
    {
        var data = TestNode.NewDataDirectory();
        string device;
        await using (var node = TestNode.WithData(data))
            device = await PairedAsync(node, await OwnerAsync(node));

        await using var restarted = TestNode.WithData(data).JoinFactory(new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32)));
        var shell = await Browser(restarted, device).GetAsync("/");
        Assert.Contains("<meta name=\"tutti-device\" content=\"paired\">", await shell.Content.ReadAsStringAsync());
        Assert.StartsWith(device, Assert.Single(Session.SetCookieHeaders(shell), c => c.StartsWith(DeviceCookie)));

        var tablet = await OpenAsync(restarted, device);
        foreach (var path in new[] { "/api/session", "/api/node", "/api/health", "/api/jobs", "/api/workflows", "/api/workflows/report-cards", "/api/workflows/templates", "/api/node/settings" })
            {
            var read = await tablet.GetAsync(path);
            Assert.True(read.IsSuccessStatusCode, $"{path} answered {(int)read.StatusCode}");
        }
        var id = await JobEventStreamTests.SubmitAsync(tablet);
        Assert.Equal(HttpStatusCode.OK, (await tablet.GetAsync($"/api/jobs/{id}")).StatusCode);
        Assert.True((await tablet.PostAsync($"/api/jobs/{id}/cancel", null)).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.OK, (await tablet.PutAsJsonAsync("/api/node/settings", new { accepting = false })).StatusCode);

        var row = (await TabletsAsync(await restarted.CreateSessionClientAsync())).GetProperty("tablets")[0];
        Assert.Equal(JsonValueKind.String, row.GetProperty("lastUsedAt").ValueKind);
    }

    // AC4
    [Theory]
    [InlineData("GET", "/api/node/network")]
    [InlineData("PUT", "/api/node/network", """{"homeNetwork":true}""")]
    [InlineData("GET", "/api/node/tablets")]
    [InlineData("POST", "/api/node/tablets/code")]
    [InlineData("POST", "/api/node/terminal")]
    [InlineData("GET", "/api/node/update/status")] // L2-322
    [InlineData("POST", "/api/node/update/terminal")]
    [InlineData("POST", "/api/pairing", """{"code":"123456","name":"x"}""")]
    [InlineData("GET", "/api/client-tokens")]
    [InlineData("POST", "/api/client-tokens", """{"name":"x"}""")]
    [InlineData("GET", "/api/factory/join-code")]
    [InlineData("POST", "/api/factory/leave", "{}")]
    [InlineData("POST", "/api/factory/rotate-secret", "{}")]
    [InlineData("PUT", "/api/node/settings", """{"accepting":true,"slots":8}""")]
    [InlineData("PUT", "/api/node/settings", """{"slots":8}""")]
    [InlineData("PUT", "/api/node/settings", "[]")]
    [InlineData("PUT", "/api/node/settings", "nonsense")]
    [InlineData("GET", "/api/workflows/email")]
    [InlineData("GET", "/api/workflows/loops")]
    [InlineData("GET", "/api/no-such-route")]
    [InlineData("DELETE", "/api/node/job-history")] // L2-310
    [InlineData("DELETE", "/api/jobs")]
    [InlineData("POST", "/")]
    public async Task A_paired_tablet_reaches_nothing_else(string method, string path, string? body = null)
    {
        await using var node = new TestNode();
        var tablet = await OpenAsync(node, await PairedAsync(node, await OwnerAsync(node)));
        var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (body is not null) request.Content = new StringContent(body, Encoding.UTF8, "application/json");

        Assert.Equal(HttpStatusCode.Forbidden, (await tablet.SendAsync(request)).StatusCode);
    }

    // AC5
    [Fact]
    public async Task Removing_a_tablet_ends_its_streams_and_its_cookie_at_once()
    {
        await using var node = new TestNode();
        var owner = await OwnerAsync(node);
        var device = await PairedAsync(node, owner);
        var other = await OpenAsync(node, await PairedAsync(node, owner, "iPad"));
        var tablet = await OpenAsync(node, device);
        using var stream = await tablet.GetAsync("/api/events", HttpCompletionOption.ResponseHeadersRead);
        Assert.Equal(HttpStatusCode.OK, stream.StatusCode);

        var id = (await TabletsAsync(owner)).GetProperty("tablets").EnumerateArray().Single(t => t.GetProperty("name").GetString() == "Android tablet").GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"/api/node/tablets/{id}")).StatusCode);

        await EndsAsync(stream);
        Assert.Equal(HttpStatusCode.Unauthorized, (await tablet.GetAsync("/api/session")).StatusCode);
        Assert.Contains("content=\"new\"", await (await Browser(node, device).GetAsync("/")).Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NoContent, (await other.GetAsync("/api/session")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.DeleteAsync($"/api/node/tablets/{id}")).StatusCode);
    }

    // AC7
    [Fact]
    public async Task Turning_home_network_access_off_ends_the_streams_of_tablets()
    {
        await using var node = new TestNode();
        var owner = await OwnerAsync(node);
        var device = await PairedAsync(node, owner);
        var tablet = await OpenAsync(node, device);
        using var stream = await tablet.GetAsync("/api/events", HttpCompletionOption.ResponseHeadersRead);

        await owner.PutAsJsonAsync("/api/node/network", new { homeNetwork = false });
        await EndsAsync(stream);

        await owner.PutAsJsonAsync("/api/node/network", new { homeNetwork = true });
        Assert.Equal(HttpStatusCode.NoContent, (await tablet.GetAsync("/api/session")).StatusCode);
    }

    // AC6
    [Fact]
    public async Task A_device_that_is_not_paired_gets_only_the_page_for_the_code()
    {
        await using var node = new TestNode();
        var owner = await OwnerAsync(node);

        foreach (var path in new[] { "/", "/tablet", "/settings/network" })
        {
            var page = await Browser(node, $"{DeviceCookie}=made-up").GetAsync(path);
            Assert.Equal(HttpStatusCode.OK, page.StatusCode);
            Assert.Contains("<meta name=\"tutti-device\" content=\"new\">", await page.Content.ReadAsStringAsync());
            Assert.Empty(Session.SetCookieHeaders(page));
        }

        // The owner's own session, sent from another device, is worth nothing there.
        owner.DefaultRequestHeaders.Add("Tutti-Network", "home");
        foreach (var path in new[] { "/api/session", "/api/jobs", "/api/node/tablets", "/api/node/network" })
            Assert.Equal(HttpStatusCode.Unauthorized, (await owner.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await owner.PostAsync("/api/node/tablets/code", null)).StatusCode);
    }

    // AC8
    [Fact]
    public async Task A_change_from_a_tablet_needs_the_csrf_token_and_its_own_origin()
    {
        await using var node = new TestNode();
        var owner = await OwnerAsync(node);
        var tablet = await OpenAsync(node, await PairedAsync(node, owner));

        var foreign = new HttpRequestMessage(HttpMethod.Put, "/api/node/settings") { Content = JsonContent.Create(new { accepting = false }) };
        foreign.Headers.Add("Origin", "https://example.com");
        Assert.Equal(HttpStatusCode.Forbidden, (await tablet.SendAsync(foreign)).StatusCode);
        tablet.DefaultRequestHeaders.Remove("X-CSRF-Token");
        Assert.Equal(HttpStatusCode.Forbidden, (await tablet.PutAsJsonAsync("/api/node/settings", new { accepting = false })).StatusCode);

        var code = await CodeAsync(owner);
        var pairing = new HttpRequestMessage(HttpMethod.Post, "/api/pairing") { Content = JsonContent.Create(new { code, name = "x" }) };
        pairing.Headers.Add("Origin", "https://example.com");
        Assert.Equal(HttpStatusCode.Forbidden, (await Browser(node).SendAsync(pairing)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await PairAsync(node, code)).StatusCode);
    }

    // AC1: only another device is paired, and only the owner makes a code.
    [Fact]
    public async Task This_computer_is_never_paired_and_a_client_makes_no_code()
    {
        await using var node = new TestNode();
        var owner = await OwnerAsync(node);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.PostAsJsonAsync("/api/pairing", new { code = await CodeAsync(owner), name = "x" })).StatusCode);
        Assert.Contains("<meta name=\"tutti-device\" content=\"owner\">", await owner.GetStringAsync("/"));

        var (token, _) = await JobEventStreamTests.TokenAsync(node, "Script");
        Assert.Equal(HttpStatusCode.Forbidden, (await JobEventStreamTests.Bearer(node, token).PostAsync("/api/node/tablets/code", null)).StatusCode);
    }

    private static async Task EndsAsync(HttpResponseMessage stream)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try { await stream.Content.ReadAsStringAsync(limit.Token); }
        catch (Exception e) when (e is IOException or HttpRequestException || e is OperationCanceledException && !limit.IsCancellationRequested) { }
    }

    // L2-336. A paired device can request and abandon a repair on its own coordinator.
    [Fact]
    public async Task Tablet_can_start_and_cancel_a_report_restart()
    {
        await using var node = new TestNode().JoinFactory(new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32)));
        var owner = await OwnerAsync(node);
        var tablet = await OpenAsync(node, await PairedAsync(node, owner));
        var run = node.Services.GetRequiredService<Tutti.Node.Workflows.WorkflowService>().Start(new(Guid.NewGuid(),
            new("Build", [new(1, 0, 0, "Test", "Private prompt", [])])));
        var requestId = Guid.NewGuid();
        var path = $"/api/workflows/{run.Id}/restart";
        var start = await tablet.PostAsJsonAsync(path, new { requestId, message = "Check inputs" });
        Assert.Equal(HttpStatusCode.Accepted, start.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await tablet.PostAsync($"{path}/{requestId}/cancel", null)).StatusCode);
    }
}

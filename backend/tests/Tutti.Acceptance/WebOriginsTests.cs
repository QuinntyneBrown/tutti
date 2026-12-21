// Traces to: L2-078 (AC1-AC6: web app origins per client token, CORS), L2-061 (the drawer's PATCH takes allowedOrigins),
// L2-047 AC3 (the UI session's own-origin rule does not change)
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Tutti.Acceptance.Support;
using static Tutti.Acceptance.JobEventStreamTests;

namespace Tutti.Acceptance;

public class WebOriginsTests
{
    private const string WebApp = "https://app.home.local:8443";
    private const string Other = "https://other.home.local";
    private const string NotAllowed = "This web app's address is not allowed for this token. Add it in Tutti's Settings.";

    private static async Task<HttpResponseMessage> PatchAsync(HttpClient owner, Guid id, object body) =>
        await owner.PatchAsJsonAsync($"/api/client-tokens/{id}", body);

    private static async Task<(string Token, Guid Id)> WebAppTokenAsync(TestNode node, string name, params string[] origins)
    {
        var (token, id) = await TokenAsync(node, name);
        var owner = await node.CreateSessionClientAsync();
        (await PatchAsync(owner, id, new { allowedOrigins = origins })).EnsureSuccessStatusCode();
        return (token, id);
    }

    private static HttpRequestMessage Preflight(string path, string origin, string method = "GET")
    {
        var request = new HttpRequestMessage(HttpMethod.Options, path);
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", method);
        request.Headers.Add("Access-Control-Request-Headers", "authorization, content-type");
        return request;
    }

    private static HttpRequestMessage Call(HttpMethod method, string path, string origin, string token, HttpContent? content = null)
    {
        var request = new HttpRequestMessage(method, path) { Content = content };
        request.Headers.Add("Origin", origin);
        request.Headers.Authorization = new("Bearer", token);
        return request;
    }

    private static string? Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? string.Join(", ", values)
        : response.Content.Headers.TryGetValues(name, out var content) ? string.Join(", ", content) : null;

    private static bool HasCors(HttpResponseMessage response) =>
        response.Headers.Concat(response.Content.Headers).Any(h => h.Key.StartsWith("Access-Control-", StringComparison.OrdinalIgnoreCase));

    // L2-078 AC7
    [Fact]
    public async Task Only_eligible_web_apps_can_read_generic_authentication_errors()
    {
        await using var node = new TestNode();
        var (token, _) = await WebAppTokenAsync(node, "Phone app", WebApp);
        var http = node.CreateClient();
        for (var attempt = 0; attempt < 10; attempt++)
        {
            var origin = attempt == 1 ? Other : WebApp;
            var route = attempt == 2 ? "/api/node/settings" : "/api/client";
            using var response = await http.SendAsync(Call(HttpMethod.Get, route, origin, "invalid"));
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            if (attempt is 1 or 2) Assert.False(HasCors(response));
            else
            {
                Assert.Equal(WebApp, Header(response, "Access-Control-Allow-Origin"));
                Assert.Contains("Origin", response.Headers.Vary);
                Assert.Null(Header(response, "Access-Control-Allow-Credentials"));
            }
        }
        using var limited = await http.SendAsync(Call(HttpMethod.Get, "/api/client", WebApp, token));
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Equal(WebApp, Header(limited, "Access-Control-Allow-Origin"));
        Assert.Equal("Retry-After", Header(limited, "Access-Control-Expose-Headers"));
        Assert.NotNull(limited.Headers.RetryAfter);
        Assert.False(HasCors(await http.SendAsync(Call(HttpMethod.Get, "/api/client", Other, token))));
        Assert.False(HasCors(await http.SendAsync(Call(HttpMethod.Get, "/api/node/settings", WebApp, token))));
    }

    // L2-078 AC1
    [Fact]
    public async Task An_allowed_web_app_passes_its_preflight_and_receives_its_jobs()
    {
        await using var node = new TestNode();
        var (token, _) = await WebAppTokenAsync(node, "Phone app", WebApp);
        await SubmitAsync(Bearer(node, token));
        var http = node.CreateClient();

        var preflight = await http.SendAsync(Preflight("/api/jobs", WebApp));
        Assert.Equal(HttpStatusCode.NoContent, preflight.StatusCode);
        Assert.Equal(WebApp, Header(preflight, "Access-Control-Allow-Origin"));
        Assert.Equal("GET, POST", Header(preflight, "Access-Control-Allow-Methods"));
        Assert.Equal("Authorization, Content-Type, Idempotency-Key, Last-Event-ID", Header(preflight, "Access-Control-Allow-Headers"));
        Assert.Equal("600", Header(preflight, "Access-Control-Max-Age"));
        Assert.Contains("Origin", Header(preflight, "Vary"));
        Assert.Null(Header(preflight, "Access-Control-Allow-Credentials"));

        var jobs = await http.SendAsync(Call(HttpMethod.Get, "/api/jobs", WebApp, token));
        Assert.Equal(HttpStatusCode.OK, jobs.StatusCode);
        Assert.Equal(WebApp, Header(jobs, "Access-Control-Allow-Origin"));
        Assert.Contains("Origin", Header(jobs, "Vary"));
        Assert.Equal("Location, Idempotency-Replayed, Retry-After", Header(jobs, "Access-Control-Expose-Headers"));
        Assert.Null(Header(jobs, "Access-Control-Allow-Credentials"));
        Assert.Single((await jobs.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("items").EnumerateArray());

        var sent = await http.SendAsync(Call(HttpMethod.Post, "/api/jobs", WebApp, token, JsonContent.Create(new JsonObject
        {
            ["kind"] = "implement", ["title"] = "From the phone", ["prompt"] = "Export the invoices from the phone",
        })));
        Assert.Equal(HttpStatusCode.Accepted, sent.StatusCode);
        Assert.Equal(WebApp, Header(sent, "Access-Control-Allow-Origin"));
    }

    // L2-078 AC1: a job's event stream, asked for by EventSource with the token in its address.
    [Fact]
    public async Task An_allowed_web_app_opens_a_jobs_event_stream()
    {
        await using var node = new TestNode();
        var (token, _) = await WebAppTokenAsync(node, "Phone app", WebApp);
        var job = await SubmitAsync(Bearer(node, token));
        var request = new HttpRequestMessage(HttpMethod.Get, $"/api/jobs/{job}/events?access_token={token}");
        request.Headers.Add("Origin", WebApp);
        request.Headers.Accept.ParseAdd("text/event-stream");
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var stream = await node.CreateClient().SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancel.Token);
        Assert.Equal(HttpStatusCode.OK, stream.StatusCode);
        Assert.Equal(WebApp, Header(stream, "Access-Control-Allow-Origin"));
    }

    // L2-078 AC2
    [Fact]
    public async Task Another_origin_is_refused_its_preflight_and_its_call_without_cors_headers()
    {
        await using var node = new TestNode();
        var (token, _) = await WebAppTokenAsync(node, "Phone app", WebApp);
        var http = node.CreateClient();

        var preflight = await http.SendAsync(Preflight("/api/jobs", Other));
        Assert.Equal(HttpStatusCode.Forbidden, preflight.StatusCode);
        Assert.False(HasCors(preflight));

        var call = await http.SendAsync(Call(HttpMethod.Get, "/api/jobs", Other, token));
        Assert.Equal(HttpStatusCode.Forbidden, call.StatusCode);
        Assert.False(HasCors(call));
        Assert.DoesNotContain("jobId", await call.Content.ReadAsStringAsync());
    }

    // L2-078 AC3
    [Fact]
    public async Task A_token_that_does_not_list_the_origin_is_refused_even_when_another_token_does()
    {
        await using var node = new TestNode();
        await WebAppTokenAsync(node, "Phone app", WebApp);
        var (report, _) = await TokenAsync(node, "Report bot");
        var http = node.CreateClient();

        Assert.Equal(HttpStatusCode.NoContent, (await http.SendAsync(Preflight("/api/jobs", WebApp))).StatusCode);
        var call = await http.SendAsync(Call(HttpMethod.Get, "/api/jobs", WebApp, report));
        Assert.Equal(HttpStatusCode.Forbidden, call.StatusCode);
        Assert.Equal(NotAllowed, (await call.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString());
        Assert.False(HasCors(call));
    }

    // L2-078 AC4: owner routes never carry CORS headers.
    [Fact]
    public async Task Owner_routes_carry_no_cors_headers_even_for_an_allowed_origin()
    {
        await using var node = new TestNode();
        var (token, _) = await WebAppTokenAsync(node, "Phone app", WebApp);
        var http = node.CreateClient();

        var settings = await http.SendAsync(Call(HttpMethod.Get, "/api/node/settings", WebApp, token));
        Assert.Equal(HttpStatusCode.Forbidden, settings.StatusCode);
        Assert.False(HasCors(settings));

        var preflight = await http.SendAsync(Preflight("/api/node/settings", WebApp));
        Assert.Equal(HttpStatusCode.Forbidden, preflight.StatusCode);
        Assert.False(HasCors(preflight));
        Assert.False(HasCors(await http.SendAsync(Preflight("/api/client-tokens", WebApp, "POST"))));
    }

    // L2-078 AC5
    [Theory]
    [InlineData("kitchen.local/app")]
    [InlineData("https://app.home.local/path")]
    [InlineData("*")]
    [InlineData("ftp://kitchen.local")]
    [InlineData("https://user@kitchen.local")]
    [InlineData("https://kitchen.local?x=1")]
    [InlineData("https://")]
    public async Task An_origin_that_is_not_a_scheme_and_host_is_refused_and_nothing_is_saved(string origin)
    {
        await using var node = new TestNode();
        var (_, id) = await WebAppTokenAsync(node, "Phone app", WebApp);
        var owner = await node.CreateSessionClientAsync();

        var response = await PatchAsync(owner, id, new { allowedOrigins = new[] { "https://kitchen.local:5173", origin } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.Equal("Enter an origin like https://kitchen.local:5173 — scheme and host, no path.", errors.GetProperty("allowedOrigins[1]")[0].GetString());
        var saved = (await owner.GetFromJsonAsync<JsonElement>("/api/client-tokens")).EnumerateArray().Single();
        Assert.Equal([WebApp], saved.GetProperty("allowedOrigins").EnumerateArray().Select(o => o.GetString()));
    }

    // L2-078 AC5: at most 10 origins.
    [Fact]
    public async Task An_eleventh_origin_is_refused()
    {
        await using var node = new TestNode();
        var (_, id) = await TokenAsync(node, "Phone app");
        var owner = await node.CreateSessionClientAsync();

        var ten = Enumerable.Range(1, 10).Select(i => $"https://app{i}.home.local").ToArray();
        Assert.Equal(HttpStatusCode.OK, (await PatchAsync(owner, id, new { allowedOrigins = ten })).StatusCode);
        var response = await PatchAsync(owner, id, new { allowedOrigins = ten.Append("https://app11.home.local").ToArray() });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Use at most 10 origins.",
            (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").GetProperty("allowedOrigins")[0].GetString());
    }

    [Fact]
    public async Task Origins_are_kept_as_a_browser_sends_them_once_each_and_the_name_stays()
    {
        await using var node = new TestNode();
        var (_, id) = await TokenAsync(node, "Phone app");
        var owner = await node.CreateSessionClientAsync();

        var response = await PatchAsync(owner, id, new
        {
            allowedOrigins = new[] { "HTTPS://Kitchen.Local:5173/", "https://kitchen.local:5173", "https://dash.home.local:443", "http://192.168.1.40:3000" },
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Phone app", body.GetProperty("name").GetString());
        Assert.Equal(["https://kitchen.local:5173", "https://dash.home.local", "http://192.168.1.40:3000"],
            body.GetProperty("allowedOrigins").EnumerateArray().Select(o => o.GetString()));
    }

    [Fact]
    public async Task A_new_client_may_list_its_origins_and_a_rename_keeps_them()
    {
        await using var node = new TestNode();
        var owner = await node.CreateSessionClientAsync();

        var created = await owner.PostAsJsonAsync("/api/client-tokens", new { name = "Phone app", allowedOrigins = new[] { WebApp } });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var renamed = await PatchAsync(owner, id, new { name = "Kitchen phone" });
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        var body = await renamed.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Kitchen phone", body.GetProperty("name").GetString());
        Assert.Equal([WebApp], body.GetProperty("allowedOrigins").EnumerateArray().Select(o => o.GetString()));

        Assert.Equal(HttpStatusCode.BadRequest, (await PatchAsync(owner, id, new { })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PatchAsync(owner, id, new { allowedOrigins = "https://app.home.local" })).StatusCode);
    }

    // L2-078 AC6: nothing is cached, so the next try passes.
    [Fact]
    public async Task An_origin_added_by_the_owner_works_on_the_next_try_and_a_revoked_token_allows_none()
    {
        await using var node = new TestNode();
        var (token, id) = await TokenAsync(node, "Phone app");
        var owner = await node.CreateSessionClientAsync();
        var http = node.CreateClient();

        Assert.Equal(HttpStatusCode.Forbidden, (await http.SendAsync(Preflight("/api/jobs", WebApp))).StatusCode);
        (await PatchAsync(owner, id, new { allowedOrigins = new[] { WebApp } })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NoContent, (await http.SendAsync(Preflight("/api/jobs", WebApp))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await http.SendAsync(Call(HttpMethod.Get, "/api/jobs", WebApp, token))).StatusCode);

        (await owner.DeleteAsync($"/api/client-tokens/{id}")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Forbidden, (await http.SendAsync(Preflight("/api/jobs", WebApp))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await PatchAsync(owner, id, new { allowedOrigins = new[] { Other } })).StatusCode);
    }

    // L2-047 AC3: the UI session's own-origin rule does not change, even for an origin a token lists.
    [Fact]
    public async Task The_session_still_refuses_another_origin_even_one_a_token_lists()
    {
        await using var node = new TestNode();
        await WebAppTokenAsync(node, "Phone app", WebApp);
        var owner = await node.CreateSessionClientAsync();

        var request = new HttpRequestMessage(HttpMethod.Post, "/api/jobs") { Content = JsonContent.Create(new { }) };
        request.Headers.Add("Origin", WebApp);
        var response = await owner.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.False(HasCors(response));
        Assert.False(HasCors(await owner.GetAsync("/api/client-tokens")));
    }
}

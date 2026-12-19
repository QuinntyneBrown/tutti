// Traces to: L2-047
using System.Net;
using Tutti.Acceptance.Support;

namespace Tutti.Acceptance;

public class LocalApiProtectionTests(TestNode node) : IClassFixture<TestNode>
{
    private static HttpRequestMessage Post(string path, string? origin = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json") };
        if (origin is not null) request.Headers.Add("Origin", origin);
        return request;
    }

    [Fact]
    public async Task Loading_the_app_sets_a_strict_session_cookie_and_a_csrf_cookie()
    {
        var response = await node.CreateClient().GetAsync("/");
        var setCookies = Session.SetCookieHeaders(response).ToList();

        var session = Assert.Single(setCookies, c => c.StartsWith("__Host-Tutti="));
        Assert.Contains("secure", session, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", session, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", session, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/", session, StringComparison.OrdinalIgnoreCase);

        var csrf = Assert.Single(setCookies, c => c.StartsWith("__Host-Tutti-CSRF="));
        Assert.DoesNotContain("httponly", csrf, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", csrf, StringComparison.OrdinalIgnoreCase);
    }

    // L2-047 AC1: mutating requests need the session's CSRF token.
    [Fact]
    public async Task Mutating_request_without_csrf_token_is_403()
    {
        var response = await node.CreateClient().SendAsync(Post("/api/jobs"));
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Mutating_request_with_a_wrong_csrf_token_is_403()
    {
        var client = await node.CreateSessionClientAsync();
        client.DefaultRequestHeaders.Remove("X-CSRF-Token");
        client.DefaultRequestHeaders.Add("X-CSRF-Token", "not-the-token");

        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(Post("/api/jobs"))).StatusCode);
    }

    [Fact]
    public async Task Token_from_another_session_is_403()
    {
        var mine = await node.CreateSessionClientAsync();
        var theirs = await node.CreateSessionClientAsync();
        mine.DefaultRequestHeaders.Remove("X-CSRF-Token");
        mine.DefaultRequestHeaders.Add("X-CSRF-Token", theirs.DefaultRequestHeaders.GetValues("X-CSRF-Token").Single());

        Assert.Equal(HttpStatusCode.Forbidden, (await mine.SendAsync(Post("/api/jobs"))).StatusCode);
    }

    [Fact]
    public async Task Mutating_request_with_the_session_token_passes_protection()
    {
        var client = await node.CreateSessionClientAsync();
        var response = await client.SendAsync(Post("/api/no-such-endpoint", origin: "http://localhost:7700"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode); // reached routing, not refused
    }

    // L2-047 AC2: DNS-rebinding hosts are refused.
    [Theory]
    [InlineData("attacker.example:7700")]
    [InlineData("localhost:7701")]
    [InlineData("192.168.1.20:7700")]
    public async Task Foreign_host_header_is_refused(string host)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/ping");
        request.Headers.Host = host;

        var response = await node.CreateClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.MisdirectedRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("localhost:7700")]
    [InlineData("127.0.0.1:7700")]
    [InlineData("[::1]:7700")]
    public async Task Loopback_host_headers_are_accepted(string host)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/ping");
        request.Headers.Host = host;

        Assert.Equal(HttpStatusCode.OK, (await node.CreateClient().SendAsync(request)).StatusCode);
    }

    // L2-047 AC3: another site's origin cannot mutate, even with a token.
    [Fact]
    public async Task Foreign_origin_on_post_jobs_is_403()
    {
        var client = await node.CreateSessionClientAsync();
        var response = await client.SendAsync(Post("/api/jobs", origin: "https://attacker.example"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // L2-047 AC4: HTML responses carry the CSP, nosniff and no-referrer headers.
    [Theory]
    [InlineData("/")]
    [InlineData("/jobs/123")]
    public async Task Html_responses_carry_security_headers(string path)
    {
        var response = await node.CreateClient().GetAsync(path);
        var csp = string.Join(";", response.Headers.GetValues("Content-Security-Policy"));

        Assert.Contains("default-src 'self'", csp);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
    }

    [Fact]
    public async Task App_shell_gets_a_fresh_style_nonce_that_matches_its_csp()
    {
        var response = await node.CreateClient().GetAsync("/");
        var html = await response.Content.ReadAsStringAsync();
        var csp = response.Headers.GetValues("Content-Security-Policy").Single();

        var nonce = System.Text.RegularExpressions.Regex.Match(html, "ngCspNonce=\"([^\"]+)\"").Groups[1].Value;
        Assert.NotEqual("__TUTTI_CSP_NONCE__", nonce);
        Assert.Contains($"style-src 'self' 'nonce-{nonce}'", csp);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
    }
}

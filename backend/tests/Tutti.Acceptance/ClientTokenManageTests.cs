// Traces to: L2-061
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Testing;

namespace Tutti.Acceptance;

/// <summary>Renaming and revoking client tokens, the owner routes PATCH and DELETE /api/client-tokens/{id} (L2-061).</summary>
public class ClientTokenManageTests
{
    private static async Task<(HttpClient Session, Guid Id, string Token)> Setup(TestNode node, string name = "Invoice bot")
    {
        var session = await node.CreateSessionClientAsync();
        var body = await (await session.PostAsJsonAsync("/api/client-tokens", new { name })).Content.ReadFromJsonAsync<JsonElement>();
        return (session, body.GetProperty("id").GetGuid(), body.GetProperty("token").GetString()!);
    }

    private static HttpClient Bearer(TestNode node, string token)
    {
        var client = node.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static Task<HttpResponseMessage> Rename(HttpClient client, Guid id, object body) =>
        client.PatchAsJsonAsync($"/api/client-tokens/{id}", body);

    // L2-061 AC1: renaming keeps the token working under its new name.
    [Fact]
    public async Task Renaming_keeps_the_token_and_changes_the_name_clients_see()
    {
        await using var node = new TestNode();
        var (session, id, token) = await Setup(node);

        var response = await Rename(session, id, new { name = " Billing bot " });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Billing bot", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("name").GetString());
        var me = await Bearer(node, token).GetFromJsonAsync<JsonElement>("/api/client");
        Assert.Equal("Billing bot", me.GetProperty("name").GetString());
        Assert.Contains(node.Services.GetRequiredService<FakeRealtimeNotifier>().Published, s => s.Contains("client-tokens"));
    }

    [Fact]
    public async Task A_rename_follows_the_name_rules()
    {
        await using var node = new TestNode();
        var (session, id, _) = await Setup(node);
        await Setup(node, "Release bot");

        var taken = await Rename(session, id, new { name = "release BOT" });
        Assert.Equal(HttpStatusCode.Conflict, taken.StatusCode);
        Assert.Equal("A client with this name already exists", (await taken.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").GetProperty("name")[0].GetString());

        var empty = await Rename(session, id, new { name = "  " });
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal("Give the client a name.", (await empty.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").GetProperty("name")[0].GetString());

        Assert.Equal(HttpStatusCode.BadRequest, (await Rename(session, id, new { name = new string('a', 65) })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Rename(session, id, new { name = "x", token = "mine" })).StatusCode);

        // Changing only the case of its own name is fine.
        Assert.Equal(HttpStatusCode.OK, (await Rename(session, id, new { name = "INVOICE bot" })).StatusCode);
    }

    // L2-061 AC3: a revoked token fails at once, stays listed as revoked, and its name is free again.
    [Fact]
    public async Task Revoking_refuses_the_token_at_once_and_keeps_it_listed()
    {
        await using var node = new TestNode();
        var (session, id, token) = await Setup(node);
        var time = node.Services.GetRequiredService<FakeTimeProvider>();
        Assert.Equal(HttpStatusCode.OK, (await Bearer(node, token).GetAsync("/api/client")).StatusCode);

        var response = await session.DeleteAsync($"/api/client-tokens/{id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var revokedAt = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("revokedAt").GetDateTimeOffset();
        Assert.Equal(time.GetUtcNow().ToUnixTimeMilliseconds(), revokedAt.ToUnixTimeMilliseconds());

        time.Advance(TimeSpan.FromSeconds(1));
        var refused = await Bearer(node, token).GetAsync("/api/client");
        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
        Assert.Equal("Bearer realm=\"tutti\", error=\"invalid_token\"", refused.Headers.WwwAuthenticate.ToString());

        var list = await session.GetFromJsonAsync<JsonElement>("/api/client-tokens");
        var item = Assert.Single(list.EnumerateArray());
        Assert.Equal(revokedAt, item.GetProperty("revokedAt").GetDateTimeOffset());
        Assert.Equal(HttpStatusCode.Created, (await session.PostAsJsonAsync("/api/client-tokens", new { name = "Invoice bot" })).StatusCode);
    }

    [Fact]
    public async Task Revoking_twice_keeps_the_first_date()
    {
        await using var node = new TestNode();
        var (session, id, _) = await Setup(node);
        var first = (await (await session.DeleteAsync($"/api/client-tokens/{id}")).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("revokedAt").GetString();
        node.Services.GetRequiredService<FakeTimeProvider>().Advance(TimeSpan.FromMinutes(5));

        var again = await session.DeleteAsync($"/api/client-tokens/{id}");

        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal(first, (await again.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("revokedAt").GetString());
    }

    // L2-061 AC5: unknown tokens, client requests and revoked tokens.
    [Fact]
    public async Task Unknown_tokens_get_404()
    {
        await using var node = new TestNode();
        var session = await node.CreateSessionClientAsync();
        var id = Guid.NewGuid();

        Assert.Equal(HttpStatusCode.NotFound, (await Rename(session, id, new { name = "Billing bot" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await session.DeleteAsync($"/api/client-tokens/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await session.DeleteAsync("/api/client-tokens/not-a-guid")).StatusCode);
    }

    [Fact]
    public async Task A_client_token_cannot_rename_or_revoke()
    {
        await using var node = new TestNode();
        var (_, id, token) = await Setup(node);
        var bearer = Bearer(node, token);

        Assert.Equal(HttpStatusCode.Forbidden, (await Rename(bearer, id, new { name = "Mine now" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await bearer.DeleteAsync($"/api/client-tokens/{id}")).StatusCode);
        Assert.Equal("Invoice bot", (await bearer.GetFromJsonAsync<JsonElement>("/api/client")).GetProperty("name").GetString());
    }

    [Fact]
    public async Task A_revoked_token_cannot_be_renamed()
    {
        await using var node = new TestNode();
        var (session, id, _) = await Setup(node);
        await session.DeleteAsync($"/api/client-tokens/{id}");

        var response = await Rename(session, id, new { name = "Billing bot" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("This token was revoked. It can't be changed.", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString());
    }

    // Owner routes need the UI session and its CSRF token.
    [Fact]
    public async Task Renaming_and_revoking_need_the_csrf_token()
    {
        await using var node = new TestNode();
        var (session, id, _) = await Setup(node);
        session.DefaultRequestHeaders.Remove("X-CSRF-Token");

        Assert.Equal(HttpStatusCode.Forbidden, (await Rename(session, id, new { name = "Billing bot" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await session.DeleteAsync($"/api/client-tokens/{id}")).StatusCode);
    }
}

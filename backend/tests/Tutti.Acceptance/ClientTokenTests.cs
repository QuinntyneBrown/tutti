// Traces to: L2-059
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;

namespace Tutti.Acceptance;

/// <summary>Creating and listing client tokens, the owner routes of L2-059.</summary>
public class ClientTokenTests
{
    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    private static Task<HttpResponseMessage> Create(HttpClient client, string name) =>
        client.PostAsJsonAsync("/api/client-tokens", new { name });

    // L2-059 AC1: no tokens yet: the list is empty.
    [Fact]
    public async Task A_new_computer_has_no_client_tokens()
    {
        await using var node = new TestNode();
        var client = await node.CreateSessionClientAsync();

        var response = await client.GetAsync("/api/client-tokens");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, (await Json(response)).GetArrayLength());
    }

    // L2-059 AC2: creating "Invoice bot" returns the whole token once; the list shows its name and prefix, never the token.
    [Fact]
    public async Task Creating_a_token_returns_it_once_and_lists_it_without_the_secret()
    {
        await using var node = new TestNode();
        var client = await node.CreateSessionClientAsync();

        var created = await Create(client, "  Invoice bot ");

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var body = await Json(created);
        var token = body.GetProperty("token").GetString()!;
        Assert.Matches(new Regex("^tutti_[A-Za-z0-9_-]{43}$"), token);
        Assert.Equal("Invoice bot", body.GetProperty("name").GetString());
        var id = body.GetProperty("id").GetGuid();
        Assert.Equal($"/api/client-tokens/{id}", created.Headers.Location?.OriginalString);

        var list = await Json(await client.GetAsync("/api/client-tokens"));
        var item = Assert.Single(list.EnumerateArray());
        Assert.Equal(id, item.GetProperty("id").GetGuid());
        Assert.Equal("Invoice bot", item.GetProperty("name").GetString());
        Assert.Equal(token["tutti_".Length..("tutti_".Length + 4)], item.GetProperty("prefix").GetString());
        Assert.True(item.TryGetProperty("createdAt", out _));
        Assert.False(item.TryGetProperty("lastUsedAt", out _)); // null fields are left out, as elsewhere in the API
        Assert.False(item.TryGetProperty("revokedAt", out _));
        Assert.Equal(0, item.GetProperty("allowedOrigins").GetArrayLength());
        Assert.False(item.TryGetProperty("token", out _));
        Assert.False(item.TryGetProperty("hash", out _));
    }

    // L2-059: two tokens are never the same.
    [Fact]
    public async Task Every_token_is_different()
    {
        await using var node = new TestNode();
        var client = await node.CreateSessionClientAsync();

        var first = (await Json(await Create(client, "One"))).GetProperty("token").GetString();
        var second = (await Json(await Create(client, "Two"))).GetProperty("token").GetString();

        Assert.NotEqual(first, second);
    }

    // L2-059 AC3: names are unique among active tokens, ignoring case, and 1-64 characters.
    [Fact]
    public async Task A_name_already_used_by_an_active_token_is_refused()
    {
        await using var node = new TestNode();
        var client = await node.CreateSessionClientAsync();
        await Create(client, "Invoice bot");

        var response = await Create(client, "invoice BOT");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await Json(response);
        Assert.Equal("A client with this name already exists", problem.GetProperty("errors").GetProperty("name")[0].GetString());
        Assert.Single((await Json(await client.GetAsync("/api/client-tokens"))).EnumerateArray());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task An_empty_name_is_refused(string name)
    {
        await using var node = new TestNode();
        var client = await node.CreateSessionClientAsync();

        var response = await Create(client, name);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Give the client a name.", (await Json(response)).GetProperty("errors").GetProperty("name")[0].GetString());
    }

    [Fact]
    public async Task A_name_of_65_characters_is_refused_and_no_token_is_made()
    {
        await using var node = new TestNode();
        var client = await node.CreateSessionClientAsync();

        var response = await Create(client, new string('a', 65));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, (await Json(await client.GetAsync("/api/client-tokens"))).GetArrayLength());
    }

    [Fact]
    public async Task Unknown_properties_are_refused()
    {
        await using var node = new TestNode();
        var client = await node.CreateSessionClientAsync();

        var response = await client.PostAsJsonAsync("/api/client-tokens", new { name = "Bot", token = "tutti_mine" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // L2-059 AC4: the token is in none of the database, the logs, the ledger and the list.
    [Fact]
    public async Task The_token_is_never_stored_logged_or_listed()
    {
        string token, dataDirectory;
        await using (var node = new TestNode())
        {
            dataDirectory = node.DataDirectory;
            var client = await node.CreateSessionClientAsync();
            token = (await Json(await Create(client, "Invoice bot"))).GetProperty("token").GetString()!;

            var list = await (await client.GetAsync("/api/client-tokens")).Content.ReadAsStringAsync();
            Assert.DoesNotContain(token, list);
            Assert.DoesNotContain(node.Logs.Messages, m => m.Contains(token));
            var ledger = node.Services.GetRequiredService<LedgerStore>();
            Assert.Equal(0, ledger.CountEvents());
        }

        foreach (var file in Directory.EnumerateFiles(dataDirectory, "*", SearchOption.AllDirectories))
        {
            var bytes = await File.ReadAllBytesAsync(file);
            Assert.False(Contains(bytes, Encoding.UTF8.GetBytes(token)), $"{Path.GetFileName(file)} holds the token");
            Assert.False(Contains(bytes, Encoding.UTF8.GetBytes(token["tutti_".Length..])), $"{Path.GetFileName(file)} holds the token");
        }
    }

    // L2-059 AC5: a request that carries a client token cannot manage tokens.
    [Fact]
    public async Task A_request_with_a_client_token_cannot_list_or_create_tokens()
    {
        await using var node = new TestNode();
        var session = await node.CreateSessionClientAsync();
        var token = (await Json(await Create(session, "Invoice bot"))).GetProperty("token").GetString()!;
        var bearer = node.CreateClient();
        bearer.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

        Assert.Equal(HttpStatusCode.Forbidden, (await bearer.GetAsync("/api/client-tokens")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Create(bearer, "Sneaky")).StatusCode);

        // Even with the owner's session cookies, an Authorization header makes it a client request.
        session.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        Assert.Equal(HttpStatusCode.Forbidden, (await session.GetAsync("/api/client-tokens")).StatusCode);
    }

    // Owner routes need the UI session: a bare request gets no list.
    [Fact]
    public async Task Listing_tokens_needs_the_owner_session()
    {
        await using var node = new TestNode();

        var response = await node.CreateClient().GetAsync("/api/client-tokens");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // L2-059 AC6: at most 50 active tokens.
    [Fact]
    public async Task The_fifty_first_active_token_is_refused()
    {
        await using var node = new TestNode();
        var client = await node.CreateSessionClientAsync();
        for (var i = 1; i <= 50; i++)
            Assert.Equal(HttpStatusCode.Created, (await Create(client, $"Client {i}")).StatusCode);

        var response = await Create(client, "Client 51");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("This computer already has 50 client tokens. Revoke one first.", (await Json(response)).GetProperty("detail").GetString());
    }

    // L2-059: tokens are kept across a restart of the node.
    [Fact]
    public async Task Tokens_survive_a_restart()
    {
        var data = TestNode.NewDataDirectory();
        await using (var node = TestNode.WithData(data))
            await Create(await node.CreateSessionClientAsync(), "Invoice bot");

        await using var again = TestNode.WithData(data);
        var list = await Json(await (await again.CreateSessionClientAsync()).GetAsync("/api/client-tokens"));
        Assert.Equal("Invoice bot", Assert.Single(list.EnumerateArray()).GetProperty("name").GetString());
    }

    private static bool Contains(byte[] haystack, byte[] needle) =>
        haystack.AsSpan().IndexOf(needle) >= 0;
}

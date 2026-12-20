// Traces to: L2-004
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Mesh;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class CreateFactoryTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly SimulatedNetwork _network;
    private readonly List<TestNode> _nodes = [];

    public CreateFactoryTests() => _network = new SimulatedNetwork(_time, seed: 4);

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes) await node.DisposeAsync();
    }

    private TestNode Node(string name, TestNode? node = null)
    {
        node ??= new TestNode();
        node.OnNetwork(_network, _time, name);
        _nodes.Add(node);
        return node;
    }

    private static async Task<HttpResponseMessage> Create(TestNode node, object body)
    {
        var client = await node.CreateSessionClientAsync();
        return await client.PostAsJsonAsync("/api/factory", body);
    }

    private static byte[] SecretOf(TestNode node) => Assert.Single(node.Secrets.FactorySecrets).Value;

    private async Task Advance(TimeSpan total)
    {
        for (var moved = TimeSpan.Zero; moved < total; moved += TimeSpan.FromMilliseconds(50))
        {
            _time.Advance(TimeSpan.FromMilliseconds(50));
            await Task.Delay(2);
        }
    }

    // L2-004 AC1: creating a factory answers 201 with its ID and name, and the node announces itself in it.
    [Fact]
    public async Task Creating_a_factory_returns_it_and_the_node_announces_in_it()
    {
        var sniffer = _network.Join("sniffer");
        var node = Node("a");

        var response = await Create(node, new { name = "Studio" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("/api/factory", response.Headers.Location?.OriginalString);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var factoryId = body.GetProperty("factoryId").GetGuid();
        Assert.Equal("Studio", body.GetProperty("name").GetString());

        var secret = SecretOf(node);
        Assert.Equal(FactoryService.DeriveId(secret), factoryId);
        var expected = new byte[16];
        HKDF.DeriveKey(HashAlgorithmName.SHA256, secret, expected, salt: [], info: "tutti-factory-id"u8);
        Assert.Equal(new Guid(expected), factoryId);

        var current = await (await node.CreateSessionClientAsync()).GetFromJsonAsync<JsonElement>("/api/factory");
        Assert.Equal(factoryId, current.GetProperty("factoryId").GetGuid());

        // The node announces itself, encrypted with the new factory's key.
        var codec = new EnvelopeCodec(MeshKey.Derive(secret));
        using var stop = new CancellationTokenSource();
        var announced = new TaskCompletionSource<EnvelopeHeader>();
        _ = Task.Run(async () =>
        {
            await foreach (var d in sniffer.ReceiveAllAsync(stop.Token))
            {
                var opened = codec.Open(d.Payload.Span);
                if (opened.Accepted && opened.Message is Announce) announced.TrySetResult(opened.Header!.Value);
            }
        });
        await Advance(TimeSpan.FromSeconds(3));
        var header = await announced.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(factoryId, header.FactoryId);
        stop.Cancel();
    }

    // L2-004 AC2: an empty, too long or blank name is refused, naming the field, and nothing is created.
    [Theory]
    [InlineData("{\"name\":\"\"}")]
    [InlineData("{\"name\":\"   \"}")]
    [InlineData("{\"name\":\"xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx\"}")] // 65 characters
    [InlineData("{}")]
    [InlineData("{\"name\":42}")]
    public async Task An_invalid_name_is_refused_and_nothing_is_created(string json)
    {
        var node = Node("a");
        var client = await node.CreateSessionClientAsync();

        var response = await client.PostAsync("/api/factory", new StringContent(json, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty("name", out _));
        Assert.Empty(node.Secrets.FactorySecrets);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/factory")).StatusCode);
        Assert.Null(node.Services.GetRequiredService<CurrentFactory>().Membership);
    }

    // L2-004: a 64-character name is the longest allowed, and surrounding spaces are trimmed.
    [Fact]
    public async Task A_sixty_four_character_name_is_accepted_and_trimmed()
    {
        var name = new string('n', 64);
        var response = await Create(Node("a"), new { name = $"  {name} " });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(name, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("name").GetString());
    }

    // L2-004 AC3: a node already in a factory gets 409.
    [Fact]
    public async Task A_node_already_in_a_factory_gets_a_conflict()
    {
        var node = Node("a");
        Assert.Equal(HttpStatusCode.Created, (await Create(node, new { name = "Studio" })).StatusCode);

        var second = await Create(node, new { name = "Other" });

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Single(node.Secrets.FactorySecrets);
    }

    // L2-004 AC4: the secret is not in the database, the logs or the configuration, in raw, hex or base64 form.
    [Fact]
    public async Task The_secret_is_not_in_the_database_logs_or_configuration()
    {
        var node = Node("a");
        Assert.Equal(HttpStatusCode.Created, (await Create(node, new { name = "Studio" })).StatusCode);
        await Advance(TimeSpan.FromSeconds(3)); // let presence run and log
        var secret = SecretOf(node);
        var forms = new[]
        {
            secret,
            Encoding.UTF8.GetBytes(Convert.ToHexString(secret)),
            Encoding.UTF8.GetBytes(Convert.ToHexString(secret).ToLowerInvariant()),
            Encoding.UTF8.GetBytes(Convert.ToBase64String(secret)),
            Encoding.UTF8.GetBytes(Convert.ToBase64String(secret).TrimEnd('=').Replace('+', '-').Replace('/', '_')),
        };
        await node.DisposeAsync(); // stop the node; the files are read with sharing, as the connection pool may hold them

        var files = Directory.EnumerateFiles(node.DataDirectory, "*", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(AppContext.BaseDirectory, "appsettings*.json"))
            .Concat(Directory.EnumerateFiles(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../src/Tutti.Node")), "appsettings*.json"))
            .ToList();
        Assert.Contains(files, f => f.EndsWith("tutti.db"));
        foreach (var file in files)
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var copy = new MemoryStream();
            stream.CopyTo(copy);
            var bytes = copy.ToArray();
            foreach (var form in forms) Assert.True(bytes.AsSpan().IndexOf(form) < 0, $"secret found in {file}");
        }

        var logs = Encoding.UTF8.GetBytes(string.Join("\n", node.Logs.Messages));
        Assert.NotEmpty(node.Logs.Messages);
        foreach (var form in forms) Assert.True(logs.AsSpan().IndexOf(form) < 0, "secret found in the logs");
    }

    // L2-004 AC5: two factories have different 32-byte secrets.
    [Fact]
    public async Task Two_factories_have_different_32_byte_secrets()
    {
        var a = Node("a");
        var b = Node("b");
        Assert.Equal(HttpStatusCode.Created, (await Create(a, new { name = "One" })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Create(b, new { name = "Two" })).StatusCode);

        var (sa, sb) = (SecretOf(a), SecretOf(b));
        Assert.Equal(32, sa.Length);
        Assert.Equal(32, sb.Length);
        Assert.NotEqual(sa, sb);
    }

    // L2-004: after a restart the node reads the secret back and rejoins; without the secret it stays out.
    [Fact]
    public async Task A_restarted_node_rejoins_its_factory_only_when_the_secret_is_there()
    {
        var secrets = new FakeSecretStore();
        var first = Node("a", new TestNode().WithSecrets(secrets));
        var created = await (await Create(first, new { name = "Studio" })).Content.ReadFromJsonAsync<JsonElement>();
        var data = first.DataDirectory;
        await first.DisposeAsync();

        var restarted = Node("a2", TestNode.WithData(data).WithSecrets(secrets));
        _ = restarted.Server;
        await TestNode.Eventually(() => restarted.Services.GetRequiredService<CurrentFactory>().Membership is not null);
        var membership = restarted.Services.GetRequiredService<CurrentFactory>().Membership!;
        Assert.Equal(created.GetProperty("factoryId").GetGuid(), membership.FactoryId);
        Assert.Equal("Studio", membership.Name);
        await restarted.DisposeAsync();

        secrets.Secrets.Clear();
        var withoutSecret = Node("a3", TestNode.WithData(data).WithSecrets(secrets));
        _ = withoutSecret.Server;
        await TestNode.Eventually(() => withoutSecret.Logs.Messages.Any(m => m.Contains("secret") && m.Contains("missing")));
        Assert.Null(withoutSecret.Services.GetRequiredService<CurrentFactory>().Membership);
    }

    // L2-004 AC6 (091): a node whose secret is missing after a restart is out of the factory, and can join it again or create another.
    [Fact]
    public async Task A_node_that_lost_its_secret_can_join_again_or_create_a_factory()
    {
        var secrets = new FakeSecretStore();
        var first = Node("a", new TestNode().WithSecrets(secrets));
        await Create(first, new { name = "Studio" });
        var secret = SecretOf(first);
        var data = first.DataDirectory;
        await first.DisposeAsync();

        secrets.Secrets.Clear();
        var restarted = Node("a2", TestNode.WithData(data).WithSecrets(secrets));
        _ = restarted.Server;
        await TestNode.Eventually(() => restarted.Logs.Messages.Any(m => m.Contains("secret") && m.Contains("missing")));
        var client = await restarted.CreateSessionClientAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/factory")).StatusCode);

        var joined = await client.PostAsJsonAsync("/api/factory/join", new { joinCode = JoinCode.Encode("Studio", secret) });
        Assert.Equal(HttpStatusCode.OK, joined.StatusCode);
        Assert.Equal(FactoryService.DeriveId(secret), restarted.Services.GetRequiredService<CurrentFactory>().Membership!.FactoryId);
        await restarted.DisposeAsync();

        secrets.Secrets.Clear();
        var again = Node("a3", TestNode.WithData(data).WithSecrets(secrets));
        _ = again.Server;
        await TestNode.Eventually(() => again.Logs.Messages.Any(m => m.Contains("secret") && m.Contains("missing")));
        Assert.Equal(HttpStatusCode.Created, (await Create(again, new { name = "Workshop" })).StatusCode);
    }

    // L2-004: when the credential store fails, the answer is 503 and no factory is created.
    [Fact]
    public async Task A_failing_credential_store_creates_nothing()
    {
        var secrets = new FakeSecretStore { FailWrites = true };
        var node = Node("a", new TestNode().WithSecrets(secrets));

        var response = await Create(node, new { name = "Studio" });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Null(node.Services.GetRequiredService<CurrentFactory>().Membership);
        Assert.Equal(HttpStatusCode.NotFound, (await (await node.CreateSessionClientAsync()).GetAsync("/api/factory")).StatusCode);
    }
}

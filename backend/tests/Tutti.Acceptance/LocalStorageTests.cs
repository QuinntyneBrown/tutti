// Traces to: L2-018, L2-057
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Tutti.Acceptance.Support;

namespace Tutti.Acceptance;

public class LocalStorageTests
{
    private sealed record NodeInfo(Guid NodeId, string Name);

    // L2-057 AC5. The host has released the last SQLite handle before test cleanup starts.
    [Fact]
    public async Task Disposing_the_node_releases_its_database_files()
    {
        var data = TestNode.NewDataDirectory();
        await using (var node = TestNode.WithData(data))
            (await node.CreateClient().GetAsync("/api/health")).EnsureSuccessStatusCode();

        using (File.Open(Path.Combine(data, "tutti.db"), FileMode.Open, FileAccess.Read, FileShare.None)) { }
        Directory.Delete(data, recursive: true);
    }

    // L2-018 AC2: the node keeps its ID and name across restarts.
    [Fact]
    public async Task Restart_keeps_node_id_and_name()
    {
        var data = TestNode.NewDataDirectory();

        NodeInfo first;
        await using (var node = TestNode.WithData(data))
            first = (await node.CreateClient().GetFromJsonAsync<NodeInfo>("/api/node"))!;

        NodeInfo second;
        await using (var node = TestNode.WithData(data))
            second = (await node.CreateClient().GetFromJsonAsync<NodeInfo>("/api/node"))!;

        Assert.NotEqual(Guid.Empty, first.NodeId);
        Assert.Equal(4, first.NodeId.ToByteArray()[7] >> 4); // UUID version 4
        Assert.Equal(Environment.MachineName, first.Name);
        Assert.Equal(first, second);
    }

    [Fact]
    public async Task Database_is_created_in_the_data_folder_in_wal_mode()
    {
        await using var node = new TestNode();
        var health = await node.CreateClient().GetFromJsonAsync<JsonElement>("/api/health");

        Assert.Equal("healthy", health.GetProperty("storage").GetProperty("status").GetString());
        Assert.True(File.Exists(Path.Combine(node.DataDirectory, "tutti.db")));
        Assert.True(File.Exists(Path.Combine(node.DataDirectory, "tutti.db-wal")));
    }

    // L2-018 AC3: a database that cannot be opened is reported, logged with its path, and the API stays up.
    [Fact]
    public async Task Unopenable_database_reports_storage_unhealthy()
    {
        var data = TestNode.NewDataDirectory();
        var dbPath = Path.Combine(data, "tutti.db");
        await File.WriteAllTextAsync(dbPath, new string('x', 4096)); // not a SQLite file

        await using var node = TestNode.WithData(data);
        var response = await node.CreateClient().GetAsync("/api/health");
        var health = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("unhealthy", health.GetProperty("status").GetString());
        Assert.Equal("unhealthy", health.GetProperty("storage").GetProperty("status").GetString());
        Assert.Contains(node.Logs.Messages, m => m.StartsWith("Error:") && m.Contains(dbPath));
        Assert.Equal(HttpStatusCode.OK, (await node.CreateClient().GetAsync("/api/ping")).StatusCode);
    }
}

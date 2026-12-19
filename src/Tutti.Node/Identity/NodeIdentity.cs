using Tutti.Node.Storage;

namespace Tutti.Node.Identity;

/// <summary>This node's stable identity: a UUID v4 and a human-readable name (L2-018 AC2).</summary>
public sealed record NodeIdentity(Guid NodeId, string Name);

public sealed class NodeIdentityStore(NodeDatabase database)
{
    /// <summary>Returns the stored identity, creating it on first start with the computer's name.</summary>
    public NodeIdentity LoadOrCreate()
    {
        using var connection = database.Open();
        using (var read = connection.CreateCommand())
        {
            read.CommandText = "SELECT node_id, name FROM node_identity WHERE singleton = 1;";
            using var reader = read.ExecuteReader();
            if (reader.Read()) return new NodeIdentity(Guid.Parse(reader.GetString(0)), reader.GetString(1));
        }

        var identity = new NodeIdentity(Guid.NewGuid(), Environment.MachineName);
        using var insert = connection.CreateCommand();
        insert.CommandText = "INSERT INTO node_identity (singleton, node_id, name) VALUES (1, $id, $name);";
        insert.Parameters.AddWithValue("$id", identity.NodeId.ToString());
        insert.Parameters.AddWithValue("$name", identity.Name);
        insert.ExecuteNonQuery();
        return identity;
    }
}

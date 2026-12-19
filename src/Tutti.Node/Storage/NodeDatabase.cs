using Microsoft.Data.Sqlite;

namespace Tutti.Node.Storage;

/// <summary>
/// The node's SQLite database in WAL mode with full synchronous writes, so a committed
/// write is on disk before the node acts on it (L2-018). Migrations run on open.
/// </summary>
public sealed class NodeDatabase(IAppDataPaths paths)
{
    private readonly string _connectionString = new SqliteConnectionStringBuilder
    {
        DataSource = paths.DatabasePath,
        Mode = SqliteOpenMode.ReadWriteCreate,
        Pooling = true,
    }.ToString();

    public string Path => paths.DatabasePath;

    /// <summary>Ordered schema migrations; index + 1 is the schema version stored in <c>PRAGMA user_version</c>.</summary>
    private static readonly string[] Migrations =
    [
        """
        CREATE TABLE node_identity (
            singleton INTEGER PRIMARY KEY CHECK (singleton = 1),
            node_id   TEXT NOT NULL,
            name      TEXT NOT NULL
        );
        """,
    ];

    public SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        Execute(connection, "PRAGMA synchronous = FULL; PRAGMA foreign_keys = ON; PRAGMA busy_timeout = 5000;");
        return connection;
    }

    /// <summary>Creates the folder and file, switches to WAL and applies pending migrations.</summary>
    public void Initialize()
    {
        Directory.CreateDirectory(paths.DataDirectory);
        using var connection = Open();
        Execute(connection, "PRAGMA journal_mode = WAL;");
        var version = Convert.ToInt32(Scalar(connection, "PRAGMA user_version;"));
        for (var i = version; i < Migrations.Length; i++)
        {
            using var tx = connection.BeginTransaction();
            Execute(connection, Migrations[i], tx);
            Execute(connection, $"PRAGMA user_version = {i + 1};", tx);
            tx.Commit();
        }
    }

    public static void Execute(SqliteConnection connection, string sql, SqliteTransaction? tx = null)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Transaction = tx;
        command.ExecuteNonQuery();
    }

    public static object? Scalar(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }
}

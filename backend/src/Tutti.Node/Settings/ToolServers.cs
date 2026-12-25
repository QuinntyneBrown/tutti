using System.Text;
using Tutti.Node.Storage;
using Tutti.Node.Tools;

namespace Tutti.Node.Settings;

/// <summary>A tool server that jobs may use. The target is a program with its arguments, or an address.</summary>
public sealed record ToolServer(string Name, string Target, string? SignIn, int? Tools = null)
{
    public string Key => JobAccess.Key(Name);
}

/// <summary>The tool servers this computer offers to jobs (L2-290).</summary>
public sealed class ToolServers
{
    public const int MaxTarget = 2000;
    private readonly Lock _gate = new();
    private readonly NodeDatabase database;
    private readonly AccessRoom room;
    private readonly SignIns signIns;
    private IReadOnlyList<ToolServer>? _servers;
    private (string Target, string? SignIn, int Tools)? _tested;

    public ToolServers(NodeDatabase database, AccessRoom room, SignIns signIns)
    {
        (this.database, this.room, this.signIns) = (database, room, signIns);
        signIns.Changed += () => { lock (_gate) _servers = null; }; // a sign-in can have a new name
    }

    public event Action? Changed;

    public IReadOnlyList<ToolServer> All { get { lock (_gate) return _servers ??= Load(); } }

    public IEnumerable<string> Capabilities => All.Select(s => JobAccess.ToolServer + s.Key);

    private List<ToolServer> Load()
    {
        using var db = database.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT name, target, sign_in, tools FROM tool_servers ORDER BY key;";
        using var reader = cmd.ExecuteReader();
        var found = new List<ToolServer>();
        while (reader.Read()) found.Add(new(reader.GetString(0), reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetString(2), reader.IsDBNull(3) ? null : reader.GetInt32(3)));
        room.Use(JobAccess.ToolServer, found.Select(s => JobAccess.ToolServer + s.Key));
        return found;
    }

    public ToolServer Save(ToolServer server, string? replaces)
    {
        if (!JobAccess.IsName(server.Name)) throw new SignInException(JobAccess.NameRule, "name");
        Parse(server.Target);
        server = server with { Target = server.Target.Trim(), SignIn = server.SignIn is { } s0 ? JobAccess.Key(s0) : null };
        lock (_gate)
        {
            var old = JobAccess.Key(replaces ?? server.Name);
            if (server.SignIn is { } wanted && signIns.All.All(s => s.Key != wanted)) throw new SignInException("Choose a sign-in from the list.", "signIn");
            if (server.Key != old && All.Any(s => s.Key == server.Key)) throw new SignInException("Another tool server has this name.", "name");
            var others = All.Where(s => s.Key != old && s.Key != server.Key).ToArray();
            if (others.Length >= JobAccess.MaxNames) throw new SignInException($"Use at most {JobAccess.MaxNames} tool servers.", "name");
            if (!room.Fits(JobAccess.ToolServer, others.Append(server).Select(s => JobAccess.ToolServer + s.Key))) throw new SignInException(AccessRoom.Full, "name");
            using var db = database.Open();
            using var tx = db.BeginTransaction();
            using var cmd = db.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                DELETE FROM tool_servers WHERE key IN ($key, $old);
                INSERT INTO tool_servers (key, name, target, sign_in, tools) VALUES ($key, $name, $target, $signIn, $tools);
                """;
            cmd.Parameters.AddWithValue("$key", server.Key);
            cmd.Parameters.AddWithValue("$old", old);
            cmd.Parameters.AddWithValue("$name", server.Name);
            cmd.Parameters.AddWithValue("$target", server.Target);
            cmd.Parameters.AddWithValue("$signIn", (object?)server.SignIn ?? DBNull.Value);
            var before = All.FirstOrDefault(s => s.Key == old && s.Target == server.Target && s.SignIn == server.SignIn)?.Tools;
            cmd.Parameters.AddWithValue("$tools", (object?)(_tested is { } t && t.Target == server.Target && t.SignIn == server.SignIn ? t.Tools : before) ?? DBNull.Value);
            cmd.ExecuteNonQuery();
            tx.Commit();
            _servers = Load();
        }
        Changed?.Invoke();
        return All.Single(s => s.Key == server.Key);
    }

    /// <summary>Remembers what a connection test found, until the owner saves the server.</summary>
    public void Tested(ToolServer server, int tools) { lock (_gate) _tested = (server.Target.Trim(), server.SignIn is { } s ? JobAccess.Key(s) : null, tools); }

    public bool Remove(string name)
    {
        lock (_gate)
        {
            using var db = database.Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = "DELETE FROM tool_servers WHERE key = $key;";
            cmd.Parameters.AddWithValue("$key", JobAccess.Key(name));
            if (cmd.ExecuteNonQuery() == 0) return false;
            _servers = Load();
        }
        Changed?.Invoke();
        return true;
    }

    /// <summary>Reads the sign-in and gives everything needed to connect. <paramref name="job"/> is noted as its user.</summary>
    public async Task<ToolTarget> TargetAsync(ToolServer server, Ledger.JobState? job, CancellationToken ct)
    {
        var (address, command) = Parse(server.Target);
        IReadOnlyDictionary<string, string> values = new Dictionary<string, string>();
        if (server.SignIn is { } signIn)
            try { values = await signIns.OpenForServerAsync(JobAccess.Key(signIn), server.Name, job, ct); }
            catch (SignInException ex) { throw new ToolServerException(ex.Message); }
        return new(server.Name, address, command, values);
    }

    /// <summary>An <c>https</c> address, <c>http</c> on this computer, or a program with its arguments.</summary>
    public static (Uri? Address, IReadOnlyList<string> Command) Parse(string? target)
    {
        target = target?.Trim() ?? "";
        if (target.Length is 0 or > MaxTarget || target.Any(char.IsControl)) throw new SignInException("Enter a program with its arguments, or an https address.", "target");
        if (target.Contains("://", StringComparison.Ordinal) && !target.Contains(' '))
        {
            if (!Uri.TryCreate(target, UriKind.Absolute, out var address) || address.UserInfo.Length > 0
                || !(address.Scheme == Uri.UriSchemeHttps || address.Scheme == Uri.UriSchemeHttp && address.IsLoopback))
                throw new SignInException("Use an https address without a user name. Only a server on this computer can use http.", "target");
            return (address, []);
        }
        var words = Split(target);
        return words.Count > 0 && words[0].Length > 0 ? (null, words) : throw new SignInException("Close every quotation mark, and start with the program.", "target");
    }

    // Quotation marks keep spaces. A backslash is an ordinary character, as in a Windows path.
    private static List<string> Split(string line)
    {
        var (words, word, quoted, any) = (new List<string>(), new StringBuilder(), false, false);
        foreach (var c in line)
            if (c == '"') (quoted, any) = (!quoted, true);
            else if (c == ' ' && !quoted) { if (any || word.Length > 0) words.Add(word.ToString()); word.Clear(); any = false; }
            else word.Append(c);
        if (quoted) return [];
        if (any || word.Length > 0) words.Add(word.ToString());
        return words;
    }
}

namespace Tutti.Acceptance.Support;

/// <summary>Reads Server-Sent Events from an open response, one block at a time.</summary>
public sealed class SseReader(Stream stream) : IDisposable
{
    private readonly StreamReader _reader = new(stream);

    /// <summary>The <c>id</c> of the last event <see cref="NextAsync"/> returned, if it had one.</summary>
    public string? Id { get; private set; }

    /// <summary>The <c>retry</c> the stream last set, in milliseconds.</summary>
    public int? Retry { get; private set; }

    /// <summary>The next event or comment block: (event name or ":comment", data).</summary>
    public async Task<(string Name, string Data)> NextAsync(int timeoutMs = 5000)
    {
        using var cts = new CancellationTokenSource(timeoutMs);
        string name = "message", data = "";
        string? id = null;
        while (true)
        {
            var line = await _reader.ReadLineAsync(cts.Token) ?? throw new EndOfStreamException();
            if (line.Length == 0)
            {
                if (name != "message" || data.Length > 0)
                {
                    Id = id;
                    return (name, data);
                }
                continue;
            }
            if (line.StartsWith(':')) return (line, "");
            if (line.StartsWith("event: ")) name = line["event: ".Length..];
            else if (line.StartsWith("data: ")) data += line["data: ".Length..];
            else if (line.StartsWith("id: ")) id = line["id: ".Length..];
            else if (line.StartsWith("retry: ")) Retry = int.Parse(line["retry: ".Length..]);
        }
    }

    public void Dispose() => _reader.Dispose();
}

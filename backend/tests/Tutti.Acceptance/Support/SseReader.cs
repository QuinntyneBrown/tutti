namespace Tutti.Acceptance.Support;

/// <summary>Reads Server-Sent Events from an open response, one block at a time.</summary>
public sealed class SseReader(Stream stream) : IDisposable
{
    private readonly StreamReader _reader = new(stream);

    /// <summary>The next event or comment block: (event name or ":comment", data).</summary>
    public async Task<(string Name, string Data)> NextAsync(int timeoutMs = 5000)
    {
        using var cts = new CancellationTokenSource(timeoutMs);
        string name = "message", data = "";
        while (true)
        {
            var line = await _reader.ReadLineAsync(cts.Token) ?? throw new EndOfStreamException();
            if (line.Length == 0)
            {
                if (name != "message" || data.Length > 0) return (name, data);
                continue;
            }
            if (line.StartsWith(':')) return (line, "");
            if (line.StartsWith("event: ")) name = line["event: ".Length..];
            else if (line.StartsWith("data: ")) data += line["data: ".Length..];
        }
    }

    public void Dispose() => _reader.Dispose();
}

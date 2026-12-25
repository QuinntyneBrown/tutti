using System.Net;
using Tutti.Node.Clients;
using Tutti.Node.Seams;

namespace Tutti.Node.Callbacks;

/// <summary>What one try of a callback came to: in words, and whether it arrived, was sent at all, or must not be tried again.</summary>
public sealed record CallbackTry(string Result, bool Final = false, bool Sent = false, int? Status = null, int? Ms = null, bool Delivered = false);

/// <summary>
/// Sends one callback, for a job (L2-073) or a workflow run (L2-285). It checks that the client's token stands and that
/// the address still is on this computer or the home network, signs the body and posts it.
/// </summary>
public sealed class CallbackSender(ClientTokenStore tokens, IHostResolver resolver, ICallbackTransport transport, TimeProvider time,
    IConfiguration configuration)
{
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(10);

    /// <summary>How long a callback waits for an answer: <c>Tutti:Callbacks:Timeout</c>, 10 s unless a test sets it.</summary>
    private TimeSpan Timeout => configuration.GetValue<TimeSpan?>("Tutti:Callbacks:Timeout") ?? DefaultTimeout;

    public async Task<CallbackTry> SendAsync(string address, Guid? clientId, string secret, Guid deliveryId, byte[] body, CancellationToken ct)
    {
        var url = new Uri(address);
        if (clientId is { } client && tokens.Get(client) is not { Revoked: false })
            return new("Not sent: the client's token was revoked", Final: true);
        var host = url.IdnHost.Trim('[', ']');
        IReadOnlyList<IPAddress> addresses = IPAddress.TryParse(host, out var literal) ? [literal]
            : host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ? [IPAddress.Loopback]
            : await resolver.ResolveAsync(host, ct);
        // The name may come back (a receiver that is starting up), so it is tried again.
        if (addresses.Count == 0) return new($"Not sent: {host} was not found");
        // Checked again as it is sent: a .local name may point anywhere by now (L2-073 AC4).
        if (addresses.FirstOrDefault(a => !CallbackAddress.IsLocal(a)) is { } outside)
            return new($"Not sent: {host} is at {outside}, which is not on this computer or the home network", Final: true);

        var headers = new Dictionary<string, string>
        {
            // The same on every try, so the client can drop repeats; t and the signature are fresh (L2-074 AC5).
            [CallbackDispatcher.DeliveryHeader] = deliveryId.ToString(),
            [CallbackDispatcher.SignatureHeader] = CallbackDispatcher.Signature(secret, time.GetUtcNow().ToUnixTimeSeconds(), body),
        };
        var timeout = Timeout;
        var answer = await transport.PostAsync(new CallbackPost(url, addresses[0], body, headers, timeout), ct);
        return new(CallbackDispatcher.Describe(answer, timeout), Final: answer.Status == StatusCodes.Status410Gone, Sent: true,
            answer.Status, (int)answer.Elapsed.TotalMilliseconds, answer.Status is >= 200 and < 300);
    }
}

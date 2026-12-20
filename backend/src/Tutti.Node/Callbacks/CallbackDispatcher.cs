using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Tutti.Node.Clients;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;

namespace Tutti.Node.Callbacks;

/// <summary>
/// Sends a job's signed callback when it ends (L2-073), from the computer that took the job, the only one with its
/// secret. It watches the ledger, local and replicated changes alike, for a finished job whose callback is still
/// waiting. Before sending it checks that the client's token stands and that the name still resolves to this
/// computer or the home network, then posts <c>{ type, jobId, status, result, occurredAt }</c> with
/// <c>Tutti-Delivery</c> and <c>Tutti-Signature: t=…,v1=…</c>. Each attempt and the new state go to the ledger, so
/// every computer shows them. One try for now; retries arrive with L2-074.
/// </summary>
public sealed class CallbackDispatcher(LedgerStore store, LocalLedger ledger, CallbackSecrets secrets, ClientTokenStore tokens, IHostResolver resolver,
    ICallbackTransport transport, TimeProvider time, IConfiguration configuration, ILogger<CallbackDispatcher> logger) : BackgroundService
{
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(10);
    public const string SignatureHeader = "Tutti-Signature";
    public const string DeliveryHeader = "Tutti-Delivery";

    private readonly ConcurrentDictionary<Guid, Task> _sending = new();
    private CancellationToken _stopping;

    /// <summary>How long a callback waits for an answer: <c>Tutti:Callbacks:Timeout</c>, 10 s unless a test sets it.</summary>
    private TimeSpan Timeout => configuration.GetValue<TimeSpan?>("Tutti:Callbacks:Timeout") ?? DefaultTimeout;

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        store.JobChanged += OnJobChanged;
        return base.StartAsync(cancellationToken);
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        store.JobChanged -= OnJobChanged;
        await base.StopAsync(cancellationToken);
        await Task.WhenAll(_sending.Values);
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _stopping = stoppingToken;
        // Jobs that ended while the node was stopped.
        foreach (var id in secrets.Jobs())
            if (store.GetJob(id) is { } job) OnJobChanged(job);
        return Task.CompletedTask;
    }

    private static bool IsDue(JobState job) => job.Status.IsTerminal() && job.Callback is { State: JobCallback.Waiting };

    private void OnJobChanged(JobState job)
    {
        if (!IsDue(job) || _stopping.IsCancellationRequested) return;
        // One send at a time per job: changes that arrive while it is under way find it here.
        _sending.GetOrAdd(job.JobId, id => Task.Run(() => SendAsync(id, _stopping), CancellationToken.None));
    }

    private async Task SendAsync(Guid id, CancellationToken ct)
    {
        try
        {
            // Only the computer that took the job has its secret.
            if (store.GetJob(id) is not { } job || !IsDue(job) || secrets.Find(id) is not { } entry) return;
            var url = new Uri(job.Callback!.Url);
            if (job.Client is { } client && tokens.Get(client.Id) is not { Revoked: false })
            {
                Record(job, "Not sent: the client's token was revoked", sent: false);
                return;
            }
            var host = url.IdnHost.Trim('[', ']');
            IReadOnlyList<IPAddress> addresses = IPAddress.TryParse(host, out var literal) ? [literal]
                : host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ? [IPAddress.Loopback]
                : await resolver.ResolveAsync(host, ct);
            if (addresses.Count == 0)
            {
                Record(job, $"Not sent: {host} was not found", sent: false);
                return;
            }
            // Checked again as it is sent: a .local name may point anywhere by now (L2-073 AC4).
            if (addresses.FirstOrDefault(a => !CallbackAddress.IsLocal(a)) is { } outside)
            {
                Record(job, $"Not sent: {host} is at {outside}, which is not on this computer or the home network", sent: false);
                return;
            }

            var body = Body(job);
            var headers = new Dictionary<string, string>
            {
                [DeliveryHeader] = entry.DeliveryId.ToString(),
                [SignatureHeader] = Signature(entry.Secret, time.GetUtcNow().ToUnixTimeSeconds(), body),
            };
            var timeout = Timeout;
            var answer = await transport.PostAsync(new CallbackPost(url, addresses[0], body, headers, timeout), ct);
            var delivered = answer.Status is >= 200 and < 300;
            Record(job, Describe(answer, timeout), sent: true, answer.Status, (int)answer.Elapsed.TotalMilliseconds, delivered);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The node is stopping; the callback is still waiting and goes out at the next start.
        }
        catch (Exception e)
        {
            logger.LogError(e, "The callback for job {JobId} could not be sent", id);
        }
        finally
        {
            _sending.TryRemove(id, out _);
        }
    }

    private void Record(JobState job, string result, bool sent, int? status = null, int? ms = null, bool delivered = false)
    {
        ledger.Record(new CallbackAttempted
        {
            JobId = job.JobId,
            Result = result,
            Status = status,
            DurationMs = ms,
            Delivered = delivered,
            Sent = sent,
            State = delivered ? JobCallback.Sent : JobCallback.Failed,
        });
        if (delivered) logger.LogInformation("Callback for job {JobId} to {Url}: {Result}", job.JobId, job.Callback!.Url, result);
        else logger.LogWarning("Callback for job {JobId} to {Url} failed: {Result}", job.JobId, job.Callback!.Url, result);
    }

    /// <summary>The callback's JSON: the event's type, the job, its status and result, and when it ended.</summary>
    public static byte[] Body(JobState job) => JsonSerializer.SerializeToUtf8Bytes(new
    {
        type = "job." + job.Status.ToString().ToLowerInvariant(),
        jobId = job.JobId,
        status = job.Status.ToString(),
        result = job.Result ?? new JobResult(null, null, null, null),
        occurredAt = job.CompletedAt ?? HybridTimestamp.ToDateTime(job.UpdatedTimestamp),
    }, LedgerJson.Options);

    /// <summary><c>t=&lt;unix seconds&gt;,v1=&lt;hex HMAC-SHA256 of "&lt;t&gt;.&lt;raw body&gt;" under the secret&gt;</c>.</summary>
    public static string Signature(string secret, long t, byte[] body)
    {
        var prefix = Encoding.UTF8.GetBytes(t.ToString(CultureInfo.InvariantCulture) + ".");
        var signed = new byte[prefix.Length + body.Length];
        prefix.CopyTo(signed, 0);
        body.CopyTo(signed, prefix.Length);
        var mac = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), signed);
        return $"t={t.ToString(CultureInfo.InvariantCulture)},v1={Convert.ToHexStringLower(mac)}";
    }

    /// <summary>"200 OK in 184 ms", "503 Service Unavailable", "Connection refused" or "No answer after 10 s".</summary>
    public static string Describe(CallbackAnswer answer, TimeSpan timeout)
    {
        if (answer.Status is { } status)
        {
            var text = $"{status} {ReasonPhrases.GetReasonPhrase(status)}".TrimEnd();
            return status is >= 200 and < 300 ? $"{text} in {(int)answer.Elapsed.TotalMilliseconds} ms" : text;
        }
        return answer.Failure switch
        {
            CallbackFailure.Refused => "Connection refused",
            CallbackFailure.NoAnswer => $"No answer after {timeout.TotalSeconds.ToString("0.#", CultureInfo.InvariantCulture)} s",
            _ => "Could not connect",
        };
    }
}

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
/// secret. It watches the ledger, local and replicated changes alike, for a finished job whose callback is waiting or
/// retrying. Before each try it checks that the client's token stands and that the name still resolves to this
/// computer or the home network, then posts <c>{ type, jobId, status, result, occurredAt }</c> with
/// <c>Tutti-Delivery</c> and <c>Tutti-Signature: t=…,v1=…</c>. Each attempt and the new state go to the ledger, so
/// every computer shows them. A try that gets no 2xx is made again after 30 s, 1 min, 2 min and 4 min, at the time the
/// ledger plans, so the plan survives a restart; 410 Gone, a refusal to send, or the fifth try ends it (L2-074).
/// </summary>
public sealed class CallbackDispatcher(LedgerStore store, LocalLedger ledger, CallbackSecrets secrets, ClientTokenStore tokens, IHostResolver resolver,
    ICallbackTransport transport, TimeProvider time, IConfiguration configuration, ILogger<CallbackDispatcher> logger) : BackgroundService
{
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(10);
    public const string SignatureHeader = "Tutti-Signature";
    public const string DeliveryHeader = "Tutti-Delivery";

    /// <summary>A clock that moves further than this while a wait is armed has jumped (a test's clock, or the wall clock set), so the wait is armed again.</summary>
    private static readonly TimeSpan Jump = TimeSpan.FromMilliseconds(50);

    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, Task> _sending = [];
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
        Task[] running;
        lock (_gate) running = [.. _sending.Values];
        await Task.WhenAll(running);
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _stopping = stoppingToken;
        // Jobs that ended, or whose callback was retrying, while the node was stopped.
        foreach (var id in secrets.Jobs())
            if (store.GetJob(id) is { } job) OnJobChanged(job);
        return Task.CompletedTask;
    }

    private static bool IsPending(JobState job) =>
        job.Status.IsTerminal() && job.Callback is { State: JobCallback.Waiting or JobCallback.Retrying };

    private void OnJobChanged(JobState job)
    {
        if (!IsPending(job) || _stopping.IsCancellationRequested) return;
        Start(job.JobId, () => RunAsync(job.JobId, _stopping));
    }

    /// <summary>Starts <paramref name="work"/> for the job unless something is already under way for it: one send at a time per job.</summary>
    private Task? Start(Guid id, Func<Task> work)
    {
        lock (_gate)
        {
            if (_sending.ContainsKey(id)) return null;
            // Under the lock, so the task cannot take itself out before it is in.
            var task = Task.Run(async () =>
            {
                try { await work(); }
                finally { lock (_gate) _sending.Remove(id); }
            }, CancellationToken.None);
            _sending[id] = task;
            return task;
        }
    }

    /// <summary>
    /// Owner's Send callback again (L2-074 AC7): one more try of a failed callback, now. False if a try is already
    /// under way for the job.
    /// </summary>
    public async Task<bool> SendAgainAsync(Guid id)
    {
        var task = Start(id, async () =>
        {
            if (store.GetJob(id) is { Callback.State: JobCallback.Failed } && secrets.Find(id) is { } entry)
                await AttemptAsync(id, entry, manual: true, _stopping);
        });
        if (task is null) return false;
        await task;
        return true;
    }

    /// <summary>Each try in turn, at its planned time, until the callback is sent or has failed.</summary>
    private async Task RunAsync(Guid id, CancellationToken ct)
    {
        try
        {
            // Only the computer that took the job has its secret.
            while (!ct.IsCancellationRequested && store.GetJob(id) is { } job && IsPending(job) && secrets.Find(id) is { } entry)
            {
                if (job.Callback!.NextAt is { } next) await WaitUntilAsync(next, ct);
                await AttemptAsync(id, entry, manual: false, ct);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The node is stopping; the callback goes on at the next start, at its planned time.
        }
        catch (Exception e)
        {
            logger.LogError(e, "The callback for job {JobId} could not be sent", id);
        }
    }

    /// <summary>Waits on the node's clock until <paramref name="at"/>.</summary>
    private async Task WaitUntilAsync(DateTimeOffset at, CancellationToken ct)
    {
        while (time.GetUtcNow() is var now && now < at)
        {
            using var armed = CancellationTokenSource.CreateLinkedTokenSource(ct);
            var wait = Task.Delay(at - now, time, armed.Token);
            // A wait is armed relative to the clock: if the clock jumped while it was being armed, it would be late.
            if (time.GetUtcNow() - now > Jump)
            {
                await armed.CancelAsync();
                continue;
            }
            await wait;
        }
    }

    /// <summary>One try: checks, posts, and records the attempt with the callback's state after it.</summary>
    private async Task AttemptAsync(Guid id, CallbackSecrets.Entry entry, bool manual, CancellationToken ct)
    {
        if (store.GetJob(id) is not { Callback: { } callback } job) return;
        var url = new Uri(callback.Url);
        if (job.Client is { } client && tokens.Get(client.Id) is not { Revoked: false })
        {
            Record(job, "Not sent: the client's token was revoked", manual, final: true, sent: false);
            return;
        }
        var host = url.IdnHost.Trim('[', ']');
        IReadOnlyList<IPAddress> addresses = IPAddress.TryParse(host, out var literal) ? [literal]
            : host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ? [IPAddress.Loopback]
            : await resolver.ResolveAsync(host, ct);
        if (addresses.Count == 0)
        {
            // The name may come back (a receiver that is starting up), so it is tried again.
            Record(job, $"Not sent: {host} was not found", manual, final: false, sent: false);
            return;
        }
        // Checked again as it is sent: a .local name may point anywhere by now (L2-073 AC4).
        if (addresses.FirstOrDefault(a => !CallbackAddress.IsLocal(a)) is { } outside)
        {
            Record(job, $"Not sent: {host} is at {outside}, which is not on this computer or the home network", manual, final: true, sent: false);
            return;
        }

        var body = Body(job);
        var headers = new Dictionary<string, string>
        {
            // The same on every try, so the client can drop repeats; t and the signature are fresh (L2-074 AC5).
            [DeliveryHeader] = entry.DeliveryId.ToString(),
            [SignatureHeader] = Signature(entry.Secret, time.GetUtcNow().ToUnixTimeSeconds(), body),
        };
        var timeout = Timeout;
        var answer = await transport.PostAsync(new CallbackPost(url, addresses[0], body, headers, timeout), ct);
        var delivered = answer.Status is >= 200 and < 300;
        Record(job, Describe(answer, timeout), manual, final: answer.Status == StatusCodes.Status410Gone, sent: true,
            answer.Status, (int)answer.Elapsed.TotalMilliseconds, delivered);
    }

    private void Record(JobState job, string result, bool manual, bool final, bool sent, int? status = null, int? ms = null, bool delivered = false)
    {
        var callback = job.Callback!;
        var tries = callback.Attempts.Count + 1;
        // A try the owner asked for is one more, never the start of another five.
        var state = delivered ? JobCallback.Sent
            : final || manual || tries >= callback.MaxAttempts ? JobCallback.Failed
            : JobCallback.Retrying;
        ledger.Record(new CallbackAttempted
        {
            JobId = job.JobId,
            Result = result,
            Status = status,
            DurationMs = ms,
            Delivered = delivered,
            Sent = sent,
            State = state,
            Manual = manual,
        });
        if (delivered)
            logger.LogInformation("Callback for job {JobId} to {Url}: {Result}", job.JobId, callback.Url, result);
        else if (state == JobCallback.Retrying)
            logger.LogInformation("Callback for job {JobId} to {Url}: {Result}; trying again at {NextAt:O}", job.JobId, callback.Url, result,
                store.GetJob(job.JobId)?.Callback?.NextAt);
        else
            logger.LogWarning("Callback for job {JobId} to {Url} failed after {Tries}: {Result}", job.JobId, callback.Url,
                tries == 1 ? "1 try" : $"{tries} tries", result);
    }

    /// <summary>The callback's JSON: the event's type, the job, its status and result, and when it ended.</summary>
    public static byte[] Body(JobState job) => JsonSerializer.SerializeToUtf8Bytes(new
    {
        type = "job." + job.Status.ToString().ToLowerInvariant(),
        jobId = job.JobId,
        status = job.Status.ToString(),
        result = job.Result ?? new JobResult(null, null, null, null),
        occurredAt = job.CompletedAt ?? HybridTimestamp.ToDateTime(job.UpdatedTimestamp),
    }, LedgerJson.PublicOptions);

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

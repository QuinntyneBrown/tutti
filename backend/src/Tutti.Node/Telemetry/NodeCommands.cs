using System.Text.Json;
using Tutti.Node.Agents;
using Tutti.Node.Callbacks;
using Tutti.Node.Factory;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Settings;
using Tutti.Node.Worker;

namespace Tutti.Node.Telemetry;

public sealed class NodeCommands(TelemetryOptions options, JobWorker worker, AgentRegistry agents,
    NodeSettingsStore settings, FactoryService factories, CurrentFactory factory, LeaveService leave,
    SecretRotationService rotation, LedgerStore store, LocalLedger ledger, JobSubmission submission,
    CallbackSecrets secrets, CallbackDispatcher callbacks) : ICommandHandler
{
    public bool Valid(string command, JsonElement parameters) => Parse(command, parameters) != null;

    public Task ExecuteAsync(string command, JsonElement parameters, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        var run = Parse(command, parameters) ?? throw new InvalidOperationException("Invalid command");
        return run(cancellation);
    }

    // Bind only the declared arguments, with no side effects until the slot has been acquired.
    Func<CancellationToken, Task>? Parse(string command, JsonElement args)
    {
        if (args.ValueKind != JsonValueKind.Object) return null;
        int count = args.GetPropertyCount();
        Guid? Id(string name) => args.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            && value.TryGetGuid(out var id) && id != Guid.Empty ? id : null;

        switch (command)
        {
            case "StopNode" when count == 0:
                return _ => worker.StopWorkerAsync();
            case "StartNode" when count == 0:
                return _ => { worker.Resume(); return Task.CompletedTask; };
            case "ProbeAgents" when count == 0:
                return token => agents.ProbeAllAsync(token);
            case "UpdateSettings" when count == 1 && args.TryGetProperty("settings", out var patch)
                && patch.ValueKind == JsonValueKind.Object && patch.GetPropertyCount() > 0:
                var parsed = NodeSettingsParser.Parse(patch, settings.Current, agents.Profiles.Select(p => p.Name).ToList());
                if (parsed.Settings == null) return null;
                return _ =>
                {
                    settings.Save(parsed.Settings, patch.TryGetProperty("accepting", out var a) && a.ValueKind != JsonValueKind.Null);
                    return Task.CompletedTask;
                };
            case "CreateFactory" when FactoryService.ParseName(args).Name is string name:
                return async token => Require((await factories.CreateAsync(name, token)).Membership != null);
            case "Connect" when count == 1 && Id("networkId") is Guid network:
                return token => Connect(network, token);
            case "Disconnect" when count == 2 && Id("networkId") is Guid current &&
                args.TryGetProperty("mode", out var mode) && mode.ValueKind == JsonValueKind.String &&
                mode.GetString() is "Requeue" or "Cancel":
                var action = mode.GetString() == "Cancel" ? RunningJobsMode.Cancel : RunningJobsMode.Requeue;
                return async token =>
                {
                    Require(factory.Membership?.FactoryId == current);
                    Require(!(await leave.LeaveAsync(action, token)).NotMember);
                };
            case "RotateSecret" when count == 1 && Id("networkId") is Guid target:
                return async token =>
                {
                    Require(factory.Membership?.FactoryId == target);
                    Require((await rotation.RotateAsync(token)).Membership != null);
                };
            case "SubmitJob" when count == 1 && args.TryGetProperty("draft", out var value):
                var validation = JobDraftParser.Parse(value);
                if (validation.Draft is not { } draft || validation.Callback != null ||
                    (draft.Repository == null && draft.RequiredCapabilities.Contains(Scheduling.Eligibility.Publish))) return null;
                return _ =>
                {
                    Require(!submission.Submit(draft).Refused);
                    return Task.CompletedTask;
                };
            case "PickUpJob" when count == 1 && Id("jobId") is Guid pickup:
                return async token => Require(await worker.PickUpAsync(pickup, token));
            case "CancelJob" or "RetryJob" or "RetryCallback" when count == 1 && Id("jobId") is Guid job:
                return _ => ControlJob(command, job);
            default:
                return null;
        }
    }

    async Task Connect(Guid id, CancellationToken token)
    {
        if (!options.Networks.TryGetValue(id.ToString(), out var variable) ||
            !JoinCode.TryDecode(Environment.GetEnvironmentVariable(variable), out var name, out var secret) ||
            FactoryService.DeriveId(secret) != id) throw new InvalidOperationException("Unknown network");
        Require((await factories.JoinAsync(name, secret, token)).Membership != null);
    }

    async Task ControlJob(string command, Guid id)
    {
        var job = store.GetJob(id) ?? throw new InvalidOperationException("Unknown job");
        Require(job.CreatedBy == ledger.NodeId);
        switch (command)
        {
            case "CancelJob":
                Require(!job.Status.IsTerminal());
                if (!job.CancelRequested) ledger.Record(new JobCancelRequested { JobId = id });
                break;
            case "RetryJob":
                Require(job.Status is JobStatus.Cancelled or JobStatus.Failed);
                Require(!submission.Submit(job.Draft, retryOf: id).Refused);
                break;
            case "RetryCallback":
                Require(job.Callback?.State == JobCallback.Failed && secrets.Find(id) != null);
                Require(await callbacks.SendAgainAsync(id));
                break;
        }
    }

    static void Require(bool allowed)
    {
        if (!allowed) throw new InvalidOperationException("Operation refused");
    }
}

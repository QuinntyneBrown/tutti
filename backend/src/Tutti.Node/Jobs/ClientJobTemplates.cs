using Tutti.Node.Clients;
using Tutti.Node.Factory;
using Tutti.Node.Ledger;
using Tutti.Node.Workflows;

namespace Tutti.Node.Jobs;

public sealed record ClientJobTemplate(Guid Id, string Title, IReadOnlyList<ClientParameter> Parameters);
public sealed record ClientJobStart(IReadOnlyDictionary<string, string> Parameters, string BodyHash, string? Key = null, CallbackRequest? Callback = null, string? ModelTier = null);
public sealed record ClientJobStarted(Guid JobId, JobStatus Status, bool Replayed);

/// <summary>
/// Saved job templates started by client programs (L2-317). Mirrors <see cref="ClientRuns"/> (L2-285):
/// a token lists and starts only the templates on its list, never sees prompts/defaults/repositories, and submits
/// normal client-attributed jobs through <see cref="JobSubmission"/>.
/// </summary>
public sealed class ClientJobTemplates(
    JobTemplates templates,
    ClientTokenStore tokens,
    JobSubmission submission,
    CurrentFactory factory)
{
    private readonly Lock _gate = new();

    public IReadOnlyList<ClientJobTemplate> Allowed(ClientToken client) =>
        [.. client.AllowedJobTemplates.Select(templates.Get).OfType<JobTemplate>()
            .Select(t => new ClientJobTemplate(t.Id, t.Definition.Title, Parameters(t.Definition)))
            .OrderBy(t => t.Title, StringComparer.OrdinalIgnoreCase)];

    private static List<ClientParameter> Parameters(JobTemplateDefinition definition) =>
        [.. (definition.Parameters ?? []).Select(p => new ClientParameter(p.Name, string.IsNullOrWhiteSpace(p.DefaultValue)))];

    public ClientJobStarted? Start(ClientToken client, Guid templateId, ClientJobStart start)
    {
        lock (_gate)
        {
            if (factory.Membership is null) throw new WorkflowException("Join a factory first.", conflict: true);
            if (tokens.Get(client.Id) is not { Revoked: false } current || !current.AllowedJobTemplates.Contains(templateId))
                return null;
            if (templates.Get(templateId) is not { } template) return null;

            var parameters = Parameters(template.Definition);
            var errors = new Dictionary<string, string>();
            foreach (var (name, value) in start.Parameters)
                if (parameters.All(p => p.Name != name)) errors[$"parameters.{name}"] = "This job template has no such parameter.";
                else if (string.IsNullOrWhiteSpace(value)) errors[$"parameters.{name}"] = "Enter a value.";
            foreach (var p in parameters.Where(p => p.Required && !start.Parameters.ContainsKey(p.Name)))
                errors[$"parameters.{p.Name}"] = "Required.";
            if (errors.Count > 0)
                throw new ClientStartException("The parameters are not valid", ClientProblemCodes.JobParametersInvalid, errors);

            var definition = start.ModelTier is null ? template.Definition : template.Definition with { ModelTier = start.ModelTier };
            var values = start.Parameters.Select(p => new WorkflowParameterValue(p.Key, p.Value)).ToArray();
            var draft = definition.Resolve(values.Length == 0 ? null : values);
            var jobClient = new JobClient(current.Id, current.Name, current.AllowedOrigins.Count > 0 ? ClientKind.Web : ClientKind.Cli);
            var idempotency = start.Key is null ? null : new IdempotencyRequest(current.Id, start.Key, start.BodyHash);
            var result = submission.Submit(draft, client: jobClient, idempotency: idempotency, callback: start.Callback);
            if (result.Code == JobSubmission.IdempotencyKeyReused)
                throw new ClientStartException("The Idempotency-Key was used for another request", ClientProblemCodes.IdempotencyKeyReused);
            if (result.Refused)
                throw new WorkflowException(result.Message ?? "The job could not be queued.");
            return new(result.JobId, result.Status, result.Replayed);
        }
    }
}

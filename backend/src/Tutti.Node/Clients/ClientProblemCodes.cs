namespace Tutti.Node.Clients;

/// <summary>
/// Every <c>code</c> that a client route can put in a problem answer. The client API reference and its
/// <c>openapi.yaml</c> list each one (L2-084), and a test checks that they do, so a new code on a client route is
/// added here.
/// </summary>
public static class ClientProblemCodes
{
    public const string RepositoryUrlScheme = "repository-url-scheme";
    public const string OutputSchemaExternalRef = "output-schema-external-ref";
    public const string OutputSchemaInvalid = "output-schema-invalid";
    public const string CallbackUrlNotLocal = Callbacks.CallbackAddress.NotLocal;
    public const string IdempotencyKeyInvalid = "idempotency-key-invalid";
    public const string IdempotencyKeyReused = Jobs.JobSubmission.IdempotencyKeyReused;
    public const string UnknownDependency = Jobs.JobSubmission.UnknownDependency;
    public const string DependencyCycle = Jobs.JobSubmission.DependencyCycle;
    public const string WorkflowParametersInvalid = "workflow-parameters-invalid";
    public const string JobParametersInvalid = "job-parameters-invalid";

    public static IReadOnlyList<string> All { get; } =
    [
        RepositoryUrlScheme, OutputSchemaExternalRef, OutputSchemaInvalid, CallbackUrlNotLocal,
        IdempotencyKeyInvalid, IdempotencyKeyReused, UnknownDependency, DependencyCycle,
        WorkflowParametersInvalid, JobParametersInvalid,
    ];
}

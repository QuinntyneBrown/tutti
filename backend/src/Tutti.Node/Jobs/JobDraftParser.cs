using System.Text.Json;
using System.Text.RegularExpressions;

namespace Tutti.Node.Jobs;

/// <summary>The outcome of validating a draft: the draft, or every invalid field (and an error code).</summary>
public sealed record DraftValidation(JobDraft? Draft, Dictionary<string, string[]> Errors, string? Code)
{
    public bool IsValid => Draft is not null;

    /// <summary>The draft's <c>callback</c> (L2-073), kept apart from the draft so its secret never reaches the ledger.</summary>
    public CallbackRequest? Callback { get; init; }
}

/// <summary>Where to post when the job ends, and the secret that signs it (L2-073).</summary>
public sealed record CallbackRequest(string Url, string Secret);

/// <summary>
/// Strict parsing and validation of a job draft (L2-020). Every field is checked so that the problem
/// details list each invalid one; unknown properties are errors. Also used for drafts from peers (L2-046).
/// </summary>
public static partial class JobDraftParser
{
    public const int MaxTitle = 200;
    public const int MaxPrompt = 65_536;
    public const int MaxUrl = 2048;
    public const int MaxRef = 255;
    public const int MaxCapabilities = 16;
    public const int MaxDependencies = 32;
    public const int MaxDedupKey = 128;
    public const int MinTimeLimitSeconds = 60;
    public const int MaxTimeLimitSeconds = 14_400;

    [GeneratedRegex("^[a-z0-9][a-z0-9:._-]{0,63}$")]
    public static partial Regex CapabilityPattern();

    [GeneratedRegex(@"^git@[A-Za-z0-9.-]+:[^\s]+$")]
    private static partial Regex ScpLikeUrl();

    private static readonly HashSet<string> Known =
        ["title", "prompt", "evaluation", "repository", "requiredCapabilities", "priority", "dependsOn", "dependsOnWorkflows", "dependencyTrigger", "dedupKey", "maxAttempts", "pushBranch", "timeLimitSeconds", "output", "callback", "localOnly", "externalOnly", "targetComputer", "modelTier", "reviewOnly"];

    public static DraftValidation Parse(JsonElement root)
    {
        var errors = new Dictionary<string, string[]>();
        string? code = null;
        void Error(string field, string message) => errors[field] = [.. errors.GetValueOrDefault(field, []), message];

        if (root.ValueKind != JsonValueKind.Object)
            return new DraftValidation(null, new() { [""] = ["The body must be a JSON object."] }, null);

        foreach (var p in root.EnumerateObject())
            if (!Known.Contains(p.Name)) Error(p.Name, "Unknown property.");

        var title = ParseText(root, "title", MaxTitle, required: true, Error);
        var prompt = ParseText(root, "prompt", MaxPrompt, required: true, Error);
        var priority = ParseEnum<JobPriority>(root, "priority", required: false, Error) ?? JobPriority.Normal;

        JobRepository? repository = null;
        if (root.TryGetProperty("repository", out var repo) && repo.ValueKind != JsonValueKind.Null)
        {
            if (repo.ValueKind != JsonValueKind.Object) Error("repository", "Must be an object with url and ref.");
            else
            {
                foreach (var p in repo.EnumerateObject())
                    if (p.Name is not ("url" or "ref")) Error($"repository.{p.Name}", "Unknown property.");
                var url = ParseText(repo, "url", MaxUrl, required: true, Error, prefix: "repository.");
                var gitRef = ParseText(repo, "ref", MaxRef, required: false, Error, prefix: "repository.");
                if (url is not null && !IsAllowedRepositoryUrl(url))
                {
                    Error("repository.url", "Use an https://, ssh:// or git@ URL.");
                    code = Clients.ClientProblemCodes.RepositoryUrlScheme;
                }
                if (url is not null) repository = new JobRepository(url, gitRef);
            }
        }

        var folderCount = root.TryGetProperty("requiredCapabilities", out var requested) && requested.ValueKind == JsonValueKind.Array
            ? requested.EnumerateArray().Count(c => c.ValueKind == JsonValueKind.String &&
                c.GetString()!.StartsWith(Settings.JobAccess.Folder, StringComparison.Ordinal)) : 0;
        var capabilities = ParseArray(root, "requiredCapabilities", MaxCapabilities + folderCount, Error, (e, field) =>
        {
            if (e.ValueKind == JsonValueKind.String && CapabilityPattern().IsMatch(e.GetString()!)) return e.GetString();
            Error(field, "Use lower-case letters, digits and : . _ - (at most 64 characters).");
            return null;
        });
        var dependsOn = ParseArray(root, "dependsOn", MaxDependencies, Error, (e, field) =>
        {
            if (e.ValueKind == JsonValueKind.String && Guid.TryParse(e.GetString(), out var id)) return (Guid?)id;
            Error(field, "Must be a job ID.");
            return null;
        });
        var dependsOnWorkflows = ParseArray(root, "dependsOnWorkflows", MaxDependencies, Error, (e, field) =>
        {
            if (e.ValueKind == JsonValueKind.String && Guid.TryParse(e.GetString(), out var id)) return (Guid?)id;
            Error(field, "Must be a workflow run ID.");
            return null;
        });
        if (dependsOn.Count + dependsOnWorkflows.Count > MaxDependencies)
            Error("dependsOnWorkflows", $"At most {MaxDependencies} combined dependencies.");
        var trigger = ParseEnum<DependencyTrigger>(root, "dependencyTrigger", required: false, Error);
        if (trigger is not null && dependsOn.Count != 1)
            Error("dependsOn", "Choose exactly one source job for a follow-up.");
        if (trigger is not null && dependsOnWorkflows.Count > 0)
            Error("dependsOnWorkflows", "Follow-up triggers cannot wait on workflows.");
        var dedupKey = ParseText(root, "dedupKey", MaxDedupKey, required: false, Error);

        var maxAttempts = 3;
        if (root.TryGetProperty("maxAttempts", out var attempts) && attempts.ValueKind != JsonValueKind.Null)
        {
            if (attempts.ValueKind != JsonValueKind.Number || !attempts.TryGetInt32(out maxAttempts) || maxAttempts is < 1 or > 5)
                Error("maxAttempts", "Must be a whole number from 1 to 5.");
        }

        var localOnly = false;
        if (root.TryGetProperty("localOnly", out var scope))
        {
            if (scope.ValueKind is JsonValueKind.True or JsonValueKind.False) localOnly = scope.GetBoolean();
            else Error("localOnly", "Must be true or false.");
        }

        var externalOnly = false;
        if (root.TryGetProperty("externalOnly", out var extScope))
        {
            if (extScope.ValueKind is JsonValueKind.True or JsonValueKind.False) externalOnly = extScope.GetBoolean();
            else Error("externalOnly", "Must be true or false.");
        }
        ComputerTarget? target = null;
        if (root.TryGetProperty("targetComputer", out var destination) && destination.ValueKind != JsonValueKind.Null)
        {
            try { target = destination.Deserialize<ComputerTarget>(Workflows.WorkflowDefinition.Json); }
            catch (JsonException) { Error("targetComputer", "Choose a computer."); }
            if (!externalOnly || target?.Valid() != true)
                Error("targetComputer", "Choose an external computer with a name and ID.");
        }
        if (localOnly && externalOnly)
            Error("externalOnly", "Choose either localOnly or externalOnly, not both.");

        string? modelTier = null;
        if (root.TryGetProperty("modelTier", out var tierEl) && tierEl.ValueKind != JsonValueKind.Null)
        {
            if (tierEl.ValueKind == JsonValueKind.String && Agents.ModelTiers.TryParse(tierEl.GetString(), out _))
                modelTier = tierEl.GetString();
            else
                Error("modelTier", $"Must be one of {string.Join(", ", Agents.ModelTiers.Slugs)}.");
        }

        var pushBranch = false;
        if (root.TryGetProperty("pushBranch", out var push) && push.ValueKind != JsonValueKind.Null)
        {
            if (push.ValueKind is JsonValueKind.True or JsonValueKind.False) pushBranch = push.GetBoolean();
            else Error("pushBranch", "Must be true or false.");
        }

        var reviewOnly = false;
        if (root.TryGetProperty("reviewOnly", out var review) && review.ValueKind != JsonValueKind.Null)
        {
            if (review.ValueKind is JsonValueKind.True or JsonValueKind.False) reviewOnly = review.GetBoolean();
            else Error("reviewOnly", "Must be true or false.");
        }
        if (reviewOnly && repository is null) Error("reviewOnly", "Review only requires a repository.");
        if (reviewOnly && pushBranch) Error("reviewOnly", "Review only cannot be combined with pushBranch.");

        // L2-064 AC3: a whole number of seconds; "10m", 90.5 or true are refused.
        int? timeLimit = null;
        if (root.TryGetProperty("timeLimitSeconds", out var limit) && limit.ValueKind != JsonValueKind.Null)
        {
            if (limit.ValueKind == JsonValueKind.Number && limit.TryGetInt32(out var seconds) && seconds is >= MinTimeLimitSeconds and <= MaxTimeLimitSeconds)
                timeLimit = seconds;
            else Error("timeLimitSeconds", $"Must be a whole number of seconds from {MinTimeLimitSeconds} to {MaxTimeLimitSeconds:N0}.");
        }

        // L2-065 AC5: output is { format, schema }: text or json; a schema (L2-066) needs json.
        JobOutputSpec? output = null;
        if (root.TryGetProperty("output", out var outputJson) && outputJson.ValueKind != JsonValueKind.Null)
        {
            if (outputJson.ValueKind != JsonValueKind.Object) Error("output", "Must be an object with format.");
            else
            {
                foreach (var p in outputJson.EnumerateObject())
                    if (p.Name is not ("format" or "schema")) Error($"output.{p.Name}", "Unknown property.");
                var format = OutputFormat.Text;
                if (outputJson.TryGetProperty("format", out var f) && f.ValueKind != JsonValueKind.Null)
                {
                    if (f.ValueKind == JsonValueKind.String && f.GetString() is "text" or "json")
                        format = f.GetString() == "json" ? OutputFormat.Json : OutputFormat.Text;
                    else Error("output.format", "Use text or json.");
                }
                JsonElement? schema = null;
                if (outputJson.TryGetProperty("schema", out var s) && s.ValueKind != JsonValueKind.Null)
                {
                    // L2-066 AC3–AC4: an object of at most 64 KiB, for json output, with no reference outside itself
                    // (checked before the library sees it, so nothing is fetched), valid against draft 2020-12.
                    if (s.ValueKind != JsonValueKind.Object) Error("output.schema", "Must be a JSON Schema object.");
                    else if (System.Text.Encoding.UTF8.GetByteCount(s.GetRawText()) > OutputSchemas.MaxBytes)
                        Error("output.schema", "Must be at most 64 KiB.");
                    else if (format != OutputFormat.Json) Error("output.schema", "A schema needs format json.");
                    else if (OutputSchemas.ExternalRef(s) is { } reference)
                    {
                        Error("output.schema", $"References must stay inside the schema; {reference} does not.");
                        code ??= Clients.ClientProblemCodes.OutputSchemaExternalRef;
                    }
                    else if (!OutputSchemas.IsValid(s))
                    {
                        Error("output.schema", "Must be a valid JSON Schema (draft 2020-12).");
                        code ??= Clients.ClientProblemCodes.OutputSchemaInvalid;
                    }
                    else schema = s.Clone();
                }
                output = new JobOutputSpec { Format = format, Schema = schema };
            }
        }

        string[]? evaluation = null;
        if (root.TryGetProperty("evaluation", out var criteria))
        {
            if (criteria.ValueKind != JsonValueKind.Array || criteria.EnumerateArray().Any(c =>
                c.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(c.GetString())))
                Error("evaluation", "Supply a list of non-empty evaluation criteria.");
            else evaluation = criteria.Deserialize<string[]>();
        }

        var callback = ParseCallback(root, Error, ref code);

        if (errors.Count > 0) return new DraftValidation(null, errors, code);
        var distinctWorkflows = dependsOnWorkflows.Where(d => d.HasValue).Select(d => d!.Value).Distinct().ToArray();
        return new DraftValidation(new JobDraft
        {
            Title = title!, Evaluation = evaluation,
            Prompt = prompt!,
            Repository = repository,
            TargetComputer = target,
            RequiredCapabilities = capabilities.Select(c => c!).Union(target is null ? [] : new[] { target.Capability }).ToArray(),
            Priority = priority,
            DependsOn = dependsOn.Select(d => d!.Value).Distinct().ToArray(),
            DependsOnWorkflows = distinctWorkflows.Length == 0 ? null : distinctWorkflows,
            DependencyTrigger = trigger,
            DedupKey = dedupKey,
            MaxAttempts = maxAttempts,
            PushBranch = pushBranch,
            ReviewOnly = reviewOnly,
            LocalOnly = localOnly,
            ExternalOnly = externalOnly,
            TimeLimitSeconds = timeLimit,
            Output = output,
            ModelTier = modelTier,
        }, errors, null) { Callback = callback };
    }

    /// <summary>Validates a draft that is already typed, for example one received from a peer (L2-046).</summary>
    public static DraftValidation Validate(JobDraft draft)
    {
        // WorkflowProgress sets InputsFrom and WorkflowDefinition.Plan sets Checks; public submissions may set neither.
        // The parser restores the routing capability. It does not consume a user capability slot.
        var submitted = draft with { InputsFrom = null, Checks = null };
        if (draft.TargetComputer is { } target)
            submitted = submitted with { RequiredCapabilities = draft.RequiredCapabilities.Where(c => c != target.Capability).ToArray() };
        var validation = Parse(JsonSerializer.SerializeToElement(submitted, Ledger.LedgerJson.Options));
        if (validation.Draft is not { } parsed) return validation;
        if (draft.Checks is { } checks)
        {
            if (parsed.Repository is null || checks.Count > JobCheck.MaxCount || checks.Any(c =>
                    string.IsNullOrWhiteSpace(c.Name) || c.Name.Length > JobCheck.MaxName ||
                    string.IsNullOrWhiteSpace(c.Command) || c.Command.Length > JobCheck.MaxCommand ||
                    c.TimeoutSeconds is < JobCheck.MinTimeoutSeconds or > JobCheck.MaxTimeoutSeconds))
                return new DraftValidation(null, new() { ["checks"] = ["Invalid step checks."] }, null);
            parsed = parsed with { Checks = checks };
        }
        if (draft.InputsFrom is not { } sources) return validation with { Draft = parsed };
        if (sources.Count is 0 or > MaxDependencies || !parsed.RequiredCapabilities.Contains(Worker.JobInputs.Capability)
            || sources.Distinct().Count() != sources.Count
            || sources.Any(id => id == Guid.Empty || !parsed.DependsOn.Contains(id)))
            return new DraftValidation(null, new() { ["inputsFrom"] = ["Expected distinct file dependencies and input:files."] }, null);
        return validation with { Draft = parsed with { InputsFrom = sources } };
    }

    public static bool IsAllowedRepositoryUrl(string url) =>
        (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "https" or "ssh" && !string.IsNullOrEmpty(uri.Host))
        || ScpLikeUrl().IsMatch(url);

    /// <summary>L2-073: <c>callback</c> is <c>{ url, secret }</c>: an address on this computer or the home network, and 16-256 characters.</summary>
    internal static CallbackRequest? ParseCallback(JsonElement root, Action<string, string> error, ref string? code)
    {
        if (!root.TryGetProperty("callback", out var json) || json.ValueKind == JsonValueKind.Null) return null;
        if (json.ValueKind != JsonValueKind.Object)
        {
            error("callback", "Must be an object with url and secret.");
            return null;
        }
        foreach (var p in json.EnumerateObject())
            if (p.Name is not ("url" or "secret")) error($"callback.{p.Name}", "Unknown property.");
        var url = ParseText(json, "url", Callbacks.CallbackAddress.MaxUrl, required: true, error, "callback.");
        if (url is not null && Callbacks.CallbackAddress.Check(url) is { } problem)
        {
            error("callback.url", problem.Message);
            code ??= problem.Code;
        }
        string? secret = null;
        if (!json.TryGetProperty("secret", out var s) || s.ValueKind != JsonValueKind.String) error("callback.secret", "Required.");
        else if (s.GetString()!.Length is < Callbacks.CallbackSecrets.MinLength or > Callbacks.CallbackSecrets.MaxLength)
            error("callback.secret", $"Use {Callbacks.CallbackSecrets.MinLength} to {Callbacks.CallbackSecrets.MaxLength} characters.");
        else secret = s.GetString();
        return url is not null && secret is not null ? new CallbackRequest(url, secret) : null;
    }

    private static string? ParseText(JsonElement obj, string name, int max, bool required, Action<string, string> error, string prefix = "")
    {
        var field = prefix + name;
        if (!obj.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            if (required) error(field, "Required.");
            return null;
        }
        if (value.ValueKind != JsonValueKind.String) { error(field, "Must be text."); return null; }
        var text = value.GetString()!;
        if (string.IsNullOrWhiteSpace(text)) { error(field, required ? "Required." : "Must not be blank."); return null; }
        if (text.Length > max) { error(field, $"Must be at most {max:N0} characters."); return null; }
        return text;
    }

    private static T? ParseEnum<T>(JsonElement obj, string name, bool required, Action<string, string> error) where T : struct, Enum
    {
        if (!obj.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            if (required) error(name, "Required.");
            return null;
        }
        if (value.ValueKind == JsonValueKind.String)
        {
            var text = value.GetString()!;
            foreach (var option in Enum.GetValues<T>())
                if (string.Equals(option.ToString(), text, StringComparison.OrdinalIgnoreCase) && text == text.ToLowerInvariant()) return option;
        }
        error(name, $"Must be one of {string.Join(", ", Enum.GetNames<T>().Select(n => n.ToLowerInvariant()))}.");
        return null;
    }

    private static List<T> ParseArray<T>(JsonElement obj, string name, int max, Action<string, string> error, Func<JsonElement, string, T> item)
    {
        var list = new List<T>();
        if (!obj.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null) return list;
        if (value.ValueKind != JsonValueKind.Array) { error(name, "Must be a list."); return list; }
        if (value.GetArrayLength() > max) { error(name, $"At most {max} items."); return list; }
        var i = 0;
        foreach (var e in value.EnumerateArray()) list.Add(item(e, $"{name}[{i++}]"));
        return list;
    }
}

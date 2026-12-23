using System.Security.Cryptography;
using System.Text;

namespace Tutti.Node.Jobs;

/// <summary>
/// The deduplication identity of a draft (L2-021): (kind, dedupKey) when a key is set, otherwise
/// (kind, repository URL, repository ref, SHA-256 of the prompt). A client's job also names the client (L2-062), so one
/// client never receives another's job; a job from the UI keeps the identity it always had. Stored hashed in the jobs
/// read model.
/// </summary>
public static class DedupIdentity
{
    public static string Of(JobDraft draft, Guid? client = null)
    {
        var kind = draft.Kind.ToString().ToLowerInvariant();
        IEnumerable<string> parts = draft.DedupKey is { } key
            ? new[] { "key", kind, key }
            : ["draft", kind, draft.Repository?.Url ?? "", draft.Repository?.Ref ?? "", Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(draft.Prompt)))];
        if (draft.DependencyTrigger is { } trigger)
            parts = parts.Append("follow-up").Append(draft.DependsOn.Single().ToString()).Append(trigger.ToString());
        if (draft.LocalOnly) parts = parts.Prepend("local");
        if (client is { } id) parts = parts.Prepend(id.ToString()).Prepend("client");
        // Length-prefix each part so that no two different tuples give the same text.
        var text = string.Concat(parts.Select(p => $"{p.Length}:{p}"));
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }
}

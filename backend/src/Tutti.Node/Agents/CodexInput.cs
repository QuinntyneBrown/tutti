using System.Text;

namespace Tutti.Node.Agents;

/// <summary>Large prompts use the built-in CLI's stdin support (L2-028 AC12–13).</summary>
public static class CodexInput
{
    public const string Capability = "input:codex-stdin";
    public const int ArgumentBudget = 24 * 1024;

    // Custom templates own the meaning and location of their prompt placeholder.
    public static bool Supported(AgentProfile? profile) =>
        profile?.Name == AgentProfile.Codex.Name && profile.ArgumentTemplate == AgentProfile.Codex.ArgumentTemplate;

    // Count the preamble too. Reserve for quoting even when running on a non-Windows origin.
    public static bool OverBudget(string prompt, int reserve = 0) =>
        Encoding.UTF8.GetByteCount(prompt) + prompt.Count(c => c is '"' or '\\') + reserve > ArgumentBudget;
}

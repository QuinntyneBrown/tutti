// Traces to: L2-344
using YamlDotNet.RepresentationModel;

namespace Tutti.Acceptance;

public sealed class SupportPolicyTests
{
    private static string RepoRoot => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", ".."));

    // L2-344 AC1, AC2: .agents/support-policy.yaml lists all required platforms with reasons and README links to it.
    [Fact]
    public void Support_policy_lists_required_platforms_and_readme_links_to_it()
    {
        var policyPath = Path.Combine(RepoRoot, ".agents", "support-policy.yaml");
        Assert.True(File.Exists(policyPath), $"Missing {policyPath}");

        using var reader = new StreamReader(policyPath);
        var yaml = new YamlStream();
        yaml.Load(reader);
        var root = (YamlMappingNode)yaml.Documents[0].RootNode;

        Assert.Equal("1", root.Children[new YamlScalarNode("version")].ToString());
        var platforms = (YamlSequenceNode)root.Children[new YamlScalarNode("platforms")];
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (YamlMappingNode entry in platforms.Children)
        {
            var name = entry.Children[new YamlScalarNode("name")].ToString();
            var minimum = entry.Children[new YamlScalarNode("minimum")].ToString();
            var reason = entry.Children[new YamlScalarNode("reason")].ToString();
            Assert.False(string.IsNullOrWhiteSpace(minimum), $"Platform {name} needs a minimum version.");
            Assert.False(string.IsNullOrWhiteSpace(reason), $"Platform {name} needs a reason.");
            names.Add(name);
        }

        string[] required = ["node", "dotnet", "browsers", "windows", "macos", "linux", "agents", "tutti-peers"];
        foreach (var req in required)
            Assert.Contains(req, names);

        var protectedPaths = ((YamlSequenceNode)root.Children[new YamlScalarNode("protected_paths")])
            .Children.Select(n => n.ToString()).ToList();
        Assert.Contains(".agents/support-policy.yaml", protectedPaths);
        Assert.Contains("backend/src/Tutti.Node/Storage/NodeDatabase.cs", protectedPaths);

        var readme = File.ReadAllText(Path.Combine(RepoRoot, "README.md"));
        Assert.Contains("Supported versions", readme);
        Assert.Contains(".agents/support-policy.yaml", readme);
    }

    // L2-344 AC3: retained compatibility paths carry @remove-when markers tied to the policy.
    [Fact]
    public void Retained_compatibility_paths_have_remove_when_markers()
    {
        string[] files =
        [
            "backend/src/Tutti.Node/Mesh/MessageBodies.cs",
            "backend/src/Tutti.Node/Jobs/ArtifactStore.cs",
            "backend/src/Tutti.Node/Workflows/IssueReview.cs",
            "backend/src/Tutti.Node/Jobs/JobDraft.cs",
            "backend/src/Tutti.Node/Workflows/WorkflowDefinition.cs",
            "backend/src/Tutti.Node/Updates/SourceUpdateStatus.cs",
            "backend/src/Tutti.Node/Ledger/FailureCauses.cs",
            "backend/src/Tutti.Node/Ledger/LedgerEvents.cs",
            "backend/src/Tutti.Node/Workflows/WorkflowScores.cs",
            "frontend/projects/tutti/src/app/workflows/wizard.ts",
        ];
        foreach (var rel in files)
        {
            var text = File.ReadAllText(Path.Combine(RepoRoot, rel));
            Assert.Contains("@remove-when", text);
        }
    }
}

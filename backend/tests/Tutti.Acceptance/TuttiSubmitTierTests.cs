// Traces to: L2-312, L2-079, L2-084
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Cli;
using Tutti.Node.Ledger;
using static Tutti.Acceptance.JobEventStreamTests;
using static Tutti.Acceptance.TuttiCliTests;

namespace Tutti.Acceptance;

public sealed class TuttiSubmitTierTests : IAsyncDisposable
{
    private readonly TestNode _node = new();
    private readonly string _folder = Directory.CreateTempSubdirectory("tutti-cli-tier-").FullName;

    public async ValueTask DisposeAsync()
    {
        await _node.DisposeAsync();
        try { Directory.Delete(_folder, recursive: true); } catch (IOException) { }
    }

    // L2-312 AC4: tutti submit --tier sends modelTier for all four tiers.
    [Theory]
    [InlineData("frontier")]
    [InlineData("deep-work")]
    [InlineData("balanced")]
    [InlineData("fast")]
    public async Task Submit_with_valid_tier_sets_model_tier_on_job(string tier)
    {
        var address = _node.OnRealPort();
        var (token, _) = await TokenAsync(_node, "CLI tier bot");
        var env = new Dictionary<string, string> { ["TUTTI_TOKEN"] = token, ["TUTTI_URL"] = address };

        var run = await TuttiAsync(["submit", "--tier", tier, $"Work on {tier}"], env, _folder);

        Assert.True(run.Exit == 0, run.Err);
        var id = Guid.Parse(run.Out.Trim());
        var job = _node.Services.GetRequiredService<LedgerStore>().GetJob(id)!;
        Assert.Equal(tier, job.Draft.ModelTier);
    }

    // L2-312 AC4: invalid --tier fails with exit code 2 before calling Tutti.
    [Fact]
    public async Task Submit_with_invalid_tier_exits_with_usage_code()
    {
        var env = new Dictionary<string, string> { ["TUTTI_TOKEN"] = "tutti_unused", ["TUTTI_URL"] = "http://127.0.0.1:1" };
        var run = await TuttiAsync(["submit", "--tier", "turbo", "Do work"], env, _folder);

        Assert.Equal(ExitCodes.Usage, run.Exit);
        Assert.Contains("frontier", run.Err, StringComparison.OrdinalIgnoreCase);
    }

    // L2-312 AC4: help text lists --tier.
    [Fact]
    public void Help_documents_tier_option()
    {
        Assert.Contains("--tier", TuttiCli.Help);
        Assert.Contains("frontier|deep-work|balanced|fast", TuttiCli.Help);
    }
}

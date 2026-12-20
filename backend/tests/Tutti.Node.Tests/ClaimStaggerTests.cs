// Traces to: L2-050 AC1 (claims spread across the factory)
using Tutti.Node.Scheduling;

namespace Tutti.Node.Tests;

public sealed class ClaimStaggerTests
{
    private static readonly Guid[] Nodes = [.. Enumerable.Range(0, 32).Select(_ => Guid.NewGuid())];

    [Fact]
    public void Every_node_agrees_on_one_first_choice_per_job()
    {
        for (var i = 0; i < 200; i++)
        {
            var job = Guid.NewGuid();
            var ranks = Nodes.Select(n => ClaimStagger.Rank(job, n, Nodes)).Order().ToArray();
            Assert.Equal(Enumerable.Range(0, Nodes.Length), ranks); // a strict order: one node per rank
        }
    }

    [Fact]
    public void First_choices_are_spread_over_the_nodes()
    {
        var firsts = Enumerable.Range(0, 3200).Select(_ => Guid.NewGuid())
            .Select(job => Nodes.Single(n => ClaimStagger.Rank(job, n, Nodes) == 0))
            .GroupBy(n => n).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal(Nodes.Length, firsts.Count);
        Assert.All(firsts.Values, count => Assert.InRange(count, 50, 150)); // about 100 each
    }

    [Fact]
    public void Each_rank_waits_one_step_more_up_to_a_limit()
    {
        Assert.Equal(TimeSpan.Zero, ClaimStagger.Delay(0));
        Assert.Equal(ClaimStagger.Step * 3, ClaimStagger.Delay(3));
        Assert.Equal(ClaimStagger.MaxDelay, ClaimStagger.Delay(1000));
        Assert.True(ClaimStagger.MaxDelay * 2 <= Tutti.Node.Worker.JobWorker.StaleIntent);
    }
}

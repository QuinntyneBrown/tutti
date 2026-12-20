using System.Text;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Mesh;

namespace Tutti.Node.Tests;

// L2-017, L2-046: ledger events travel between peers, and anything that is not a batch of known events is refused.
public class LedgerBatchCodecTests
{
    [Fact]
    public void A_batch_round_trips_inside_a_LedgerEvents_message()
    {
        var created = new JobCreated
        {
            JobId = Guid.NewGuid(), Origin = Guid.NewGuid(), Sequence = 1, Timestamp = 42 << 16,
            Draft = new JobDraft { Kind = JobKind.Implement, Title = "Replicate", Prompt = "Go" },
        };
        var claimed = new JobClaimed { JobId = created.JobId, Origin = created.Origin, Sequence = 2, Timestamp = 43 << 16, Node = created.Origin };
        var message = new LedgerEvents(LedgerBatch.ToBytes([created, claimed]));

        var read = Assert.IsType<LedgerEvents>(MessageBodies.Read(MeshMessageType.LedgerEvents, MessageBodies.Write(message)));
        Assert.Equal(message, read);
        var events = LedgerBatch.Parse(read.Payload)!;
        Assert.Equal("Replicate", Assert.IsType<JobCreated>(events[0]).Draft.Title);
        Assert.Equal(created.Origin, Assert.IsType<JobClaimed>(events[1]).Node);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("[null]")]
    [InlineData("""[{"type":"JobDeleted","jobId":"00000000-0000-0000-0000-000000000001"}]""")]
    [InlineData("""[{"jobId":"00000000-0000-0000-0000-000000000001"}]""")]
    public void Garbage_is_refused(string payload) => Assert.Null(LedgerBatch.Parse(Encoding.UTF8.GetBytes(payload)));
}

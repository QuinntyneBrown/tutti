using System.Text;
using Tutti.Node.Mesh;
using Tutti.Node.Output;
using Tutti.Node.Worker;

namespace Tutti.Node.Tests;

// L2-038 AC1: the output subscription messages and frames travel between peers.
public class RemoteOutputCodecTests
{
    [Fact]
    public void Subscribe_and_unsubscribe_round_trip()
    {
        var subscribe = new SubscribeOutput(Guid.NewGuid(), Guid.NewGuid(), Renew: true) { MessageId = 42 };
        Assert.Equal(subscribe, MessageBodies.Read(MeshMessageType.SubscribeOutput, MessageBodies.Write(subscribe)));
        var unsubscribe = new UnsubscribeOutput(Guid.NewGuid()) { MessageId = 43 };
        Assert.Equal(unsubscribe, MessageBodies.Read(MeshMessageType.UnsubscribeOutput, MessageBodies.Write(unsubscribe)));
    }

    [Fact]
    public void A_frame_round_trips_and_garbage_is_refused()
    {
        var frame = new OutputFrame(Guid.NewGuid(), Guid.NewGuid(), "output", [new OutputLine(DateTimeOffset.UnixEpoch, "Running tests")]);
        var back = OutputFrame.Parse(frame.ToBytes())!;
        Assert.Equal(frame.JobId, back.JobId);
        Assert.Equal("Running tests", Assert.Single(back.Lines).Text);

        Assert.Null(OutputFrame.Parse(Encoding.UTF8.GetBytes("not json")));
        Assert.Null(OutputFrame.Parse(Encoding.UTF8.GetBytes("""{"subscription":"00000000-0000-0000-0000-000000000000","jobId":"00000000-0000-0000-0000-000000000000","event":"rm -rf","lines":[]}""")));
    }
}

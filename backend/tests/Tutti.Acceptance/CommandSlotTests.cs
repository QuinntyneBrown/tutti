// Traces to: L2-242, L2-250
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Tutti.Node.Identity;
using Tutti.Node.Storage;
using Tutti.Node.Telemetry;
using Tutti.Station.Messages;
using Microsoft.Extensions.Time.Testing;

public sealed class CommandSlotTests : ICommandHandler
{
    readonly TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource cancelled = new(TaskCreationOptions.RunContinuationsAsynchronously);
    int calls;
    bool ICommandHandler.Valid(string command, JsonElement parameters) =>
        command is "Hold" or "Throw" or "Finish" && !parameters.EnumerateObject().Any();

    async Task ICommandHandler.ExecuteAsync(string command, JsonElement parameters, CancellationToken token)
    {
        Interlocked.Increment(ref calls);
        if (command == "Throw") throw new InvalidOperationException("private");
        if (command == "Finish") return;
        using var registration = token.Register(() => cancelled.TrySetResult());
        started.TrySetResult();
        await release.Task;
        token.ThrowIfCancellationRequested();
    }

    [Fact]
    public async Task AuthenticatedCommandsShareOneSlotUntilCancellationIsConfirmed()
    {
        using var station = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var clock = new FakeTimeProvider();
        var key = RandomNumberGenerator.GetBytes(32);
        var variable = $"TEST_KEY_{Guid.NewGuid():N}";
        var paths = new AppDataPaths(Directory.CreateTempSubdirectory().FullName);
        var options = new TelemetryOptions { Listen = "127.0.0.1:0" };
        foreach (var name in new[] { "a", "b" })
            options.Operators[name] = new() { KeyVariable = variable, Commands = ["Hold", "Throw", "Finish"] };
        var id = Guid.NewGuid();
        var node = new CurrentNode { Identity = new NodeIdentity(id, "test") };
        var first = Guid.NewGuid();
        Environment.SetEnvironmentVariable(variable, Convert.ToBase64String(key));
        try
        {
            for (int pass = 0; pass < 2; pass++)
            {
                var slot = new CommandSlot(options, paths, clock, [this]);
                var failures = new System.Collections.Concurrent.ConcurrentQueue<Guid>();
                var notified = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                slot.Failed += state =>
                {
                    failures.Enqueue(state.Id);
                    if (failures.Count == 2) notified.TrySetResult();
                };
                using var link = new TelemetryLink(options, node, [slot]);
                await link.StartAsync(default);
                var target = await link.Bound.WaitAsync(timeout.Token);
                async Task Reply(Guid request, string expected)
                {
                    var p = Assert.IsType<CommandResponsePacket>(
                        CcsdsCodec.Deserialize((await station.ReceiveAsync(timeout.Token)).Buffer));
                    Assert.Equal(22, p.Apid);
                    Assert.Equal(id, p.Node);
                    Assert.Equal(request, Guid.Parse(p.Body.Id));
                    Assert.Equal(expected, p.Body.Status);
                }
                async Task Send(Guid request, string expected, string command = "Hold", string user = "a",
                    int age = 0, bool forged = false, string parameters = "{}")
                {
                    var ms = clock.GetUtcNow().ToUnixTimeMilliseconds() - age;
                    var text = $"tutti-command-v1\n{id}\n0\n{ms}\n{user}\n{request}\n{command}\n{parameters}";
                    var mac = Convert.ToBase64String(HMACSHA256.HashData(forged ? new byte[32] : key, Encoding.UTF8.GetBytes(text)));
                    var body = new CommandMessage(user, request.ToString(), command, JsonElement.Parse(parameters), mac);
                    await station.SendAsync(CcsdsCodec.Serialize(new CommandPacket(0, ms, id, body)), target);
                    await Reply(request, expected);
                }
                if (pass == 0)
                {
                    await Send(first, "Unauthorized", forged: true);
                    await Send(first, "Expired", age: 31000);
                    await Send(Guid.NewGuid(), "Forbidden", "Unknown");
                    await Send(Guid.NewGuid(), "Invalid", parameters: "{\"x\":1}");
                    await Send(first, "Accepted", parameters: "{  }");
                    await started.Task.WaitAsync(timeout.Token);
                    var second = Guid.NewGuid();
                    await Send(second, "Busy", user: "b");
                    clock.Advance(TimeSpan.FromSeconds(31));
                    await cancelled.Task.WaitAsync(timeout.Token);
                    await Send(Guid.NewGuid(), "Busy");
                    Assert.Equal(first, slot.Current!.Id);
                    Assert.Null(slot.Current.FinishedMs);
                    release.SetResult();
                    await Reply(first, "TimedOut");
                    await Send(second, "Duplicate", user: "b");
                    var error = Guid.NewGuid();
                    await Send(error, "Accepted", "Throw");
                    await Reply(error, "Failed");
                    var done = Guid.NewGuid();
                    await Send(done, "Accepted", "Finish");
                    await Reply(done, "Completed");
                    Assert.Equal("Completed", slot.Current!.Status);
                    Assert.Equal(clock.GetUtcNow().ToUnixTimeMilliseconds(), slot.Current.FinishedMs);
                    await notified.Task.WaitAsync(timeout.Token);
                    Assert.Equal(new[] { first, error }.Order(), failures.Order());
                }
                await Send(first, "Duplicate");
                await link.StopAsync(default);
            }
            Assert.Equal(3, calls);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
            Directory.Delete(paths.DataDirectory, true);
        }
    }
}

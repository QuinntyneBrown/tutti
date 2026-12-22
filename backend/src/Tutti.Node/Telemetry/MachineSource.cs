using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime;
using System.Runtime.InteropServices;
using Tutti.Node.Agents;
using Tutti.Node.Factory;
using Tutti.Node.Health;
using Tutti.Node.Mesh;
using Tutti.Node.Presence;
using Tutti.Node.Seams;
using Tutti.Node.Settings;
using Tutti.Node.Storage;
using Tutti.Node.Worker;

namespace Tutti.Node.Telemetry;

public sealed class MachineSource(TelemetryOptions options, TimeProvider clock, ILogger<MachineSource> logger,
    CurrentNode node, CurrentFactory factory, MeshNetworkStatus network, MeshMetrics mesh, MeshOptions config,
    PeerTable peers, NodeSettingsStore settings, NodeHealth health, JobWorker worker, AgentRegistry agents,
    IAppDataPaths paths, ICpuSampler cpu) : SampleSource(options, clock, 1000, logger)
{
    readonly Dictionary<string, long> previous = [];
    long? lastTick;
    double seconds;

    double? Rate(string key, long? counter)
    {
        if (counter is not long value) { previous.Remove(key); return null; }
        bool known = previous.TryGetValue(key, out var old);
        previous[key] = value;
        return known && value >= old && seconds > 0 ? Math.Round((value - old) / seconds, 2) : null;
    }

    static T? Try<T>(Func<T> read) where T : struct
    {
        try { return read(); }
        catch (Exception e) when (e is NotSupportedException or System.ComponentModel.Win32Exception
            or InvalidOperationException or IOException or UnauthorizedAccessException) { return null; }
    }

    Rows Interfaces(InterfaceSelection selection)
    {
        var rows = new List<object>();
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces().OrderBy(n => n.Id))
        {
            try
            {
                var addresses = nic.GetIPProperties().UnicastAddresses;
                var stats = nic.GetIPStatistics();
                var rx = Try(() => stats.BytesReceived);
                var tx = Try(() => stats.BytesSent);
                var errors = Try(() => stats.IncomingPacketsWithErrors);
                var dropped = Try(() => stats.IncomingPacketsDiscarded);
                var packets = Try(() => stats.UnicastPacketsReceived) + Try(() => stats.NonUnicastPacketsReceived);
                var total = packets + errors + dropped;
                rows.Add(new
                {
                    nic.Id, nic.Name, type = nic.NetworkInterfaceType.ToString(), state = nic.OperationalStatus.ToString(),
                    speedBps = Try(() => nic.Speed) is > 0 and var speed ? speed : (long?)null,
                    mesh = selection.Interfaces.Any(i => i.Name == nic.Name),
                    addresses = addresses.Take(6).Select(a => a.Address.ToString()).ToArray(), addressCount = addresses.Count,
                    rxBytes = rx, txBytes = tx, rxBytesPerSecond = Rate("rx:" + nic.Id, rx),
                    txBytesPerSecond = Rate("tx:" + nic.Id, tx), rxErrors = errors, rxDropped = dropped,
                    rxPackets = packets, txErrors = Try(() => stats.OutgoingPacketsWithErrors),
                    txDropped = Try(() => OperatingSystem.IsMacOS() ? -1 : stats.OutgoingPacketsDiscarded) is >= 0 and var drops ? drops : (long?)null,
                    lossPercent = total > 0 ? 100.0 * (errors + dropped) / total : null
                });
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or NotSupportedException)
            {
                rows.Add(new { nic.Id, nic.Name, state = nic.OperationalStatus.ToString() });
            }
        }
        return new(rows.ToArray());
    }

    public override IReadOnlyDictionary<int, Sample> Capture()
    {
        var tick = Clock.GetTimestamp();
        seconds = lastTick is long last ? Clock.GetElapsedTime(last, tick).TotalSeconds : 0;
        lastTick = tick;
        var now = Clock.GetUtcNow();
        var ms = now.ToUnixTimeMilliseconds();
        Sample Read(object data) => new(ms, 3000, data);
        using var process = Process.GetCurrentProcess();
        var gc = GC.GetGCMemoryInfo();
        var current = settings.Current;
        var membership = factory.Membership;
        var selection = network.Current;
        var links = peers.Snapshot().OrderBy(p => p.NodeId).ToArray();
        var installed = agents.Statuses.Count(a => a.Installed);
        int free = current.Slots - worker.RunningCount - worker.ClaimingCount;
        string? blocker = !health.CanJoinMesh ? "storage" : worker.Stopped ? "stopped" : !current.Accepting ? "paused" :
            installed == 0 ? "no-agent" : free <= 0 ? "full" : null;
        var drive = DriveInfo.GetDrives().Where(d => paths.DataDirectory.StartsWith(d.Name, StringComparison.OrdinalIgnoreCase))
            .MaxBy(d => d.Name.Length) ?? new DriveInfo(paths.DataDirectory);
        var available = Try(() => drive.AvailableFreeSpace);
        var size = Try(() => drive.TotalSize);
        var io = ProcessIo.Read(process);
        var sent = mesh.SentCount;
        var received = mesh.ReceivedCount;
        var cpuMs = (long)process.TotalProcessorTime.TotalMilliseconds;
        int cores = Environment.ProcessorCount;
        var started = new DateTimeOffset(process.StartTime);
        ThreadPool.GetAvailableThreads(out int threads, out int ports);
        return new Dictionary<int, Sample>
        {
            [1] = Read(new { nodeId = node.Identity?.NodeId, current.Name, HealthReport.Version,
                os = RuntimeInformation.OSDescription, osArch = RuntimeInformation.OSArchitecture.ToString(),
                processArch = RuntimeInformation.ProcessArchitecture.ToString(), framework = RuntimeInformation.FrameworkDescription,
                Environment.Is64BitProcess, Environment.Is64BitOperatingSystem }),
            [2] = Read(new { ready = blocker == null, blocker, storage = health.Storage.Status.ToString(),
                current.Accepting, current.Slots, running = worker.RunningCount, claiming = worker.ClaimingCount,
                free, installed, consented = current.ConsentedAt.HasValue, current.RetentionDays,
                startedMs = started.ToUnixTimeMilliseconds(), uptimeMs = (long)(now - started).TotalMilliseconds,
                hostUptimeMs = Environment.TickCount64 }),
            [3] = Read(new { pid = process.Id, process.ProcessName, threads = process.Threads.Count,
                handles = Try(() => process.HandleCount), process.WorkingSet64, process.PeakWorkingSet64,
                process.PrivateMemorySize64, process.VirtualMemorySize64, process.PeakVirtualMemorySize64,
                process.PagedMemorySize64, process.PeakPagedMemorySize64 }),
            [4] = Read(new { cores, hostPercent = cpu.ReadPercent(), processPercent = Rate("cpu", cpuMs) / (10 * cores),
                cpuMs, userMs = (long)process.UserProcessorTime.TotalMilliseconds,
                kernelMs = (long)process.PrivilegedProcessorTime.TotalMilliseconds, threads, ports,
                ThreadPool.ThreadCount, ThreadPool.PendingWorkItemCount, ThreadPool.CompletedWorkItemCount }),
            [5] = Read(new { workingBytes = process.WorkingSet64, gc.TotalAvailableMemoryBytes, gc.MemoryLoadBytes,
                gc.HighMemoryLoadThresholdBytes, gc.TotalCommittedBytes, gc.HeapSizeBytes, gc.FragmentedBytes,
                managedBytes = GC.GetTotalMemory(false), allocatedBytes = GC.GetTotalAllocatedBytes(),
                headroomBytes = Math.Max(0, gc.TotalAvailableMemoryBytes - gc.MemoryLoadBytes) }),
            [6] = Read(new { GCSettings.IsServerGC, latency = GCSettings.LatencyMode.ToString(),
                GC.MaxGeneration, gen0 = GC.CollectionCount(0), gen1 = GC.CollectionCount(1), gen2 = GC.CollectionCount(2),
                gc.PauseTimePercentage, gc.PinnedObjectsCount, gc.FinalizationPendingCount, gc.PromotedBytes,
                gc.Index, gc.Generation, gc.Concurrent, gc.Compacted, pauseMs = GC.GetTotalPauseDuration().TotalMilliseconds }),
            [7] = Read(new { availableBytes = available, totalBytes = size, freeBytes = Try(() => drive.TotalFreeSpace),
                usedPercent = size > 0 ? 100.0 * (size - available) / size : null, readBytes = io.Read,
                writtenBytes = io.Written, readBytesPerSecond = Rate("read", io.Read),
                writeBytesPerSecond = Rate("write", io.Written) }),
            [8] = Read(Interfaces(selection)),
            [9] = Read(new { factoryId = membership?.FactoryId, factoryName = membership?.Name, epoch = membership?.Epoch,
                joined = membership != null, selection.Mode, config.Group, config.MulticastPort, config.UnicastPort,
                interfaceCount = selection.Interfaces.Count, peerCount = links.Length,
                online = links.Count(p => p.Status == PeerStatus.Online), faulted = selection.Error != null }),
            [10] = Read(new Rows(links.Select(p => new { p.NodeId, p.Name, status = p.Status.ToString(),
                p.Address, p.Port, p.ProtocolVersion, p.TotalSlots, p.FreeSlots, p.Accepting, p.ClockSkew,
                p.Unreachable, p.Cpu, p.LatencyMs, running = p.RunningJobs.Count,
                lastSeenMs = p.LastSeen.ToUnixTimeMilliseconds(), silenceMs = (long)(now - p.LastSeen).TotalMilliseconds
            }).ToArray())),
            [11] = Read(new { sent, received, rejected = mesh.RejectedTotals().Values.Sum(),
                sentPerSecond = Rate("sent", sent), receivedPerSecond = Rate("received", received),
                authFailures = mesh.RejectedCount("auth-failed"), config.MaxDatagram,
                publisherEnabled = Options.Destination != null, listenerEnabled = Options.Listen != null })
        };
    }
}

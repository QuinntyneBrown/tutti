using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Tutti.Node.Seams;
using Tutti.Node.Workflows;

namespace Tutti.Testing;

public static class TestServices
{
    /// <summary>Replaces every seam with its in-memory fake (L2-057 AC1).</summary>
    public static IServiceCollection AddTuttiFakes(this IServiceCollection services, SimulatedNetwork? network = null, string nodeName = "node", FakeTimeProvider? time = null)
    {
        BlockRealWorld.Touch();
        time ??= new FakeTimeProvider(DateTimeOffset.UtcNow);
        network ??= new SimulatedNetwork(time, seed: 1);
        services.RemoveAll<TimeProvider>().AddSingleton<TimeProvider>(time).AddSingleton(time);
        services.RemoveAll<IAgentRunner>().AddSingleton<FakeAgentRunner>().AddSingleton<IAgentRunner>(sp => sp.GetRequiredService<FakeAgentRunner>());
        services.RemoveAll<IRealtimeNotifier>().AddSingleton(sp => new FakeRealtimeNotifier(sp.GetService<Tutti.Node.Realtime.RealtimeHub>())).AddSingleton<IRealtimeNotifier>(sp => sp.GetRequiredService<FakeRealtimeNotifier>());
        services.RemoveAll<IWorkspaceProvider>().AddSingleton<FakeWorkspaceProvider>().AddSingleton<IWorkspaceProvider>(sp => sp.GetRequiredService<FakeWorkspaceProvider>());
        services.RemoveAll<ISecretStore>().AddSingleton<FakeSecretStore>().AddSingleton<ISecretStore>(sp => sp.GetRequiredService<FakeSecretStore>());
        services.RemoveAll<IWorkflowMailer>().AddSingleton<FakeWorkflowMailer>().AddSingleton<IWorkflowMailer>(sp => sp.GetRequiredService<FakeWorkflowMailer>());
        services.RemoveAll<IProcessRunner>().AddSingleton<FakeProcessRunner>().AddSingleton<IProcessRunner>(sp => sp.GetRequiredService<FakeProcessRunner>());
        services.RemoveAll<IProcessEnvironment>().AddSingleton<FakeEnvironment>().AddSingleton<IProcessEnvironment>(sp => sp.GetRequiredService<FakeEnvironment>());
        services.RemoveAll<IDiskSpace>().AddSingleton<FakeDiskSpace>().AddSingleton<IDiskSpace>(sp => sp.GetRequiredService<FakeDiskSpace>());
        services.RemoveAll<ICpuSampler>().AddSingleton<FakeCpuSampler>().AddSingleton<ICpuSampler>(sp => sp.GetRequiredService<FakeCpuSampler>());
        services.RemoveAll<ISleepBlocker>().AddSingleton<FakePower>().AddSingleton<ISleepBlocker>(sp => sp.GetRequiredService<FakePower>());
        services.RemoveAll<IPowerSource>().AddSingleton<IPowerSource>(sp => sp.GetRequiredService<FakePower>());
        services.RemoveAll<INetworkInterfaces>().AddSingleton<FakeNetworkInterfaces>().AddSingleton<INetworkInterfaces>(sp => sp.GetRequiredService<FakeNetworkInterfaces>());
        services.RemoveAll<INetworkEvents>().AddSingleton<FakeNetworkEvents>().AddSingleton<INetworkEvents>(sp => sp.GetRequiredService<FakeNetworkEvents>());
        services.RemoveAll<IHostResolver>().AddSingleton<FakeHostResolver>().AddSingleton<IHostResolver>(sp => sp.GetRequiredService<FakeHostResolver>());
        services.RemoveAll<Tutti.Node.Tools.IToolTransport>().AddSingleton<Tutti.Node.Tools.ToolTransport>().AddSingleton<FakeToolTransport>().AddSingleton<Tutti.Node.Tools.IToolTransport>(sp => sp.GetRequiredService<FakeToolTransport>());
        services.RemoveAll<IMeshTransport>().AddSingleton(network).AddSingleton(_ => network.Join(nodeName));
        return services;
    }
}

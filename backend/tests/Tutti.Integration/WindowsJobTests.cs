// Traces to L2-031 AC5
using System.Diagnostics;
using System.Text;
using Tutti.Tray;

namespace Tutti.Integration;

public class WindowsJobTests
{
    [IntegrationFact]
    public async Task A_descendant_of_the_node_inherits_the_tray_crash_and_shutdown_policies()
    {
        if (!OperatingSystem.IsWindows()) return;

        // Query the grandchild's job. A runtime can change its own GetErrorMode() after launch.
        const string probe = """
            Add-Type -Name Native -Namespace Test -MemberDefinition '
                [DllImport("kernel32.dll")]
                public static extern bool QueryInformationJobObject(IntPtr job, int type, IntPtr info, uint size, IntPtr written);'
            $buffer = [Runtime.InteropServices.Marshal]::AllocHGlobal(144)
            try {
                if (![Test.Native]::QueryInformationJobObject([IntPtr]::Zero, 9, $buffer, 144, [IntPtr]::Zero)) { exit 1 }
                # LimitFlags follows two LARGE_INTEGER fields in JOBOBJECT_EXTENDED_LIMIT_INFORMATION.
                [Runtime.InteropServices.Marshal]::ReadInt32($buffer, 16)
            } finally { [Runtime.InteropServices.Marshal]::FreeHGlobal($buffer) }
            """;
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(probe));
        var info = new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true,
            ArgumentList = { "-NoProfile", "-NonInteractive", "-Command",
                $"$null = [Console]::ReadLine(); powershell.exe -NoProfile -NonInteractive -EncodedCommand {encoded}; exit $LASTEXITCODE" }
        };
        using var job = new WindowsJob(message => Assert.Fail(message));
        using var node = Process.Start(info)!;
        try
        {
            job.Add(node);
            node.StandardInput.Close(); // Release the parent only after it is in the job.
            await node.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(15));
            Assert.Equal(0, node.ExitCode);
            var flags = uint.Parse(await node.StandardOutput.ReadToEndAsync());
            Assert.Equal(0x2400u, flags & 0x2400u); // KILL_ON_JOB_CLOSE | DIE_ON_UNHANDLED_EXCEPTION
        }
        finally
        {
            if (!node.HasExited) node.Kill(entireProcessTree: true);
        }
    }
}

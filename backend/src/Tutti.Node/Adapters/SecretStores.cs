using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Tutti.Node.Seams;
using Tutti.Node.Storage;

namespace Tutti.Node.Adapters;

/// <summary>Chooses the operating system's credential store for the factory secret (L2-004).</summary>
public static class SecretStores
{
    public static ISecretStore ForCurrentPlatform(IAppDataPaths paths, ILoggerFactory loggers)
    {
        var fallback = new OwnerOnlyFileStore(Path.Combine(paths.DataDirectory, "secrets"), loggers.CreateLogger<OwnerOnlyFileStore>());
        if (OperatingSystem.IsWindows()) return new WindowsCredentialStore();
        if (OperatingSystem.IsMacOS()) return new MacKeychainStore();
        return new LinuxSecretServiceStore(fallback, loggers.CreateLogger<LinuxSecretServiceStore>());
    }

    /// <summary>Runs a tool with input on standard input, so secrets never appear on the command line.</summary>
    internal static async Task<(int Exit, string Output, string Error)> RunAsync(string file, IEnumerable<string> args, string? input, CancellationToken ct)
    {
        var info = new ProcessStartInfo(file)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var a in args) info.ArgumentList.Add(a);
        using var process = Process.Start(info) ?? throw new SecretStoreException($"{file} could not be started.");
        if (input is not null) await process.StandardInput.WriteAsync(input);
        process.StandardInput.Close();
        var output = process.StandardOutput.ReadToEndAsync(ct);
        var error = process.StandardError.ReadToEndAsync(ct);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        await process.WaitForExitAsync(timeout.Token);
        return (process.ExitCode, await output, await error);
    }
}

/// <summary>Windows Credential Manager: a generic credential per entry, for the current user (L2-004).</summary>
public sealed class WindowsCredentialStore : ISecretStore
{
    private const uint Generic = 1;
    private const uint PersistLocalMachine = 2;
    private const int NotFound = 1168;

    private static string Target(string name) => $"Tutti/{name}";

    public Task<byte[]?> ReadAsync(string name, CancellationToken cancellationToken)
    {
        RealWorldGuard.Check("the Windows Credential Manager");
        if (!CredRead(Target(name), Generic, 0, out var handle))
        {
            var code = Marshal.GetLastWin32Error();
            if (code == NotFound) return Task.FromResult<byte[]?>(null);
            throw new SecretStoreException($"Credential Manager could not read {name}.", new Win32Exception(code));
        }
        try
        {
            var credential = Marshal.PtrToStructure<Credential>(handle);
            var secret = new byte[credential.CredentialBlobSize];
            Marshal.Copy(credential.CredentialBlob, secret, 0, secret.Length);
            return Task.FromResult<byte[]?>(secret);
        }
        finally
        {
            CredFree(handle);
        }
    }

    public Task WriteAsync(string name, byte[] secret, CancellationToken cancellationToken)
    {
        RealWorldGuard.Check("the Windows Credential Manager");
        var blob = Marshal.AllocHGlobal(secret.Length);
        try
        {
            Marshal.Copy(secret, 0, blob, secret.Length);
            var credential = new Credential
            {
                Type = Generic,
                TargetName = Target(name),
                Comment = "Tutti factory secret",
                CredentialBlobSize = (uint)secret.Length,
                CredentialBlob = blob,
                Persist = PersistLocalMachine,
                UserName = Environment.UserName,
            };
            if (!CredWrite(ref credential, 0))
                throw new SecretStoreException($"Credential Manager could not store {name}.", new Win32Exception(Marshal.GetLastWin32Error()));
        }
        finally
        {
            Marshal.Copy(new byte[secret.Length], 0, blob, secret.Length); // leave no copy in freed memory
            Marshal.FreeHGlobal(blob);
        }
        return Task.CompletedTask;
    }

    public Task DeleteAsync(string name, CancellationToken cancellationToken)
    {
        RealWorldGuard.Check("the Windows Credential Manager");
        if (!CredDelete(Target(name), Generic, 0) && Marshal.GetLastWin32Error() is var code and not NotFound)
            throw new SecretStoreException($"Credential Manager could not delete {name}.", new Win32Exception(code));
        return Task.CompletedTask;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Credential
    {
        public uint Flags;
        public uint Type;
        public string TargetName;
        public string Comment;
        public long LastWritten;
        public uint CredentialBlobSize;
        public IntPtr CredentialBlob;
        public uint Persist;
        public uint AttributeCount;
        public IntPtr Attributes;
        public string? TargetAlias;
        public string UserName;
    }

    [DllImport("advapi32.dll", EntryPoint = "CredReadW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredRead(string target, uint type, uint flags, out IntPtr credential);

    [DllImport("advapi32.dll", EntryPoint = "CredWriteW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredWrite(ref Credential credential, uint flags);

    [DllImport("advapi32.dll", EntryPoint = "CredDeleteW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredDelete(string target, uint type, uint flags);

    [DllImport("advapi32.dll")]
    private static extern void CredFree(IntPtr buffer);
}

/// <summary>The macOS login keychain through <c>/usr/bin/security</c>; the secret goes in on standard input (L2-004).</summary>
public sealed class MacKeychainStore : ISecretStore
{
    private const string Tool = "/usr/bin/security";
    private const int NotFound = 44;

    public async Task<byte[]?> ReadAsync(string name, CancellationToken cancellationToken)
    {
        RealWorldGuard.Check("the macOS keychain");
        var (exit, output, error) = await SecretStores.RunAsync(Tool, ["find-generic-password", "-a", "tutti", "-s", name, "-w"], null, cancellationToken);
        if (exit == NotFound) return null;
        if (exit != 0) throw new SecretStoreException($"The keychain could not read {name}: {error.Trim()}");
        return Convert.FromHexString(output.Trim());
    }

    public async Task WriteAsync(string name, byte[] secret, CancellationToken cancellationToken)
    {
        RealWorldGuard.Check("the macOS keychain");
        // `security -i` reads commands from standard input, so the secret is not in the process list.
        var command = $"add-generic-password -U -a tutti -s {name} -l \"Tutti factory secret\" -w {Convert.ToHexString(secret)}\n";
        var (exit, _, error) = await SecretStores.RunAsync(Tool, ["-i"], command, cancellationToken);
        if (exit != 0 || error.Contains("error", StringComparison.OrdinalIgnoreCase))
            throw new SecretStoreException($"The keychain could not store {name}: {error.Trim()}");
    }

    public async Task DeleteAsync(string name, CancellationToken cancellationToken)
    {
        RealWorldGuard.Check("the macOS keychain");
        var (exit, _, error) = await SecretStores.RunAsync(Tool, ["delete-generic-password", "-a", "tutti", "-s", name], null, cancellationToken);
        if (exit is not 0 and not NotFound) throw new SecretStoreException($"The keychain could not delete {name}: {error.Trim()}");
    }
}

/// <summary>
/// The Linux Secret Service through <c>secret-tool</c>, falling back to an owner-only file when there is no
/// Secret Service session, for example on a headless server (L2-004).
/// </summary>
public sealed class LinuxSecretServiceStore(OwnerOnlyFileStore fallback, ILogger<LinuxSecretServiceStore> logger) : ISecretStore
{
    private const string Tool = "secret-tool";

    public async Task<byte[]?> ReadAsync(string name, CancellationToken cancellationToken)
    {
        RealWorldGuard.Check("the Linux Secret Service");
        try
        {
            var (exit, output, _) = await SecretStores.RunAsync(Tool, ["lookup", "service", "tutti", "entry", name], null, cancellationToken);
            if (exit == 0 && output.Trim().Length > 0) return Convert.FromBase64String(output.Trim());
        }
        catch (Win32Exception) { } // secret-tool is not installed
        return await fallback.ReadAsync(name, cancellationToken);
    }

    public async Task WriteAsync(string name, byte[] secret, CancellationToken cancellationToken)
    {
        RealWorldGuard.Check("the Linux Secret Service");
        try
        {
            var (exit, _, error) = await SecretStores.RunAsync(Tool,
                ["store", "--label=Tutti factory secret", "service", "tutti", "entry", name], Convert.ToBase64String(secret), cancellationToken);
            if (exit == 0) return;
            logger.LogWarning("No Secret Service is available ({Error}); the factory secret is kept in an owner-only file instead.", error.Trim());
        }
        catch (Win32Exception)
        {
            logger.LogWarning("secret-tool is not installed; the factory secret is kept in an owner-only file instead.");
        }
        await fallback.WriteAsync(name, secret, cancellationToken);
    }

    public async Task DeleteAsync(string name, CancellationToken cancellationToken)
    {
        RealWorldGuard.Check("the Linux Secret Service");
        try { await SecretStores.RunAsync(Tool, ["clear", "service", "tutti", "entry", name], null, cancellationToken); }
        catch (Win32Exception) { }
        await fallback.DeleteAsync(name, cancellationToken);
    }
}

/// <summary>
/// The fallback store: one file per entry with mode 0600 in a 0700 folder, outside the database, the logs and
/// the configuration (L2-004).
/// </summary>
public sealed class OwnerOnlyFileStore(string directory, ILogger<OwnerOnlyFileStore> logger) : ISecretStore
{
    private string PathOf(string name) => Path.Combine(directory, $"{name}.key");

    public async Task<byte[]?> ReadAsync(string name, CancellationToken cancellationToken)
    {
        RealWorldGuard.Check("the secrets folder");
        var path = PathOf(name);
        return File.Exists(path) ? await File.ReadAllBytesAsync(path, cancellationToken) : null;
    }

    public async Task WriteAsync(string name, byte[] secret, CancellationToken cancellationToken)
    {
        RealWorldGuard.Check("the secrets folder");
        if (OperatingSystem.IsWindows())
            Directory.CreateDirectory(directory);
        else
            Directory.CreateDirectory(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        var options = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        await using (var file = new FileStream(PathOf(name), options)) await file.WriteAsync(secret, cancellationToken);
        logger.LogWarning("The factory secret {Entry} is stored in an owner-only file in {Directory}.", name, directory);
    }

    public Task DeleteAsync(string name, CancellationToken cancellationToken)
    {
        RealWorldGuard.Check("the secrets folder");
        File.Delete(PathOf(name));
        return Task.CompletedTask;
    }
}

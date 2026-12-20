using System.Security.Cryptography;
using Microsoft.Extensions.Logging.Abstractions;
using Tutti.Node.Adapters;
using Tutti.Node.Seams;
using Tutti.Node.Storage;

namespace Tutti.Integration;

/// <summary>The real credential store of this operating system, and the file fallback (L2-004). Runs with TUTTI_INTEGRATION=1.</summary>
public class SecretStoreTests
{
    private static async Task RoundTrip(ISecretStore store)
    {
        var name = $"factory-test-{Guid.NewGuid()}";
        var secret = RandomNumberGenerator.GetBytes(32);
        try
        {
            Assert.Null(await store.ReadAsync(name, CancellationToken.None));
            await store.WriteAsync(name, secret, CancellationToken.None);
            Assert.Equal(secret, await store.ReadAsync(name, CancellationToken.None));
        }
        finally
        {
            await store.DeleteAsync(name, CancellationToken.None);
        }
        Assert.Null(await store.ReadAsync(name, CancellationToken.None));
    }

    [IntegrationFact]
    public Task The_platform_credential_store_keeps_and_deletes_a_secret() =>
        RoundTrip(SecretStores.ForCurrentPlatform(new AppDataPaths(Directory.CreateTempSubdirectory("tutti-secrets-").FullName), NullLoggerFactory.Instance));

    [IntegrationFact]
    public async Task The_file_fallback_keeps_the_secret_readable_only_by_its_owner()
    {
        var directory = Path.Combine(Directory.CreateTempSubdirectory("tutti-secrets-").FullName, "secrets");
        var store = new OwnerOnlyFileStore(directory, NullLogger<OwnerOnlyFileStore>.Instance);
        await store.DeleteAsync("never-written", CancellationToken.None); // no secrets folder yet
        await RoundTrip(store);

        await store.WriteAsync("probe", [1, 2, 3], CancellationToken.None);
        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Path.Combine(directory, "probe.key")));
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(directory));
        }
    }

    // 091: the DPAPI copy a node started at boot without the user's credentials can read.
    [IntegrationFact]
    public async Task The_windows_protected_file_keeps_the_secret_encrypted()
    {
        if (!OperatingSystem.IsWindows()) return;
        var directory = Path.Combine(Directory.CreateTempSubdirectory("tutti-secrets-").FullName, "secrets");
        var store = new WindowsProtectedFileStore(directory);
        await store.DeleteAsync("never-written", CancellationToken.None); // no secrets folder yet
        await RoundTrip(store);

        var secret = RandomNumberGenerator.GetBytes(32);
        await store.WriteAsync("probe", secret, CancellationToken.None);
        var bytes = await File.ReadAllBytesAsync(Path.Combine(directory, "probe.dpapi"));
        Assert.True(bytes.AsSpan().IndexOf(secret) < 0, "the secret is stored in the clear");
    }
}

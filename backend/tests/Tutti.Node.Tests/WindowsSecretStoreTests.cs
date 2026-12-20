using Microsoft.Extensions.Logging.Abstractions;
using Tutti.Node.Adapters;
using Tutti.Testing;

namespace Tutti.Node.Tests;

// L2-004, 091: on Windows the factory secret survives a restart even when Credential Manager forgets it (an S4U boot task).
public class WindowsSecretStoreTests
{
    private readonly FakeSecretStore _credentials = new();
    private readonly FakeSecretStore _file = new();
    private WindowsSecretStore Store() => new(_credentials, _file, NullLogger<WindowsSecretStore>.Instance);

    [Fact]
    public async Task A_secret_is_written_to_both_stores()
    {
        await Store().WriteAsync("factory-a", [1, 2, 3], CancellationToken.None);

        Assert.Equal([1, 2, 3], _credentials.Secrets["factory-a"]);
        Assert.Equal([1, 2, 3], _file.Secrets["factory-a"]);
    }

    [Fact]
    public async Task A_secret_Credential_Manager_forgot_is_read_from_the_protected_copy()
    {
        await Store().WriteAsync("factory-a", [1, 2, 3], CancellationToken.None);
        _credentials.Secrets.Clear(); // the reboot

        Assert.Equal([1, 2, 3], await Store().ReadAsync("factory-a", CancellationToken.None));
    }

    [Fact]
    public async Task A_failing_Credential_Manager_still_keeps_the_protected_copy()
    {
        _credentials.FailWrites = true;

        await Store().WriteAsync("factory-a", [4, 5], CancellationToken.None);

        Assert.Equal([4, 5], await Store().ReadAsync("factory-a", CancellationToken.None));
    }

    [Fact]
    public async Task Deleting_removes_both_copies()
    {
        await Store().WriteAsync("factory-a", [1], CancellationToken.None);

        await Store().DeleteAsync("factory-a", CancellationToken.None);

        Assert.Empty(_credentials.Secrets);
        Assert.Empty(_file.Secrets);
        Assert.Null(await Store().ReadAsync("factory-a", CancellationToken.None));
    }
}

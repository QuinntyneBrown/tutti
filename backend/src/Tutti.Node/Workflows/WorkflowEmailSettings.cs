using System.Net.Mail;
using System.Text.Json;
using Tutti.Node.Seams;

namespace Tutti.Node.Workflows;

/// <summary>Local to one computer. Never include this object in API responses, workflow definitions or logs.</summary>
public sealed class WorkflowEmailAccount
{
    public required string Email { get; init; }
    public required string Host { get; init; }
    public required int Port { get; init; }
    public required string Username { get; init; }
    public required string Password { get; init; }

    internal void Validate()
    {
        if (!Valid(Email, 254) || !MailAddress.TryCreate(Email, out var address) || address.Address != Email)
            throw new WorkflowException("Enter one email address to send and receive alerts.");
        if (!Valid(Host, 253) || Uri.CheckHostName(Host) == UriHostNameType.Unknown)
            throw new WorkflowException("Enter an SMTP host without a protocol or port.");
        if (Port is < 1 or > 65535 or 465)
            throw new WorkflowException("Use a STARTTLS port from 1 to 65535, usually 587. Port 465 uses implicit TLS.");
        if (!Valid(Username, 320) || !Valid(Password, 512))
            throw new WorkflowException("Enter the SMTP username and app password.");

        static bool Valid(string? value, int max) =>
            !string.IsNullOrWhiteSpace(value) && value.Length <= max && !value.Any(char.IsControl);
    }
}

public sealed class WorkflowEmailSettings(ISecretStore secrets)
{
    private const string Key = "tutti-workflow-email";
    private readonly SemaphoreSlim _gate = new(1, 1);

    internal async Task<WorkflowEmailAccount?> ReadAsync(CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var bytes = await secrets.ReadAsync(Key, ct);
            return bytes is null ? null : JsonSerializer.Deserialize<WorkflowEmailAccount>(bytes, WorkflowDefinition.Json);
        }
        finally { _gate.Release(); }
    }

    internal async Task SaveAsync(WorkflowEmailAccount? account, CancellationToken ct)
    {
        account?.Validate();
        var bytes = account is null ? null : JsonSerializer.SerializeToUtf8Bytes(account, WorkflowDefinition.Json);
        // Leave room for hex encoding in the macOS Keychain command and for the Windows credential limit.
        if (bytes?.Length > 1700) throw new WorkflowException("The email settings are too long to store.");
        await _gate.WaitAsync(ct);
        try
        {
            if (bytes is null) await secrets.DeleteAsync(Key, ct);
            else await secrets.WriteAsync(Key, bytes, ct);
        }
        finally { _gate.Release(); }
    }
}

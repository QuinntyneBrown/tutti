using System.Net;
using System.Security.Cryptography;
using Tutti.Node.Ledger;
using Tutti.Node.Mesh;
using Tutti.Node.Presence;

namespace Tutti.Node.Factory;

public sealed record RotationResult(FactoryMembership? Membership, IReadOnlyList<Guid> Unreachable, bool NotMember, bool SecretChanged);

/// <summary>
/// Rotates the factory secret (L2-007): the new secret goes to every online peer under the old key, every node
/// accepts the old key for 60 s, and the larger (epoch, factory ID) wins when two rotations meet.
/// </summary>
public sealed class SecretRotationService(
    CurrentFactory current,
    FactoryService factories,
    MeshSession session,
    PeerTable peers,
    LedgerClock clock,
    TimeProvider time,
    ILogger<SecretRotationService> logger)
{
    public static readonly TimeSpan Grace = TimeSpan.FromSeconds(60);
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task<RotationResult> RotateAsync(CancellationToken cancellationToken)
    {
        if (current.Membership is not { } from) return new(null, [], NotMember: true, false);
        if (current.SecretChanged) return new(null, [], false, SecretChanged: true);

        var secret = RandomNumberGenerator.GetBytes(FactoryService.SecretBytes);
        var epoch = clock.Now();
        var mesh = session.Current;
        var newId = FactoryService.DeriveId(secret);
        var newKey = MeshKey.Derive(secret);
        FactoryMembership rotated;

        await _gate.WaitAsync(cancellationToken);
        try
        {
            rotated = await factories.StoreRotationAsync(from, secret, epoch, cancellationToken);
            // Peers that switch before this node does must still be heard.
            mesh?.Codec?.Accept(newId, newKey, time.GetUtcNow() + Grace);
        }
        finally
        {
            _gate.Release();
        }

        var unreachable = new List<Guid>();
        if (mesh is not null)
        {
            var targets = peers.Snapshot().Where(p => p.Status is PeerStatus.Online or PeerStatus.Suspect).ToList();
            var sends = targets.Select(async p =>
            {
                var delivery = await mesh.Messenger.SendAsync(p.NodeId, new IPEndPoint(IPAddress.Parse(p.Address), p.Port),
                    new SecretRotation(secret, epoch), cancellationToken);
                if (delivery != Delivery.Delivered) lock (unreachable) unreachable.Add(p.NodeId);
            });
            await Task.WhenAll(sends);
        }

        await _gate.WaitAsync(CancellationToken.None);
        try
        {
            // A larger rotation that arrived meanwhile has already been applied, and wins.
            if (current.Membership is { } now && Wins(now.Epoch, now.FactoryId, epoch, newId))
            {
                logger.LogInformation("A concurrent rotation ({FactoryId}) won over this one", now.FactoryId);
                return new(now, unreachable, false, false);
            }
            mesh?.Codec?.Switch(newId, newKey, Grace);
            current.Rotate(rotated);
        }
        finally
        {
            _gate.Release();
        }
        logger.LogInformation("Rotated the factory secret: factory {FactoryName} is now {FactoryId}; {Unreachable} peers unreachable",
            rotated.Name, newId, unreachable.Count);
        return new(rotated, unreachable, false, false);
    }

    /// <summary>Applies a rotation sent by a peer, if it is larger than this node's own (L2-007 AC1).</summary>
    public async Task ApplyAsync(SecretRotation rotation, EnvelopeCodec codec, CancellationToken cancellationToken)
    {
        if (rotation.NewSecret.Length != FactoryService.SecretBytes) return;
        var newId = FactoryService.DeriveId(rotation.NewSecret);

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (current.Membership is not { } from || current.SecretChanged) return;
            if (!Wins(rotation.Epoch, newId, from.Epoch, from.FactoryId)) return; // not newer than what this node holds

            var rotated = await factories.StoreRotationAsync(from, rotation.NewSecret, rotation.Epoch, cancellationToken);
            codec.Switch(newId, MeshKey.Derive(rotation.NewSecret), Grace);
            current.Rotate(rotated);
            logger.LogInformation("The factory secret was rotated by a peer: factory {FactoryName} is now {FactoryId}", rotated.Name, newId);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>True when (epoch, id) is larger than (otherEpoch, otherId); the order every node agrees on.</summary>
    public static bool Wins(long epoch, Guid id, long otherEpoch, Guid otherId) =>
        epoch > otherEpoch || (epoch == otherEpoch && id.CompareTo(otherId) > 0);
}

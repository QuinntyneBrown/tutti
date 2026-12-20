using Tutti.Node.Settings;
using Tutti.Node.Storage;

namespace Tutti.Node.Presence;

/// <summary>
/// A computer's name from its ID, for a job's answer (L2-080: "Running on <computer>"): this computer's own name from its
/// settings, or a peer's from the peer table. A client token can't read the peers, so the answer carries the name.
/// </summary>
public sealed class ComputerNames(CurrentNode current, NodeSettingsStore settings, PeerTable peers)
{
    public string? NameOf(Guid? node) => node switch
    {
        null => null,
        { } id when id == current.Identity?.NodeId => settings.Current.Name,
        { } id => peers.Snapshot().FirstOrDefault(p => p.NodeId == id)?.Name,
    };
}

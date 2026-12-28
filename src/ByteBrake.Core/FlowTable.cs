using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

namespace ByteBrake.Core;

/// <summary>
/// A connection seen from this PC. <see cref="Remote"/> is null for an open UDP port,
/// because Windows lists only its local side.
/// </summary>
public readonly record struct Flow(ProtocolType Protocol, IPEndPoint Local, IPEndPoint? Remote)
{
    public static Flow FromPacket(PacketHeader packet, bool isOutbound) => isOutbound
        ? new(packet.Protocol, packet.Source, packet.Destination)
        : new(packet.Protocol, packet.Destination, packet.Source);
}

/// <summary>Finds the process that owns a connection. Safe to use from several threads.</summary>
public sealed class FlowTable
{
    private const int Unknown = 0;

    // Connections opened while we are running. Kept up to date by Add and Remove.
    private readonly ConcurrentDictionary<Flow, int> _flows = new();

    // Copy of what Windows had open at one moment. Always replaced as a whole, so it cannot grow.
    private volatile Dictionary<Flow, int> _snapshot = [];

    public void Add(Flow flow, int processId) => _flows[flow] = processId;

    /// <summary>Does nothing when another process already reuses the same addresses and ports.</summary>
    public void Remove(Flow flow, int processId) => _flows.TryRemove(new(flow, processId));

    public void ReplaceSnapshot(IEnumerable<(Flow Flow, int ProcessId)> connections)
    {
        var snapshot = new Dictionary<Flow, int>();
        foreach (var (flow, processId) in connections)
        {
            // Several processes can share a UDP port. The owner is then unclear, so do not guess.
            if (!snapshot.TryAdd(flow, processId) && snapshot[flow] != processId)
                snapshot[flow] = Unknown;
        }

        _snapshot = snapshot;
    }

    public bool TryGetOwner(Flow flow, out int processId)
    {
        var snapshot = _snapshot;
        if (!_flows.TryGetValue(flow, out processId) && !snapshot.TryGetValue(flow, out processId) && flow.Protocol == ProtocolType.Udp)
            processId = FindUdpPortOwner(snapshot, flow.Local);

        return processId != Unknown;
    }

    private static int FindUdpPortOwner(Dictionary<Flow, int> snapshot, IPEndPoint local)
    {
        // The most specific address first. A port opened on IPv6Any can also receive IPv4.
        IPAddress[] addresses = local.AddressFamily == AddressFamily.InterNetwork
            ? [local.Address, IPAddress.Any, IPAddress.IPv6Any]
            : [local.Address, IPAddress.IPv6Any];

        foreach (var address in addresses)
        {
            if (snapshot.TryGetValue(new(ProtocolType.Udp, new(address, local.Port), null), out int processId))
                return processId;
        }

        return Unknown;
    }
}

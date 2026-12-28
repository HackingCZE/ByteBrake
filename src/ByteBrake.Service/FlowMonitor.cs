using System.ComponentModel;
using System.Net.Sockets;
using ByteBrake.Core;

namespace ByteBrake.Service;

/// <summary>Knows which process owns each TCP and UDP connection, both new ones and those already open.</summary>
internal sealed class FlowMonitor : IDisposable
{
    private const int RefreshIntervalMs = 1000;

    private readonly FlowTable _flows = new();
    private readonly WinDivertHandle _driver;
    private readonly Thread _listener;
    private long _nextRefresh;

    public FlowMonitor()
    {
        _driver = WinDivertHandle.Open("(tcp or udp) and !loopback", WinDivertLayer.Flow, WinDivertFlags.Sniff | WinDivertFlags.ReceiveOnly);
        _listener = new Thread(Listen) { IsBackground = true, Name = "Flow listener" };
        _listener.Start();

        // Only now, so a connection opened in the meantime is found by one of the two.
        RefreshSnapshot();
    }

    /// <summary>Call from one thread only.</summary>
    public bool TryGetOwner(Flow flow, out int processId)
    {
        if (_flows.TryGetOwner(flow, out processId))
            return true;
        if (flow.Protocol is not (ProtocolType.Tcp or ProtocolType.Udp) || Environment.TickCount64 < _nextRefresh)
            return false;

        RefreshSnapshot();
        return _flows.TryGetOwner(flow, out processId);
    }

    public void Dispose()
    {
        _driver.StopReceiving();
        _listener.Join();
        _driver.Dispose();
    }

    private void Listen()
    {
        while (_driver.Receive([], out _, out var address))
        {
            var (flow, processId) = address.ReadFlow();
            if (address.Event == WinDivertEvent.FlowEstablished)
                _flows.Add(flow, processId);
            else if (address.Event == WinDivertEvent.FlowDeleted)
                _flows.Remove(flow, processId);
        }
    }

    private void RefreshSnapshot()
    {
        _nextRefresh = Environment.TickCount64 + RefreshIntervalMs;
        try
        {
            _flows.ReplaceSnapshot(ConnectionTable.Read());
        }
        catch (Win32Exception)
        {
            // Keep the previous copy. The next unknown packet tries again.
        }
    }
}

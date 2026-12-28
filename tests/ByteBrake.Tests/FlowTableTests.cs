using System.Net;
using System.Net.Sockets;
using ByteBrake.Core;
using Xunit;

namespace ByteBrake.Tests;

public class FlowTableTests
{
    private static readonly Flow Tcp = CreateFlow(ProtocolType.Tcp, "192.168.0.2:50000", "1.2.3.4:443");
    private static readonly Flow Udp = CreateFlow(ProtocolType.Udp, "192.168.0.2:50000", "1.2.3.4:443");

    private readonly FlowTable _table = new();

    [Theory]
    [InlineData(true, "192.168.0.2:50000", "1.2.3.4:443")]
    [InlineData(false, "1.2.3.4:443", "192.168.0.2:50000")]
    public void BothDirectionsAreTheSameFlow(bool isOutbound, string source, string destination)
    {
        var packet = new PacketHeader(ProtocolType.Tcp, IPEndPoint.Parse(source), IPEndPoint.Parse(destination));

        Assert.Equal(Tcp, Flow.FromPacket(packet, isOutbound));
    }

    [Fact]
    public void ForgetsClosedFlow()
    {
        _table.Add(Tcp, 10);
        Assert.Equal(10, FindOwner(Tcp));

        _table.Remove(Tcp, 10);
        Assert.Null(FindOwner(Tcp));
    }

    [Fact]
    public void LateCloseKeepsNewOwner()
    {
        _table.Add(Tcp, 10);
        _table.Add(Tcp, 20);
        _table.Remove(Tcp, 10);

        Assert.Equal(20, FindOwner(Tcp));
    }

    [Fact]
    public void NewFlowWinsOverSnapshot()
    {
        _table.ReplaceSnapshot([(Tcp, 10)]);
        Assert.Equal(10, FindOwner(Tcp));

        _table.Add(Tcp, 20);
        Assert.Equal(20, FindOwner(Tcp));
    }

    [Fact]
    public void NewSnapshotForgetsOldOne()
    {
        _table.ReplaceSnapshot([(Tcp, 10)]);
        _table.ReplaceSnapshot([]);

        Assert.Null(FindOwner(Tcp));
    }

    [Theory]
    [InlineData("192.168.0.2:50000", 10)]
    [InlineData("0.0.0.0:50000", 10)]
    [InlineData("[::]:50000", 10)]
    [InlineData("0.0.0.0:50001", null)]
    [InlineData("192.168.0.3:50000", null)]
    public void FindsUdpOwnerByLocalPort(string openPort, int? expected)
    {
        _table.ReplaceSnapshot([(CreateFlow(ProtocolType.Udp, openPort, null), 10)]);

        Assert.Equal(expected, FindOwner(Udp));
        Assert.Null(FindOwner(Tcp));
    }

    [Fact]
    public void SpecificUdpAddressWins()
    {
        _table.ReplaceSnapshot([
            (CreateFlow(ProtocolType.Udp, "0.0.0.0:50000", null), 10),
            (CreateFlow(ProtocolType.Udp, "192.168.0.2:50000", null), 20)]);

        Assert.Equal(20, FindOwner(Udp));
    }

    [Fact]
    public void SharedUdpPortIsUnknown()
    {
        var port = CreateFlow(ProtocolType.Udp, "0.0.0.0:50000", null);
        _table.ReplaceSnapshot([(port, 10), (port, 20), (port, 10)]);

        Assert.Null(FindOwner(Udp));
    }

    private int? FindOwner(Flow flow) => _table.TryGetOwner(flow, out int processId) ? processId : null;

    private static Flow CreateFlow(ProtocolType protocol, string local, string? remote) =>
        new(protocol, IPEndPoint.Parse(local), remote is null ? null : IPEndPoint.Parse(remote));
}

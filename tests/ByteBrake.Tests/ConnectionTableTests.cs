using System.Net;
using System.Net.Sockets;
using ByteBrake.Core;
using ByteBrake.Service;
using Xunit;

namespace ByteBrake.Tests;

// These tests open real connections inside this PC and look for them in the Windows tables.
public class ConnectionTableTests
{
    [Theory]
    [InlineData("127.0.0.1", "127.0.0.1")]
    [InlineData("::1", "::1")]
    [InlineData("::", "127.0.0.1")] // IPv4 connection to a program that listens on IPv6 and IPv4
    public void FindsBothSidesOfTcpConnection(string listenAddress, string connectAddress)
    {
        var listenOn = IPAddress.Parse(listenAddress);
        using var listener = new Socket(listenOn.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
        if (listenOn.Equals(IPAddress.IPv6Any))
            listener.DualMode = true;
        listener.Bind(new IPEndPoint(listenOn, 0));
        listener.Listen();
        var server = new IPEndPoint(IPAddress.Parse(connectAddress), ((IPEndPoint)listener.LocalEndPoint!).Port);

        using var client = new Socket(server.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
        client.Connect(server);
        var clientSide = (IPEndPoint)client.LocalEndPoint!;

        Assert.Equal(Environment.ProcessId, FindOwner(new(ProtocolType.Tcp, clientSide, server)));
        Assert.Equal(Environment.ProcessId, FindOwner(new(ProtocolType.Tcp, server, clientSide)));
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("0.0.0.0")]
    [InlineData("::1")]
    [InlineData("::")]
    public void FindsUdpPort(string address)
    {
        using var client = new UdpClient(new IPEndPoint(IPAddress.Parse(address), 0));
        var local = (IPEndPoint)client.Client.LocalEndPoint!;

        Assert.Equal(Environment.ProcessId, FindOwner(new(ProtocolType.Udp, local, IPEndPoint.Parse("1.2.3.4:443"))));
    }

    private static int? FindOwner(Flow flow)
    {
        var table = new FlowTable();
        table.ReplaceSnapshot(ConnectionTable.Read());
        return table.TryGetOwner(flow, out int processId) ? processId : null;
    }
}

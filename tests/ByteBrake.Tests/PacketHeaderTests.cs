using System.Net;
using System.Net.Sockets;
using ByteBrake.Core;
using Xunit;

namespace ByteBrake.Tests;

public class PacketHeaderTests
{
    // Ports 443 and 50000, as the first bytes after the IP header.
    private const string Ports = "01BBC350";

    [Theory]
    [InlineData("45000018000000004006000001020304C0A80002" + Ports, ProtocolType.Tcp, 443, 50000)]
    [InlineData("4600001C000000004011000001020304C0A8000201010101" + Ports, ProtocolType.Udp, 443, 50000)] // with IP options
    [InlineData("45000018000000014006000001020304C0A80002" + Ports, ProtocolType.Tcp, 0, 0)] // later fragment
    [InlineData("45000018000000004001000001020304C0A80002" + Ports, ProtocolType.Icmp, 0, 0)]
    public void ReadsIPv4(string packet, ProtocolType protocol, int sourcePort, int destinationPort)
    {
        Assert.True(PacketHeader.TryParse(Convert.FromHexString(packet), out var header));
        Assert.Equal(new(protocol, new(IPAddress.Parse("1.2.3.4"), sourcePort), new(IPAddress.Parse("192.168.0.2"), destinationPort)), header);
    }

    [Fact]
    public void ReadsIPv6()
    {
        string packet = "6000000000041140" + "20010DB8000000000000000000000001" + "20010DB8000000000000000000000002" + Ports;

        Assert.True(PacketHeader.TryParse(Convert.FromHexString(packet), out var header));
        Assert.Equal(new(ProtocolType.Udp, IPEndPoint.Parse("[2001:db8::1]:443"), IPEndPoint.Parse("[2001:db8::2]:50000")), header);
    }

    [Theory]
    [InlineData("")]
    [InlineData("4500")] // too short
    [InlineData("4F000014000000004006000001020304C0A80002")] // claims a longer header than the packet
    [InlineData("60000000")]
    [InlineData("00000000")]
    public void RejectsDamagedPackets(string packet)
    {
        Assert.False(PacketHeader.TryParse(Convert.FromHexString(packet), out _));
    }
}

using System.ComponentModel;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using ByteBrake.Service;
using Xunit;

namespace ByteBrake.Tests;

public class WinDivertTests
{
    [Fact]
    public void AddressHasNativeSize()
    {
        Assert.Equal(80, Unsafe.SizeOf<WinDivertAddress>());
    }

    [Theory]
    [InlineData(0x02, true, false, false)]
    [InlineData(0x04, false, true, false)]
    [InlineData(0x10, false, false, true)]
    public void AddressReadsFlags(byte flags, bool outbound, bool loopback, bool ipv6)
    {
        var bytes = new byte[80];
        bytes[10] = flags; // after the timestamp (8), layer (1) and event (1)

        var address = MemoryMarshal.Read<WinDivertAddress>(bytes);

        Assert.Equal((outbound, loopback, ipv6), (address.IsOutbound, address.IsLoopback, address.IsIPv6));
    }

    [Theory]
    [InlineData("04030201FFFF00000000000000000000", "1.2.3.4")]
    [InlineData("0100000000000000" + "00000000B80D0120", "2001:db8::1")]
    public void AddressReadsFlow(string addressBytes, string expectedAddress)
    {
        var bytes = new byte[80];
        bytes[9] = 1; // event
        bytes[32] = 10; // process ID
        Convert.FromHexString(addressBytes).CopyTo(bytes, 36); // local address
        Convert.FromHexString(addressBytes).CopyTo(bytes, 52); // remote address
        Convert.FromHexString("50C3BB01").CopyTo(bytes, 68); // ports 50000 and 443
        bytes[72] = 6; // TCP

        var address = MemoryMarshal.Read<WinDivertAddress>(bytes);

        var ip = IPAddress.Parse(expectedAddress);
        Assert.Equal(WinDivertEvent.FlowEstablished, address.Event);
        Assert.Equal((new(ProtocolType.Tcp, new(ip, 50000), new(ip, 443)), 10), address.ReadFlow());
    }

    [Theory]
    [InlineData(2, "missing")]
    [InlineData(5, "Administrator rights")]
    [InlineData(1275, "blocked")]
    [InlineData(9999, "9999")]
    public void ErrorsHaveClearMessages(int error, string expected)
    {
        var exception = WinDivertHandle.CreateException(error);

        Assert.Equal(error, exception.NativeErrorCode);
        Assert.Contains(expected, exception.Message);
    }

    // WinDivert checks the filter before it touches the driver, so this calls the real DLL without administrator rights.
    [Fact]
    public void InvalidFilterIsRejectedByTheDll()
    {
        var exception = Assert.Throws<Win32Exception>(
            () => WinDivertHandle.Open("not a filter", WinDivertLayer.Network, WinDivertFlags.Sniff));

        Assert.Equal(87, exception.NativeErrorCode);
    }
}

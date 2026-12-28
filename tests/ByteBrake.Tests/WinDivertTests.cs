using System.ComponentModel;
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

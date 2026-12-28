using System.ComponentModel;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using ByteBrake.Core;
using Microsoft.Win32.SafeHandles;

namespace ByteBrake.Service;

// The only file that calls WinDivert. Values and layouts mirror windivert.h 2.2.2.

internal enum WinDivertLayer
{
    Network = 0,
    Flow = 2,
}

internal enum WinDivertEvent : byte
{
    FlowEstablished = 1,
    FlowDeleted = 2,
}

[Flags]
internal enum WinDivertFlags : ulong
{
    None = 0,
    /// <summary>Copy packets instead of holding them, so traffic is not affected.</summary>
    Sniff = 0x1,
    ReceiveOnly = 0x4,
}

/// <summary>Describes a received packet or flow event. Pass it back unchanged when sending a packet on.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct WinDivertAddress
{
    private long _timestamp;
    private uint _bits;
    private uint _reserved;
    private fixed byte _layerData[64];

    public readonly WinDivertEvent Event => (WinDivertEvent)(byte)(_bits >> 8);
    public readonly bool IsOutbound => (_bits & (1u << 17)) != 0;
    public readonly bool IsLoopback => (_bits & (1u << 18)) != 0;
    public readonly bool IsIPv6 => (_bits & (1u << 20)) != 0;

    /// <summary>Reads WINDIVERT_DATA_FLOW. Only valid for events from <see cref="WinDivertLayer.Flow"/>.</summary>
    public readonly (Flow Flow, int ProcessId) ReadFlow()
    {
        fixed (byte* start = _layerData)
        {
            var data = new ReadOnlySpan<byte>(start, 64);
            var local = new IPEndPoint(ReadAddress(data[20..36]), MemoryMarshal.Read<ushort>(data[52..]));
            var remote = new IPEndPoint(ReadAddress(data[36..52]), MemoryMarshal.Read<ushort>(data[54..]));
            return (new((ProtocolType)data[56], local, remote), MemoryMarshal.Read<int>(data[16..]));
        }
    }

    // WinDivert stores an address as one 128-bit number, so its bytes are in reverse order.
    private static IPAddress ReadAddress(ReadOnlySpan<byte> bytes)
    {
        Span<byte> reversed = stackalloc byte[16];
        bytes.CopyTo(reversed);
        reversed.Reverse();
        var address = new IPAddress(reversed);
        return address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
    }
}

internal sealed partial class WinDivertHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    /// <summary>Largest packet WinDivert can return (WINDIVERT_MTU_MAX).</summary>
    public const int MaxPacketSize = 40 + 0xFFFF;

    private const int ErrorFileNotFound = 2;
    private const int ErrorNoData = 232;
    private const int ShutdownReceive = 1;

    public WinDivertHandle() : base(ownsHandle: true)
    {
    }

    public static WinDivertHandle Open(string filter, WinDivertLayer layer, WinDivertFlags flags, short priority = 0)
    {
        WinDivertHandle handle;
        try
        {
            handle = WinDivertOpen(filter, layer, priority, flags);
        }
        catch (DllNotFoundException)
        {
            throw CreateException(ErrorFileNotFound);
        }

        return handle.IsInvalid ? throw CreateException(Marshal.GetLastPInvokeError()) : handle;
    }

    /// <summary>Waits for a packet. Returns false after <see cref="StopReceiving"/>, once the queue is empty.</summary>
    public bool Receive(Span<byte> buffer, out int length, out WinDivertAddress address)
    {
        bool received = WinDivertRecv(this, buffer, (uint)buffer.Length, out uint receivedLength, out address);
        length = (int)receivedLength;
        if (received)
            return true;

        int error = Marshal.GetLastPInvokeError();
        return error == ErrorNoData ? false : throw CreateException(error);
    }

    public void Send(ReadOnlySpan<byte> packet, in WinDivertAddress address)
    {
        if (!WinDivertSend(this, packet, (uint)packet.Length, out _, address))
            throw CreateException(Marshal.GetLastPInvokeError());
    }

    /// <summary>Ends a waiting <see cref="Receive"/>. Without it, closing waits for the next packet.</summary>
    public void StopReceiving()
    {
        if (!WinDivertShutdown(this, ShutdownReceive))
            throw CreateException(Marshal.GetLastPInvokeError());
    }

    protected override bool ReleaseHandle() => WinDivertClose(handle);

    internal static Win32Exception CreateException(int error) => error switch
    {
        ErrorFileNotFound => new(error, "WinDivert.dll or WinDivert64.sys is missing. Antivirus software may have removed it."),
        5 => new(error, "Administrator rights are required to capture network traffic."),
        577 => new(error, "Windows rejected the signature of the WinDivert driver."),
        654 => new(error, "Another program has loaded an incompatible version of WinDivert. Close it or restart the PC."),
        1275 => new(error, "Windows or security software blocked the WinDivert driver."),
        1753 => new(error, "The Windows service \"Base Filtering Engine\" is disabled. WinDivert needs it."),
        _ => new(error, $"WinDivert failed with error {error}: {Marshal.GetPInvokeErrorMessage(error)}"),
    };

    [LibraryImport("WinDivert.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)]
    private static partial WinDivertHandle WinDivertOpen(string filter, WinDivertLayer layer, short priority, WinDivertFlags flags);

    [LibraryImport("WinDivert.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool WinDivertRecv(WinDivertHandle handle, Span<byte> packet, uint packetLength, out uint receivedLength, out WinDivertAddress address);

    [LibraryImport("WinDivert.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool WinDivertSend(WinDivertHandle handle, ReadOnlySpan<byte> packet, uint packetLength, out uint sentLength, in WinDivertAddress address);

    [LibraryImport("WinDivert.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool WinDivertShutdown(WinDivertHandle handle, int how);

    [LibraryImport("WinDivert.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool WinDivertClose(IntPtr handle);
}

using System.Buffers.Binary;
using System.ComponentModel;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using ByteBrake.Core;

namespace ByteBrake.Service;

/// <summary>Reads all open TCP and UDP connections and their owners from Windows.</summary>
internal static partial class ConnectionTable
{
    private const int IPv4 = 2;
    private const int IPv6 = 23;
    private const int TcpTableOwnerPidAll = 5;
    private const int UdpTableOwnerPid = 1;
    private const int ErrorInsufficientBuffer = 122;

    // Byte offsets inside one table row. UDP rows have no remote side.
    private readonly record struct RowLayout(int Size, int LocalAddress, int LocalPort, int ProcessId, int? RemoteAddress = null, int? RemotePort = null);

    public static List<(Flow Flow, int ProcessId)> Read()
    {
        var connections = new List<(Flow, int)>();
        AddRows(connections, ProtocolType.Tcp, IPv4, new(24, 4, 8, 20, 12, 16)); // MIB_TCPROW_OWNER_PID
        AddRows(connections, ProtocolType.Tcp, IPv6, new(56, 0, 20, 52, 24, 44)); // MIB_TCP6ROW_OWNER_PID
        AddRows(connections, ProtocolType.Udp, IPv4, new(12, 0, 4, 8)); // MIB_UDPROW_OWNER_PID
        AddRows(connections, ProtocolType.Udp, IPv6, new(28, 0, 20, 24)); // MIB_UDP6ROW_OWNER_PID
        return connections;
    }

    private static void AddRows(List<(Flow, int)> connections, ProtocolType protocol, int addressFamily, RowLayout layout)
    {
        ReadOnlySpan<byte> table = ReadTable(protocol, addressFamily);
        int count = MemoryMarshal.Read<int>(table);
        var rows = table[sizeof(int)..];

        for (int i = 0; i < count; i++)
        {
            var row = rows.Slice(i * layout.Size, layout.Size);
            var local = ReadEndPoint(row, addressFamily, layout.LocalAddress, layout.LocalPort);
            var remote = layout is { RemoteAddress: int address, RemotePort: int port } ? ReadEndPoint(row, addressFamily, address, port) : null;
            connections.Add((new(protocol, local, remote), MemoryMarshal.Read<int>(row[layout.ProcessId..])));
        }
    }

    private static IPEndPoint ReadEndPoint(ReadOnlySpan<byte> row, int addressFamily, int address, int port) => new(
        new IPAddress(row.Slice(address, addressFamily == IPv4 ? 4 : 16)),
        BinaryPrimitives.ReadUInt16BigEndian(row[port..]));

    private static byte[] ReadTable(ProtocolType protocol, int addressFamily)
    {
        byte[] table = [];
        int size = 0;
        while (true)
        {
            int error = protocol == ProtocolType.Tcp
                ? GetExtendedTcpTable(table, ref size, false, addressFamily, TcpTableOwnerPidAll, 0)
                : GetExtendedUdpTable(table, ref size, false, addressFamily, UdpTableOwnerPid, 0);

            if (error == 0)
                return table;
            if (error != ErrorInsufficientBuffer)
                throw new Win32Exception(error);

            // The table can grow between two calls, so leave some room.
            size += 4096;
            table = new byte[size];
        }
    }

    [LibraryImport("iphlpapi.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int GetExtendedTcpTable(Span<byte> table, ref int size, [MarshalAs(UnmanagedType.Bool)] bool sort, int addressFamily, int tableClass, int reserved);

    [LibraryImport("iphlpapi.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int GetExtendedUdpTable(Span<byte> table, ref int size, [MarshalAs(UnmanagedType.Bool)] bool sort, int addressFamily, int tableClass, int reserved);
}

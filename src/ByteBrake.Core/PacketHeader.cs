using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace ByteBrake.Core;

/// <summary>Protocol, addresses and ports of an IP packet. Ports are 0 when the packet has none.</summary>
public readonly record struct PacketHeader(ProtocolType Protocol, IPEndPoint Source, IPEndPoint Destination)
{
    public static bool TryParse(ReadOnlySpan<byte> packet, out PacketHeader header)
    {
        header = default;
        int version = packet.IsEmpty ? 0 : packet[0] >> 4;

        if (version == 4 && packet.Length >= 20)
        {
            int headerLength = (packet[0] & 0x0F) * 4;
            if (headerLength < 20 || headerLength > packet.Length)
                return false;

            // Only the first fragment of a split packet contains ports.
            bool isFirstFragment = (BinaryPrimitives.ReadUInt16BigEndian(packet[6..]) & 0x1FFF) == 0;
            header = Create(packet[9], packet[12..16], packet[16..20], isFirstFragment ? packet[headerLength..] : []);
            return true;
        }

        if (version == 6 && packet.Length >= 40)
        {
            // Extension headers are not followed. The rare packets that have them get no ports.
            header = Create(packet[6], packet[8..24], packet[24..40], packet[40..]);
            return true;
        }

        return false;
    }

    private static PacketHeader Create(byte protocolNumber, ReadOnlySpan<byte> source, ReadOnlySpan<byte> destination, ReadOnlySpan<byte> payload)
    {
        var protocol = (ProtocolType)protocolNumber;
        bool hasPorts = protocol is ProtocolType.Tcp or ProtocolType.Udp && payload.Length >= 4;
        int sourcePort = hasPorts ? BinaryPrimitives.ReadUInt16BigEndian(payload) : 0;
        int destinationPort = hasPorts ? BinaryPrimitives.ReadUInt16BigEndian(payload[2..]) : 0;

        return new(protocol, new(new IPAddress(source), sourcePort), new(new IPAddress(destination), destinationPort));
    }
}

using System.ComponentModel;
using System.Diagnostics;
using System.Net.Sockets;
using ByteBrake.Core;
using ByteBrake.Service;

try
{
    // Packets are only copied, never held, so traffic is not affected.
    using var flows = new FlowMonitor();
    using var driver = WinDivertHandle.Open("!loopback", WinDivertLayer.Network, WinDivertFlags.Sniff | WinDivertFlags.ReceiveOnly);

    bool stopping = false;
    Console.CancelKeyPress += (_, e) =>
    {
        if (stopping)
            return; // a second Ctrl+C ends the process the usual way

        stopping = e.Cancel = true;
        driver.StopReceiving();
    };
    Console.WriteLine("Showing packets. Press Ctrl+C to stop.");

    var names = new Dictionary<int, string>();
    int matched = 0, total = 0;
    var buffer = new byte[WinDivertHandle.MaxPacketSize];
    while (!stopping && driver.Receive(buffer, out int length, out var address))
    {
        if (!PacketHeader.TryParse(buffer.AsSpan(0, length), out var header))
            continue;

        string owner = "unknown";
        if (flows.TryGetOwner(Flow.FromPacket(header, address.IsOutbound), out int processId))
        {
            if (!names.TryGetValue(processId, out string? name))
                names[processId] = name = GetProcessName(processId);
            owner = $"{name} ({processId})";
            matched++;
        }

        if (header.Protocol is ProtocolType.Tcp or ProtocolType.Udp)
            total++;

        Console.WriteLine($"{(address.IsOutbound ? "OUT" : "IN"),-3} {header.Protocol,-6} {owner,-28} {header.Source} > {header.Destination} {length} B");
    }

    Console.WriteLine($"Stopped. Found the process for {matched} of {total} TCP and UDP packets.");
    return 0;
}
catch (Win32Exception exception)
{
    Console.Error.WriteLine(exception.Message);
    return 1;
}

static string GetProcessName(int processId)
{
    try
    {
        using var process = Process.GetProcessById(processId);
        return process.ProcessName;
    }
    catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
    {
        return "ended";
    }
}

using System.ComponentModel;
using ByteBrake.Core;
using ByteBrake.Service;

try
{
    // Packets are only copied, never held, so traffic is not affected.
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

    var buffer = new byte[WinDivertHandle.MaxPacketSize];
    while (!stopping && driver.Receive(buffer, out int length, out var address))
    {
        if (PacketHeader.TryParse(buffer.AsSpan(0, length), out var header))
            Console.WriteLine($"{(address.IsOutbound ? "OUT" : "IN"),-3} {header.Protocol,-6} {header.Source} > {header.Destination} {length} B");
    }

    Console.WriteLine("Stopped.");
    return 0;
}
catch (Win32Exception exception)
{
    Console.Error.WriteLine(exception.Message);
    return 1;
}

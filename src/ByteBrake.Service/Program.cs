using System.ComponentModel;
using ByteBrake.Service;

// Temporary driver test: count packets for three seconds. Packets are only copied, never held.
try
{
    using var driver = WinDivertHandle.Open("!loopback", WinDivertLayer.Network, WinDivertFlags.Sniff | WinDivertFlags.ReceiveOnly);
    Console.WriteLine("WinDivert driver opened. Counting packets for 3 seconds...");
    using var timer = new Timer(_ => driver.StopReceiving(), null, 3000, Timeout.Infinite);

    var buffer = new byte[WinDivertHandle.MaxPacketSize];
    int sent = 0, received = 0;
    while (driver.Receive(buffer, out _, out var address))
    {
        if (address.IsOutbound)
            sent++;
        else
            received++;
    }

    Console.WriteLine($"Packets sent: {sent}, received: {received}.");
    return 0;
}
catch (Win32Exception exception)
{
    Console.Error.WriteLine(exception.Message);
    return 1;
}

using System.Net;
using System.Net.Sockets;

namespace KubLog;

public sealed class SyslogServer : IDisposable
{
    private readonly UdpClient socket;
    public IPEndPoint Endpoint => (IPEndPoint)socket.Client.LocalEndPoint!;

    public SyslogServer(IPAddress host, int port)
    {
        socket = new UdpClient(host.AddressFamily);
        try
        {
            if (host.Equals(IPAddress.IPv6Any)) socket.Client.DualMode = true;
            socket.Client.Bind(new IPEndPoint(host, port));
        }
        catch { socket.Dispose(); throw; }
    }

    public async Task RunAsync(string directory, Action<SyslogEntry> onEntry, CancellationToken cancellationToken,
        LogFormat format = LogFormat.Csv, LogSettings? settings = null, Action<string>? onFileOpened = null)
    {
        await using var log = new FileLog(directory, format, settings, onFileOpened);
        while (!cancellationToken.IsCancellationRequested)
        {
            UdpReceiveResult packet;
            try { packet = await socket.ReceiveAsync(cancellationToken); }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { break; }
            var address = packet.RemoteEndPoint.Address;
            if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
            var entry = Syslog.Parse(packet.Buffer, address.ToString());
            // Complete the current write even when shutdown is requested.
            await log.WriteAsync(entry);
            onEntry(entry);
        }
    }

    public void Dispose() => socket.Dispose();
}

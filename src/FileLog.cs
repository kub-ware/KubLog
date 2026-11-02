using System.Globalization;
using System.Net;
using System.Text;

namespace KubLog;

public sealed class FileLog(string directory, LogFormat format = LogFormat.Csv) : IAsyncDisposable
{
    private const int MaximumOpenFiles = 64;
    private readonly Dictionary<string, (StreamWriter Writer, LinkedListNode<string> Node)> writers = new(StringComparer.Ordinal);
    private readonly LinkedList<string> recent = new();
    private string? currentDay;

    public async Task WriteAsync(SyslogEntry entry)
    {
        var day = entry.ReceivedAt.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (currentDay != day)
        {
            await CloseWritersAsync();
            currentDay = day;
        }
        // Use the actual sender IP, never a hostname or an untrusted message field.
        var address = IPAddress.Parse(entry.Source);
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        var source = address.ToString().Replace(":", "_").Replace("%", "_scope_");
        var file = $"kublog-{source}-{day}.{format.ToString().ToLowerInvariant()}";
        if (!writers.TryGetValue(file, out var cached))
        {
            if (writers.Count == MaximumOpenFiles)
            {
                var oldest = recent.First!.Value;
                await writers[oldest].Writer.DisposeAsync();
                writers.Remove(oldest);
                recent.RemoveFirst();
            }
            Directory.CreateDirectory(directory);
            var stream = new FileStream(Path.Combine(directory, file),
                FileMode.Append, FileAccess.Write, FileShare.Read, 4096, FileOptions.Asynchronous);
            var empty = stream.Length == 0;
            var writer = new StreamWriter(stream, new UTF8Encoding(false)) { NewLine = format == LogFormat.Csv ? "\r\n" : "\n" };
            cached = (writer, recent.AddLast(file));
            writers.Add(file, cached);
            if (empty && format == LogFormat.Csv) await cached.Writer.WriteLineAsync(LogOutput.CsvHeader);
        }
        recent.Remove(cached.Node);
        recent.AddLast(cached.Node);
        await cached.Writer.WriteLineAsync(LogOutput.Record(entry, format));
        await cached.Writer.FlushAsync();
    }

    private async ValueTask CloseWritersAsync()
    {
        List<Exception> errors = [];
        foreach (var cached in writers.Values)
        {
            try { await cached.Writer.DisposeAsync(); }
            catch (Exception error) { errors.Add(error); }
        }
        writers.Clear();
        recent.Clear();
        if (errors.Count > 0) throw new IOException("Protokolldateien konnten nicht vollstaendig geschlossen werden.", new AggregateException(errors));
    }

    public ValueTask DisposeAsync() => CloseWritersAsync();
}

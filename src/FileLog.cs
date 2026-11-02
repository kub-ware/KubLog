using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Text;

namespace KubLog;

public sealed class FileLog(string directory, LogFormat format = LogFormat.Csv, LogSettings? settings = null, Action<string>? onFileOpened = null) : IAsyncDisposable
{
    private readonly LogSettings limits = settings ?? new LogSettings();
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
        var cached = await OpenAsync(file);
        var limit = limits.MaximumBytes;
        var record = LogOutput.Record(entry, format);
        var recordBytes = Encoding.UTF8.GetByteCount(record + cached.Writer.NewLine);
        var headerBytes = format == LogFormat.Csv ? Encoding.UTF8.GetByteCount(LogOutput.CsvHeader + "\r\n") : 0;
        if (cached.Writer.BaseStream.Length > headerBytes && cached.Writer.BaseStream.Length + recordBytes > limit)
        {
            await RotateAsync(file);
            cached = await OpenAsync(file);
        }
        recent.Remove(cached.Node);
        recent.AddLast(cached.Node);
        await cached.Writer.WriteLineAsync(record);
        await cached.Writer.FlushAsync();
        if (cached.Writer.BaseStream.Length >= limit)
        {
            await RotateAsync(file);
            await OpenAsync(file);
        }
    }

    private async Task<(StreamWriter Writer, LinkedListNode<string> Node)> OpenAsync(string file)
    {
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
            await cached.Writer.FlushAsync();
            onFileOpened?.Invoke(Path.GetFullPath(Path.Combine(directory, file)));
        }
        return cached;
    }

    private async Task RotateAsync(string file)
    {
        var cached = writers[file];
        await cached.Writer.DisposeAsync();
        writers.Remove(file);
        recent.Remove(cached.Node);
        var path = Path.Combine(directory, file);
        var stem = Path.GetFileNameWithoutExtension(file);
        var extension = Path.GetExtension(file);
        var sequence = 1;
        string archive;
        do { archive = Path.Combine(directory, $"{stem}-{sequence++:D6}{extension}.gz"); } while (File.Exists(archive));
        var temporary = archive + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await using (var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.Asynchronous))
            await using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.Asynchronous))
            {
                await using (var gzip = new GZipStream(output, CompressionLevel.Fastest, leaveOpen: true))
                    await input.CopyToAsync(gzip);
                await output.FlushAsync();
            }
            File.Move(temporary, archive);
            // Remove the original only after the complete archive has been committed.
            File.Delete(path);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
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

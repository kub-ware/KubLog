using System.Globalization;
using System.Text;

namespace KubLog;

public sealed class FileLog(string directory, LogFormat format = LogFormat.Csv) : IAsyncDisposable
{
    private StreamWriter? writer;
    private string? currentDay;

    public async Task WriteAsync(SyslogEntry entry)
    {
        var day = entry.ReceivedAt.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (writer is null || currentDay != day)
        {
            if (writer is not null) await writer.DisposeAsync();
            writer = null;
            Directory.CreateDirectory(directory);
            var stream = new FileStream(Path.Combine(directory, $"kublog-{day}.{format.ToString().ToLowerInvariant()}"),
                FileMode.Append, FileAccess.Write, FileShare.Read, 4096, FileOptions.Asynchronous);
            var empty = stream.Length == 0;
            writer = new StreamWriter(stream, new UTF8Encoding(false)) { NewLine = format == LogFormat.Csv ? "\r\n" : "\n" };
            if (empty && format == LogFormat.Csv) await writer.WriteLineAsync(LogOutput.CsvHeader);
            currentDay = day;
        }
        await writer.WriteLineAsync(LogOutput.Record(entry, format));
        await writer.FlushAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (writer is not null) await writer.DisposeAsync();
    }
}

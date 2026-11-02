using System.Globalization;
using System.Text;
using System.Text.Json;

namespace KubLog;

public sealed class JsonLog(string directory) : IAsyncDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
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
            var stream = new FileStream(Path.Combine(directory, $"kublog-{day}.jsonl"),
                FileMode.Append, FileAccess.Write, FileShare.Read, 4096, FileOptions.Asynchronous);
            writer = new StreamWriter(stream, new UTF8Encoding(false));
            currentDay = day;
        }
        await writer.WriteLineAsync(JsonSerializer.Serialize(entry, JsonOptions));
        await writer.FlushAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (writer is not null) await writer.DisposeAsync();
    }
}

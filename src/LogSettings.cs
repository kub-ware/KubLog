using System.Text.Json;

namespace KubLog;

public sealed class LogSettings(long maximumBytes = 100_000_000, string? filePath = null)
{
    public const long BytesPerMegabyte = 1_000_000;
    private long maximum = maximumBytes > 0 ? maximumBytes : throw new ArgumentOutOfRangeException(nameof(maximumBytes));
    public long MaximumBytes => Interlocked.Read(ref maximum);
    public int Megabytes => (int)(MaximumBytes / BytesPerMegabyte);

    public static LogSettings Load(string directory)
    {
        var path = Path.Combine(directory, "kublog.settings.json");
        var settings = new LogSettings(filePath: path);
        if (!File.Exists(path)) return settings;
        try
        {
            using var json = JsonDocument.Parse(File.ReadAllText(path));
            settings.ApplyMegabytes(json.RootElement.GetProperty("maxLogMegabytes").GetInt32());
        }
        catch (Exception error) when (error is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or ArgumentOutOfRangeException)
        { throw new InvalidDataException($"Ungueltige Log-Einstellungen in {path}.", error); }
        return settings;
    }

    public void ApplyMegabytes(int value)
    {
        Validate(value);
        Interlocked.Exchange(ref maximum, value * BytesPerMegabyte);
    }

    public void SaveMegabytes(int value)
    {
        Validate(value);
        if (filePath is not null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(filePath))!);
            var temporary = filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, JsonSerializer.Serialize(new { maxLogMegabytes = value }) + "\n");
                File.Move(temporary, filePath, true);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
        ApplyMegabytes(value);
    }

    private static void Validate(int value)
    {
        if (value is < 1 or > 100_000) throw new ArgumentOutOfRangeException(nameof(value), "Erlaubt sind 1 bis 100000 MB.");
    }
}

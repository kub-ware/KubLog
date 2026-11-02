using System.Text.Json;
using YamlDotNet.Core;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace KubLog;

public sealed class LogSettings(long maximumBytes = 100_000_000, string? filePath = null)
{
    public const long BytesPerMegabyte = 1_000_000;
    private long maximum = maximumBytes > 0 ? maximumBytes : throw new ArgumentOutOfRangeException(nameof(maximumBytes));
    public long MaximumBytes => Interlocked.Read(ref maximum);
    public int Megabytes => (int)(MaximumBytes / BytesPerMegabyte);
    public string Theme { get; private set; } = "Standard";
    private static readonly ISerializer YamlWriter = new SerializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance).Build();
    private static readonly IDeserializer YamlReader = new DeserializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance).WithDuplicateKeyChecking().Build();

    public sealed class SettingsDocument
    {
        public int MaxLogMegabytes { get; set; } = 100;
        public string Theme { get; set; } = "Standard";
    }

    public static LogSettings Load(string directory)
    {
        var path = Path.Combine(directory, "kublog.settings.yaml");
        var settings = new LogSettings(filePath: path);
        var legacy = Path.Combine(directory, "kublog.settings.json");
        var yamlExists = File.Exists(path);
        if (!yamlExists && !File.Exists(legacy)) return settings;
        try
        {
            SettingsDocument document;
            if (yamlExists) document = YamlReader.Deserialize<SettingsDocument>(File.ReadAllText(path)) ?? new SettingsDocument();
            else
            {
                using var json = JsonDocument.Parse(File.ReadAllText(legacy));
                document = new SettingsDocument { MaxLogMegabytes = json.RootElement.GetProperty("maxLogMegabytes").GetInt32() };
                if (json.RootElement.TryGetProperty("theme", out var theme)) document.Theme = theme.GetString() ?? "Standard";
            }
            settings.ApplyMegabytes(document.MaxLogMegabytes);
            settings.Theme = CanonicalTheme(document.Theme);
            if (!yamlExists) settings.Save(settings.Megabytes, settings.Theme);
        }
        catch (Exception error) when (error is YamlException or JsonException or KeyNotFoundException or InvalidOperationException or FormatException or ArgumentException)
        { throw new InvalidDataException($"Ungueltige Einstellungen in {(yamlExists ? path : legacy)}.", error); }
        return settings;
    }

    public void ApplyMegabytes(int value)
    {
        Validate(value);
        Interlocked.Exchange(ref maximum, value * BytesPerMegabyte);
    }

    public void SaveMegabytes(int value)
    {
        Save(value, Theme);
    }

    public void SaveTheme(string theme) => Save(Megabytes, CanonicalTheme(theme));

    private void Save(int value, string theme)
    {
        Validate(value);
        if (filePath is not null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(filePath))!);
            var temporary = filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, YamlWriter.Serialize(new SettingsDocument { MaxLogMegabytes = value, Theme = theme }));
                File.Move(temporary, filePath, true);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
        ApplyMegabytes(value);
        Theme = theme;
    }

    private static string CanonicalTheme(string? name)
    {
        var index = Themes.IndexOf(name);
        return index >= 0 ? Themes.All[index].Name : throw new ArgumentException($"Unbekanntes Theme: {name}");
    }

    private static void Validate(int value)
    {
        if (value is < 1 or > 100_000) throw new ArgumentOutOfRangeException(nameof(value), "Erlaubt sind 1 bis 100000 MB.");
    }
}

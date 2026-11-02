using System.Text.Json;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.RepresentationModel;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace KubLog;

public sealed class LogSettings(long maximumBytes = 100_000_000, string? filePath = null)
{
    public const long BytesPerMegabyte = 1_000_000;
    private long maximum = maximumBytes > 0 ? maximumBytes : throw new ArgumentOutOfRangeException(nameof(maximumBytes));
    public long MaximumBytes => Interlocked.Read(ref maximum);
    public int Megabytes => (int)(MaximumBytes / BytesPerMegabyte);
    public string Theme { get; private set; } = Themes.DefaultName;
    public string ExportPath { get; private set; } = "~";
    public string ExportDirectory => ExportPaths.Resolve(ExportPath,
        filePath is null ? null : Path.GetDirectoryName(Path.GetFullPath(filePath)));
    public string? InvalidThemeName { get; private set; }
    private static readonly ISerializer YamlWriter = new SerializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance).Build();
    private static readonly IDeserializer YamlReader = new DeserializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance).WithDuplicateKeyChecking().Build();

    public sealed class SettingsDocument
    {
        public int MaxLogMegabytes { get; set; } = 100;
        public string Theme { get; set; } = Themes.DefaultName;
        [YamlMember(ScalarStyle = ScalarStyle.DoubleQuoted)]
        public string ExportPath { get; set; } = "~";
    }

    public static LogSettings Load(string directory)
    {
        var path = Path.Combine(directory, "kublog.settings.yaml");
        var settings = new LogSettings(filePath: path);
        var legacy = Path.Combine(directory, "kublog.settings.json");
        var yamlExists = File.Exists(path);
        if (!yamlExists && !File.Exists(legacy)) { settings.Save(settings.Megabytes, settings.Theme); return settings; }
        try
        {
            SettingsDocument document;
            if (yamlExists) document = YamlReader.Deserialize<SettingsDocument>(File.ReadAllText(path)) ?? new SettingsDocument();
            else
            {
                using var json = JsonDocument.Parse(File.ReadAllText(legacy));
                document = new SettingsDocument { MaxLogMegabytes = json.RootElement.GetProperty("maxLogMegabytes").GetInt32() };
                if (json.RootElement.TryGetProperty("theme", out var theme)) document.Theme = theme.GetString() ?? Themes.DefaultName;
                if (json.RootElement.TryGetProperty("exportPath", out var export)) document.ExportPath = export.GetString() ?? "~";
            }
            settings.ApplyMegabytes(document.MaxLogMegabytes);
            settings.ExportPath = document.ExportPath ?? "~";
            _ = settings.ExportDirectory;
            var themeIndex = Themes.IndexOf(document.Theme);
            if (themeIndex < 0)
            {
                settings.Theme = Themes.DefaultName;
                settings.InvalidThemeName = string.IsNullOrWhiteSpace(document.Theme) ? "(leer)" : document.Theme;
            }
            else settings.Theme = Themes.All[themeIndex].Name;
            if (!yamlExists)
            {
                var warning = settings.InvalidThemeName;
                settings.Save(settings.Megabytes, settings.Theme);
                settings.InvalidThemeName = warning;
            }
            else if (settings.InvalidThemeName is null)
            {
                var existing = File.ReadAllText(path);
                var documented = WithDocumentation(EnsureExportPath(existing));
                if (existing != documented) settings.WriteYaml(documented);
            }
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

    public void SaveExportPath(string path)
    {
        _ = ExportPaths.Resolve(path, filePath is null ? null : Path.GetDirectoryName(Path.GetFullPath(filePath)));
        Save(Megabytes, Theme, path);
    }

    private void Save(int value, string theme, string? exportPath = null)
    {
        Validate(value);
        var destination = exportPath ?? ExportPath;
        WriteYaml(WithDocumentation(YamlWriter.Serialize(new SettingsDocument { MaxLogMegabytes = value, Theme = theme, ExportPath = destination })));
        ApplyMegabytes(value);
        Theme = theme;
        ExportPath = destination;
        InvalidThemeName = null;
    }

    private void WriteYaml(string content)
    {
        if (filePath is not null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(filePath))!);
            var temporary = filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, content);
                File.Move(temporary, filePath, true);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }

    private static string WithDocumentation(string yaml)
    {
        const string start = "# --- KubLog-Einstellungen ---";
        const string end = "# --- Ende der Einstellungsbeschreibung ---";
        if (yaml.StartsWith(start, StringComparison.Ordinal))
        {
            var endIndex = yaml.IndexOf(end, StringComparison.Ordinal);
            if (endIndex >= 0) yaml = yaml[(endIndex + end.Length)..].TrimStart('\r', '\n');
        }
        return string.Join('\n', new[] {
            start,
            "# exportPath: Zielverzeichnis fuer CSV-/TXT-Logdateien und GZIP-Archive aller Quellen.",
            "# Standard: ~ = Benutzerverzeichnis des angemeldeten Benutzers.",
            "# Windows z.B. C:\\Users\\Name; Linux z.B. /home/name (auch /root bei root).",
            "# Erlaubt: ein beschreibbarer Pfad, ~ oder ~/Unterordner; fehlende Ordner werden angelegt.",
            "# Relative Pfade beziehen sich auf den Ordner dieser YAML-Datei.",
            "# Windows-Pfade in YAML einfach quotieren, z.B. 'D:\\Syslog'. Linux z.B. '/var/log/kublog'.",
            "# Aenderungen werden beim naechsten Start wirksam. --log-dir hat Vorrang vor exportPath.",
            "#",
            "# maxLogMegabytes: Maximale Groesse einer aktiven Logdatei je Absender-IP.",
            "# Einheit: MB (1 MB = 1000000 Byte). Ganze Zahlen von 1 bis 100000; Standard: 100.",
            "# Beim Erreichen der Grenze: GZIP-Archiv erstellen und eine neue Logdatei beginnen.",
            "# Nachrichten werden nicht geteilt; die Rotation kann vor dem naechsten Datensatz erfolgen.",
            "# Aenderbar im Programm ueber F5; gilt fuer alle Quellen und fuer CSV sowie TXT.",
            "#",
            "# theme: Farbschema der Oberflaeche; wird beim naechsten Start wiederhergestellt.",
            "# Bei unbekanntem Namen: OneDark Pro verwenden und die Theme-Auswahl mit Fehlermeldung oeffnen.",
            "# Aenderbar ueber T, Auswahl mit Enter speichern; Standard ohne eigene Auswahl: OneDark Pro (schwarzer Hintergrund).",
            "# Alle zulaessigen Werte:"
        }.Concat(Themes.All.Select(theme => "#   - " + theme.Name)).Append(end)) + "\n" + yaml;
    }

    private static string CanonicalTheme(string? name)
    {
        var index = Themes.IndexOf(name);
        return index >= 0 ? Themes.All[index].Name : throw new ArgumentException($"Unbekanntes Theme: {name}");
    }

    private static string EnsureExportPath(string yaml)
    {
        var stream = new YamlStream();
        stream.Load(new StringReader(yaml));
        if (stream.Documents.Count > 0 && stream.Documents[0].RootNode is YamlMappingNode mapping)
        {
            if (mapping.Children.ContainsKey(new YamlScalarNode("exportPath"))) return yaml;
            if (mapping.Style == MappingStyle.Flow)
                return yaml.Insert(checked((int)mapping.Start.Index + 1), "exportPath: \"~\"" + (mapping.Children.Count > 0 ? ", " : ""));
            return yaml.Insert(checked((int)mapping.Start.Index), "exportPath: \"~\"\n");
        }
        return yaml.TrimEnd() + "\nexportPath: \"~\"\n";
    }

    private static void Validate(int value)
    {
        if (value is < 1 or > 100_000) throw new ArgumentOutOfRangeException(nameof(value), "Erlaubt sind 1 bis 100000 MB.");
    }
}

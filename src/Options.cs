using System.Globalization;
using System.Net;

namespace KubLog;

public enum LogFormat { Csv, Txt }

public sealed record Options(IPAddress Host, int Port, string LogDirectory, bool Plain, LogFormat Format = LogFormat.Csv,
    bool LogDirectorySpecified = false, bool RecordOnly = false)
{
    public static Options Parse(string[] args)
    {
        var host = IPAddress.Any;
        var port = 514;
        var directory = "logs";
        var plain = false;
        var recordOnly = false;
        var format = LogFormat.Csv;
        var directorySpecified = false;
        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (arg == "-d") { recordOnly = true; continue; }
            if (arg == "--plain") { plain = true; continue; }
            if (arg is not ("--host" or "--port" or "--log-dir" or "--format") ||
                i + 1 == args.Length || args[i + 1].StartsWith("--", StringComparison.Ordinal))
                throw new ArgumentException($"Ungueltiges Argument: {arg}. Siehe --help.");
            var value = args[++i];
            switch (arg)
            {
                case "--format":
                    format = value.ToLowerInvariant() switch {
                        "csv" => LogFormat.Csv,
                        "txt" => LogFormat.Txt,
                        _ => throw new ArgumentException("Format muss csv oder txt sein.")
                    };
                    break;
                case "--host":
                    if (!IPAddress.TryParse(value, out var address))
                        throw new ArgumentException("Host muss eine IPv4- oder IPv6-Adresse sein.");
                    host = address;
                    break;
                case "--port":
                    if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out port) || port is < 1 or > 65535)
                        throw new ArgumentException("Port muss zwischen 1 und 65535 liegen.");
                    break;
                case "--log-dir":
                    if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException("Protokollverzeichnis darf nicht leer sein.");
                    directory = value;
                    directorySpecified = true;
                    break;
            }
        }
        return new Options(host, port, directory, plain, format, directorySpecified, recordOnly);
    }
}

using System.Globalization;
using System.Text;

namespace KubLog;

public static class LogOutput
{
    public const string CsvHeader = "receivedAt,source,facility,severity,hostname,app,timestamp,procid,msgid,message,raw";

    public static string Record(SyslogEntry entry, LogFormat format)
    {
        string[] values = [entry.ReceivedAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
            entry.Source, entry.Facility?.ToString(CultureInfo.InvariantCulture) ?? "",
            entry.Severity?.ToString(CultureInfo.InvariantCulture) ?? "", entry.Hostname, entry.App,
            entry.Timestamp, entry.Procid ?? "", entry.Msgid ?? "", entry.Message, entry.Raw];
        if (format == LogFormat.Csv)
            return string.Join(',', values.Select(value => "\"" + value.Replace("\"", "\"\"") + "\""));
        var names = CsvHeader.Split(',');
        return string.Join('\t', values.Select((value, i) => $"{names[i]}={EscapeText(value)}"));
    }

    private static string EscapeText(string value)
    {
        var output = new StringBuilder();
        foreach (var character in value)
            output.Append(character switch {
                '\\' => "\\\\", '\r' => "\\r", '\n' => "\\n", '\t' => "\\t",
                _ when char.IsControl(character) => $"\\u{(int)character:x4}",
                _ => character.ToString()
            });
        return output.ToString();
    }
}

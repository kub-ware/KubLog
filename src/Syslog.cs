using System.Text;
using System.Text.RegularExpressions;

namespace KubLog;

public sealed record SyslogEntry(
    DateTimeOffset ReceivedAt, string Source, int? Facility, int? Severity,
    string Hostname, string App, string Timestamp, string Message, string Raw,
    string? Procid = null, string? Msgid = null);

public static partial class Syslog
{
    public static readonly string[] Severities = ["EMERG", "ALERT", "CRIT", "ERROR", "WARN", "NOTICE", "INFO", "DEBUG"];

    public static SyslogEntry Parse(ReadOnlySpan<byte> bytes, string source, DateTimeOffset? receivedAt = null)
    {
        var raw = Encoding.UTF8.GetString(bytes);
        var entry = new SyslogEntry((receivedAt ?? DateTimeOffset.UtcNow).ToUniversalTime(),
            source, null, null, "", "", "", raw, raw);
        var priority = PriorityPattern().Match(raw);
        if (!priority.Success || !int.TryParse(priority.Groups[1].Value, out var pri) || pri > 191) return entry;
        var body = raw[priority.Length..];
        entry = entry with { Facility = pri / 8, Severity = pri % 8, Message = body };
        var modern = ModernPattern().Match(body);
        if (modern.Success)
            return entry with { Timestamp = modern.Groups[1].Value, Hostname = modern.Groups[2].Value,
                App = modern.Groups[3].Value, Procid = modern.Groups[4].Value,
                Msgid = modern.Groups[5].Value, Message = modern.Groups[6].Value };
        var legacy = LegacyPattern().Match(body);
        return legacy.Success ? entry with { Timestamp = legacy.Groups[1].Value,
            Hostname = legacy.Groups[2].Value, Message = legacy.Groups[3].Value } : entry;
    }

    // Keep originals in log files; never interpret network input as terminal instructions.
    public static string Safe(string value) => ControlsPattern().Replace(
        CsiPattern().Replace(OscPattern().Replace(value, ""), ""), " ");

    public static string Line(SyslogEntry entry) => Safe(
        $"{entry.ReceivedAt:HH:mm:ss} {(entry.Severity is int s ? Severities[s] : "RAW"),-6} {entry.Source} {entry.Hostname} {entry.App} {entry.Message}");

    [GeneratedRegex(@"^<([0-9]{1,3})>")]
    private static partial Regex PriorityPattern();
    [GeneratedRegex(@"^1 (\S+) (\S+) (\S+) (\S+) (\S+) ([\s\S]*)$")]
    private static partial Regex ModernPattern();
    [GeneratedRegex(@"^([A-Z][a-z]{2}\s+[0-9]{1,2} [0-9]{2}:[0-9]{2}:[0-9]{2}) (\S+) ([\s\S]*)$")]
    private static partial Regex LegacyPattern();
    [GeneratedRegex("\u001b\\][^\u0007\u001b]*(?:\u0007|\u001b\\\\)")]
    private static partial Regex OscPattern();
    [GeneratedRegex("\u001b\\[[0-?]*[ -/]*[@-~]")]
    private static partial Regex CsiPattern();
    [GeneratedRegex("[\u0000-\u001f\u007f-\u009f]")]
    private static partial Regex ControlsPattern();
}

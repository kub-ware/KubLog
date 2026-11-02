using System.Text.RegularExpressions;

namespace KubLog;

public static partial class MessageFields
{
    public static IReadOnlyDictionary<string, string> Parse(string message)
    {
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (Match match in FieldPattern().Matches(message))
        {
            var key = match.Groups["key"].Value;
            if (fields.Count == 64 && !fields.ContainsKey(key)) continue;
            fields[key] = match.Groups["quoted"].Success
                ? Escapes().Replace(match.Groups["quoted"].Value, "$1") : match.Groups["bare"].Value;
        }
        return fields;
    }

    [GeneratedRegex("(?:^|[\\s\\[])(?<key>[A-Za-z_][A-Za-z0-9_.-]*)\\s*=\\s*(?:\"(?<quoted>(?:\\\\.|[^\"\\\\])*)\"|(?<bare>[^\\s\"\\]]+))")]
    private static partial Regex FieldPattern();
    [GeneratedRegex("\\\\([\"\\\\])")]
    private static partial Regex Escapes();
}

using System.Runtime.CompilerServices;

namespace KubLog;

public sealed class FieldTable
{
    private readonly ConditionalWeakTable<SyslogEntry, Dictionary<string, string>> cache = new();
    private string[] keys = [];
    private int[] widths = [], starts = [];
    private int screenWidth = 1;
    private readonly Dictionary<string, int> retainedWidths = new(StringComparer.Ordinal);
    public string[] Headers { get; private set; } = [];
    public bool Active => keys.Length > 0;
    public int SelectedColumn { get; private set; }
    public int Offset { get; private set; }
    public string SelectedName => Active ? Headers[SelectedColumn] : "";
    public int SelectedStart => Active ? starts[SelectedColumn] : 0;
    public int SelectedWidth => Active ? widths[SelectedColumn] : 0;

    private Dictionary<string, string> Fields(SyslogEntry entry) => cache.GetValue(entry,
        item => new Dictionary<string, string>(MessageFields.Parse(item.Message), StringComparer.Ordinal));

    public void Update(SyslogEntry[] entries, int columns)
    {
        var selected = Active ? SelectedName : null;
        var discovered = entries.SelectMany(entry => Fields(entry).Keys).Distinct(StringComparer.Ordinal).Take(64).ToArray();
        keys = keys.Where(discovered.Contains).Concat(discovered.Where(key => !keys.Contains(key))).ToArray();
        if (!Active) { Headers = []; Offset = 0; return; }
        Headers = new[] { "Zeit", "Quelle", "Level" }.Concat(keys).Append("Nachricht").ToArray();
        screenWidth = Math.Max(1, columns);
        widths = Headers.Select(header => Math.Clamp(header.Length, 8, 40)).ToArray();
        foreach (var entry in entries)
        {
            var cells = Cells(entry);
            for (var i = 0; i < widths.Length; i++)
                widths[i] = Math.Max(widths[i], Math.Min(i == widths.Length - 1 ? 60 : 40, cells[i].Length));
        }
        for (var i = 0; i < widths.Length; i++)
        {
            var identity = i < 3 ? $"base:{i}" : i == widths.Length - 1 ? "message:" : $"field:{keys[i - 3]}";
            widths[i] = Math.Max(widths[i], retainedWidths.GetValueOrDefault(identity));
            retainedWidths[identity] = widths[i];
        }
        starts = new int[widths.Length];
        for (var i = 1; i < starts.Length; i++) starts[i] = starts[i - 1] + widths[i - 1] + 3;
        SelectedColumn = selected is null ? 3 : Math.Max(0, Array.IndexOf(Headers, selected));
        KeepVisible();
    }

    public void Move(int direction)
    {
        if (!Active) return;
        SelectedColumn = Math.Clamp(SelectedColumn + direction, 0, Headers.Length - 1);
        KeepVisible();
    }

    public void ResetLayout() => retainedWidths.Clear();

    private void KeepVisible()
    {
        if (SelectedStart < Offset) Offset = SelectedStart;
        if (SelectedStart + SelectedWidth > Offset + screenWidth)
            Offset = SelectedStart + Math.Min(SelectedWidth, screenWidth) - screenWidth;
        Offset = Math.Max(0, Offset);
    }

    private string[] Cells(SyslogEntry entry)
    {
        var fields = Fields(entry);
        return new[] { entry.ReceivedAt.ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture),
            entry.Source, entry.Severity is int severity ? Syslog.Severities[severity] : "RAW" }
            .Concat(keys.Select(key => fields.GetValueOrDefault(key, ""))).Append(entry.Message).ToArray();
    }

    public string HeaderLine() => Join(Headers);
    public string EmptyLine() => Join(Headers.Select(_ => "").ToArray());
    public string RuleLine() => string.Join("─┼─", widths.Select(width => new string('─', width)));
    public string Row(SyslogEntry entry) => Join(Cells(entry));
    private string Join(string[] cells) => string.Join(" │ ", cells.Select((cell, i) => TerminalView.Fit(cell, widths[i])));
}

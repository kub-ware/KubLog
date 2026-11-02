namespace KubLog;

public sealed record SourceChoice(string? Address, string Hostname, long Count);

public sealed class SourcePicker
{
    private readonly object gate = new();
    private readonly List<string> order = [];
    private readonly Dictionary<string, SourceChoice> sources = new(StringComparer.Ordinal);
    private long total;
    public string? SelectedSource { get; private set; }
    public bool IsOpen { get; private set; }
    public int Cursor { get; private set; }
    public int FirstRow { get; private set; }
    private int pageSize = 1;

    public void Observe(SyslogEntry entry)
    {
        lock (gate)
        {
            total++;
            if (!sources.TryGetValue(entry.Source, out var choice))
            {
                order.Add(entry.Source);
                choice = new SourceChoice(entry.Source, "", 0);
            }
            sources[entry.Source] = choice with { Count = choice.Count + 1,
                Hostname = string.IsNullOrEmpty(entry.Hostname) || entry.Hostname == "-" ? choice.Hostname : entry.Hostname };
        }
    }

    public SourceChoice[] Choices()
    {
        lock (gate) return new[] { new SourceChoice(null, "", total) }
            .Concat(order.Select(address => sources[address])).ToArray();
    }

    public bool Matches(SyslogEntry entry) => SelectedSource is null || entry.Source == SelectedSource;

    public void Open()
    {
        var choices = Choices();
        Cursor = Math.Max(0, Array.FindIndex(choices, choice => choice.Address == SelectedSource));
        IsOpen = true;
        FirstRow = 0;
        KeepVisible(choices.Length);
    }

    public void Resize(int rows) { pageSize = Math.Max(1, rows); KeepVisible(Choices().Length); }

    // Return true only when a source is applied. Escape leaves the existing filter intact.
    public bool Handle(ConsoleKey key)
    {
        var choices = Choices();
        switch (key)
        {
            case ConsoleKey.UpArrow: Cursor--; break;
            case ConsoleKey.DownArrow: Cursor++; break;
            case ConsoleKey.PageUp: Cursor -= pageSize; break;
            case ConsoleKey.PageDown: Cursor += pageSize; break;
            case ConsoleKey.Home: Cursor = 0; break;
            case ConsoleKey.End: Cursor = choices.Length - 1; break;
            case ConsoleKey.Enter: SelectedSource = choices[Cursor].Address; IsOpen = false; return true;
            case ConsoleKey.Escape:
            case ConsoleKey.F3: IsOpen = false; break;
        }
        Cursor = Math.Clamp(Cursor, 0, choices.Length - 1);
        KeepVisible(choices.Length);
        return false;
    }

    private void KeepVisible(int count)
    {
        FirstRow = Math.Clamp(FirstRow, 0, Math.Max(0, count - pageSize));
        if (Cursor < FirstRow) FirstRow = Cursor;
        if (Cursor >= FirstRow + pageSize) FirstRow = Cursor - pageSize + 1;
    }
}

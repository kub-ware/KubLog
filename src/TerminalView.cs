using System.Globalization;
using System.Text;

namespace KubLog;

public sealed class TerminalView(Options options)
{
    private readonly object gate = new();
    private readonly Queue<SyslogEntry> entries = new();
    private long total;
    private bool paused, editing;
    private string filter = "", draft = "";
    private int maxSeverity = 7;
    private int revision, renderedRevision = -1, lastWidth, lastHeight;
    private SyslogEntry[] frozen = [];
    private static readonly ConsoleColor[] Colors = [ConsoleColor.Red, ConsoleColor.Red, ConsoleColor.Red,
        ConsoleColor.DarkRed, ConsoleColor.Yellow, ConsoleColor.Cyan, ConsoleColor.Green, ConsoleColor.DarkGray];

    public void Add(SyslogEntry entry)
    {
        lock (gate)
        {
            total++;
            entries.Enqueue(entry);
            if (entries.Count > 2000) entries.Dequeue();
            Interlocked.Increment(ref revision);
        }
    }

    public bool Handle(ConsoleKeyInfo key)
    {
        Interlocked.Increment(ref revision);
        if (key.Key == ConsoleKey.C && key.Modifiers.HasFlag(ConsoleModifiers.Control)) return false;
        if (editing)
        {
            if (key.Key == ConsoleKey.Escape) editing = false;
            else if (key.Key == ConsoleKey.Enter) { filter = draft; editing = false; }
            else if (key.Key == ConsoleKey.Backspace) draft = draft.Length == 0 ? "" : draft[..^1];
            else if (!char.IsControl(key.KeyChar)) draft += key.KeyChar;
            return true;
        }
        switch (key.Key)
        {
            case ConsoleKey.Q: return false;
            case ConsoleKey.P:
                lock (gate) { paused = !paused; if (paused) frozen = entries.ToArray(); }
                break;
            case ConsoleKey.S: maxSeverity = (maxSeverity + 1) % 8; break;
            case ConsoleKey.C: lock (gate) { entries.Clear(); frozen = []; } break;
            default: if (key.KeyChar == '/') { editing = true; draft = filter; } break;
        }
        return true;
    }

    public void Render()
    {
        var width = Math.Max(1, Console.WindowWidth - 1);
        var height = Math.Max(1, Console.WindowHeight - 1);
        var currentRevision = Volatile.Read(ref revision);
        if (currentRevision == renderedRevision && width == lastWidth && height == lastHeight) return;
        SyslogEntry[] snapshot;
        long count;
        lock (gate) { snapshot = paused ? frozen : entries.ToArray(); count = total; }
        var rows = new List<(string Text, ConsoleColor Color)>
        {
            ($" KUBLOG | UDP {options.Host}:{options.Port} | {count} empfangen | {(paused ? "PAUSE" : "LIVE")}", ConsoleColor.Cyan),
            (" P Pause  / Suche  S Level  C Leeren  Q Ende", ConsoleColor.Gray),
            ($" Filter: {(filter.Length == 0 ? "*" : filter)} | {Syslog.Severities[maxSeverity]} und hoeher", ConsoleColor.Gray)
        };
        var visible = snapshot.Where(e => (e.Severity is null || e.Severity <= maxSeverity) &&
            Syslog.Line(e).Contains(filter, StringComparison.OrdinalIgnoreCase)).TakeLast(Math.Max(0, height - 5));
        foreach (var entry in visible)
            rows.Add((Syslog.Line(entry), entry.Severity is int s ? Colors[s] : ConsoleColor.Gray));
        while (rows.Count < height - 1) rows.Add(("", ConsoleColor.Gray));
        rows.Add((editing ? $" Suche: {draft}_" : $" {options.Format.ToString().ToUpperInvariant()}: {options.LogDirectory} | Puffer: {snapshot.Length}/2000", ConsoleColor.Gray));
        for (var y = 0; y < Math.Min(height, rows.Count); y++)
        {
            Console.SetCursorPosition(0, y);
            Console.ForegroundColor = rows[y].Color;
            Console.Write(Fit(rows[y].Text, width));
        }
        Console.ResetColor();
        renderedRevision = currentRevision;
        lastWidth = width;
        lastHeight = height;
    }

    public static string Fit(string text, int width)
    {
        var output = new StringBuilder();
        var used = 0;
        foreach (var rune in Syslog.Safe(text).EnumerateRunes())
        {
            var category = Rune.GetUnicodeCategory(rune);
            // Combining sequences and emoji presentation vary across terminals. Keep the
            // fixed-width view predictable while preserving ordinary Unicode such as umlauts.
            if (category is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark or UnicodeCategory.Format)
                continue;
            var wide = rune.Value is >= 0x1100 and <= 0x115f or >= 0x2329 and <= 0x232a or
                >= 0x2e80 and <= 0xa4cf or >= 0xac00 and <= 0xd7a3 or >= 0xf900 and <= 0xfaff or
                >= 0xfe10 and <= 0xfe6f or >= 0xff01 and <= 0xff60 or >= 0xffe0 and <= 0xffe6 or >= 0x1f000;
            var value = wide ? "?" : rune.ToString();
            if (used == width) break;
            output.Append(value);
            used++;
        }
        return output.Append(' ', Math.Max(0, width - used)).ToString();
    }
}

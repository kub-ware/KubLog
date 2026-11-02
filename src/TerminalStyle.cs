using System.Text;

namespace KubLog;

public static class TerminalStyle
{
    public static bool PauseVisible(long elapsedMilliseconds) => elapsedMilliseconds / 1000 % 2 == 0;

    public static TerminalSpan[] HeaderSpans(string text, bool paused, bool visible)
    {
        var start = paused ? text.IndexOf("PAUSE", StringComparison.Ordinal) : -1;
        if (start < 0) return [new TerminalSpan(text, ConsoleColor.White, ConsoleColor.Black)];
        return [new TerminalSpan(text[..start], ConsoleColor.White, ConsoleColor.Black),
            new TerminalSpan(visible ? "PAUSE" : "     ", ConsoleColor.Red, ConsoleColor.Black),
            new TerminalSpan(text[(start + 5)..], ConsoleColor.White, ConsoleColor.Black)];
    }

    public static TerminalSpan[] GrayLines(IEnumerable<TerminalSpan> spans)
    {
        var result = new List<TerminalSpan>();
        var text = new StringBuilder();
        ConsoleColor? foreground = null, background = null;
        void Flush()
        {
            if (text.Length == 0) return;
            result.Add(new TerminalSpan(text.ToString(), foreground!.Value, background!.Value));
            text.Clear();
        }
        foreach (var span in spans)
        foreach (var rune in span.Text.EnumerateRunes())
        {
            var line = rune.Value is >= 0x2500 and <= 0x257f or '|';
            var fg = line ? ConsoleColor.Gray : span.Foreground;
            var bg = line && span.Background == ConsoleColor.Gray ? ConsoleColor.Black : span.Background;
            if (fg != foreground || bg != background) { Flush(); foreground = fg; background = bg; }
            text.Append(rune);
        }
        Flush();
        return result.ToArray();
    }

    public static string Header(int width, string version, bool paused, string? source, long count)
    {
        var result = Enumerable.Repeat(' ', width).ToArray();
        var mode = paused ? "PAUSE" : "LIVE";
        var modeStart = Math.Max(0, (width - mode.Length) / 2);
        var counter = $"Pakete: {count}";
        var counterStart = Math.Max(0, width - counter.Length);
        Put(counter, counterStart, width - counterStart);
        var title = $"KubLog {version}";
        if (modeStart + mode.Length + 2 <= counterStart && modeStart >= title.Length + 2)
        {
            Put(title, 0, modeStart - 2);
            Put(mode, modeStart, mode.Length);
            var available = Math.Max(0, counterStart - (modeStart + mode.Length + 2) - 2);
            var sourceLabel = TerminalView.Fit($"Quelle: {source ?? "Alle"}", available).TrimEnd();
            Put(sourceLabel, counterStart - sourceLabel.Length - 2, sourceLabel.Length);
        }
        else Put(title, 0, Math.Max(0, counterStart - 1));
        return new string(result);

        void Put(string text, int start, int length)
        {
            for (var i = 0; i < Math.Min(text.Length, length); i++) result[start + i] = text[i];
        }
    }
}

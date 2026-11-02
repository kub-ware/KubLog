using System.Text;

namespace KubLog;

public static class PopupMenu
{
    public static int VisibleRows(int screenHeight) => Math.Max(1, screenHeight - 8);

    public static void Overlay(TerminalSpan[][] frame, int width, string title, string heading,
        string[] items, int selected, int first, int preferredWidth = 76)
    {
        var height = frame.Length;
        if (width < 8 || height < 9) return;
        var boxWidth = Math.Min(preferredWidth, width - 2);
        var visible = Math.Min(items.Length, VisibleRows(height));
        var boxHeight = visible + 4;
        var left = (width - boxWidth) / 2;
        var top = Math.Max(2, (height - boxHeight) / 2);
        var lines = new List<string> {
            "┌" + TerminalView.Fit(" " + title, boxWidth - 2).TrimEnd().PadRight(boxWidth - 2, '─') + "┐",
            "│" + TerminalView.Fit(" " + heading, boxWidth - 2) + "│",
            "├" + new string('─', boxWidth - 2) + "┤"
        };
        for (var i = 0; i < visible; i++) lines.Add("│" + TerminalView.Fit(items[first + i], boxWidth - 2) + "│");
        lines.Add("└" + new string('─', boxWidth - 2) + "┘");
        for (var i = 0; i < lines.Count; i++)
        {
            var active = i >= 3 && i < lines.Count - 1 && first + i - 3 == selected;
            frame[top + i] = Slice(frame[top + i], 0, left)
                .Append(new TerminalSpan(lines[i], active ? ConsoleColor.Black : ConsoleColor.White,
                    active ? ConsoleColor.Gray : ConsoleColor.DarkBlue))
                .Concat(Slice(frame[top + i], left + boxWidth, width - left - boxWidth)).ToArray();
        }
    }

    private static IEnumerable<TerminalSpan> Slice(TerminalSpan[] row, int start, int count)
    {
        var position = 0;
        foreach (var span in row)
        {
            var runes = span.Text.EnumerateRunes().ToArray();
            var from = Math.Max(0, start - position);
            var to = Math.Min(runes.Length, start + count - position);
            if (to > from)
                yield return span with { Text = string.Concat(runes.Skip(from).Take(to - from).Select(rune => rune.ToString())) };
            position += runes.Length;
        }
    }
}

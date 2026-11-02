using System.Text;

namespace KubLog;

public sealed record TerminalSpan(string Text, ConsoleColor Foreground, ConsoleColor Background);

// Keep the composed rows so incoming messages never erase and repaint an unchanged header.
public sealed class TerminalScreen
{
    private TerminalSpan[][] previous = [];
    private int lastWidth;

    public void Present(TerminalSpan[][] rows, int width, Action<int, int, TerminalSpan>? write = null)
    {
        write ??= WriteConsole;
        var resized = lastWidth != width || previous.Length != rows.Length;
        for (var y = 0; y < rows.Length; y++)
        {
            if (!resized && rows[y].SequenceEqual(previous[y])) continue;
            var column = 0;
            foreach (var span in rows[y])
            {
                if (span.Text.Length == 0) continue;
                write(column, y, span);
                column += span.Text.EnumerateRunes().Count();
            }
        }
        previous = rows.Select(row => row.ToArray()).ToArray();
        lastWidth = width;
    }

    private static void WriteConsole(int column, int row, TerminalSpan span)
    {
        Console.SetCursorPosition(column, row);
        Console.ForegroundColor = span.Foreground;
        Console.BackgroundColor = span.Background;
        Console.Write(span.Text);
    }
}

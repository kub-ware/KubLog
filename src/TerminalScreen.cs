using System.Text;

namespace KubLog;

public sealed record TerminalSpan(string Text, ConsoleColor Foreground, ConsoleColor Background,
    int? ForegroundRgb = null, int? BackgroundRgb = null);

// Keep the composed rows so incoming messages never erase and repaint an unchanged header.
public sealed class TerminalScreen
{
    private TerminalSpan[][] previous = [];
    private int lastWidth;
    private bool? virtualTerminal;
    private bool trueColorActive;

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

    private void WriteConsole(int column, int row, TerminalSpan span)
    {
        Console.SetCursorPosition(column, row);
        if (span.ForegroundRgb is int foreground && span.BackgroundRgb is int background)
        {
            if (virtualTerminal ??= TerminalColor.EnableVirtualTerminal())
            {
                Console.Write(TerminalColor.Escape(foreground, background) + span.Text);
                trueColorActive = true;
                return;
            }
            Console.ForegroundColor = TerminalColor.Nearest(foreground);
            Console.BackgroundColor = TerminalColor.Nearest(background);
        }
        else
        {
            if (trueColorActive) { Console.ResetColor(); trueColorActive = false; }
            Console.ForegroundColor = span.Foreground;
            Console.BackgroundColor = span.Background;
        }
        Console.Write(span.Text);
    }
}

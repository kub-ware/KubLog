namespace KubLog;

public sealed record ThemePalette(int Background, int Text, int Muted, int Surface, int Selection,
    int Red, int Green, int Yellow, int Cyan, int Accent);

public sealed record ThemeDefinition(string Name, ThemePalette? Palette = null)
{
    public TerminalSpan Apply(TerminalSpan span)
    {
        if (Palette is not { } palette) return span;
        var foreground = span.Foreground switch {
            ConsoleColor.Black => palette.Text,
            ConsoleColor.White => palette.Text,
            ConsoleColor.Gray or ConsoleColor.DarkGray => palette.Muted,
            ConsoleColor.Red or ConsoleColor.DarkRed => palette.Red,
            ConsoleColor.Green or ConsoleColor.DarkGreen => palette.Green,
            ConsoleColor.Yellow or ConsoleColor.DarkYellow => palette.Yellow,
            ConsoleColor.Cyan or ConsoleColor.DarkCyan => palette.Cyan,
            _ => palette.Accent
        };
        var background = span.Background switch {
            ConsoleColor.Gray => palette.Selection,
            ConsoleColor.DarkBlue => palette.Surface,
            _ => palette.Background
        };
        if (span.Background == ConsoleColor.DarkBlue && span.Foreground == ConsoleColor.White)
            foreground = palette.Accent;
        return span with { ForegroundRgb = foreground, BackgroundRgb = background };
    }
}

public static class Themes
{
    public const string DefaultName = "OneDark Pro";
    // Palette sources and chosen variants are linked in docs/Themes.md.
    public static IReadOnlyList<ThemeDefinition> All { get; } = Array.AsReadOnly(new ThemeDefinition[] {
        new(DefaultName, new(0x000000, 0xabb2bf, 0x7f848e, 0x21252b, 0x3e4451,
            0xe06c75, 0x98c379, 0xe5c07b, 0x56b6c2, 0x61afef)),
        new("Catppuccin Mocha", new(0x1e1e2e, 0xcdd6f4, 0x7f849c, 0x313244, 0x45475a,
            0xf38ba8, 0xa6e3a1, 0xf9e2af, 0x94e2d5, 0xcba6f7)),
        new("Dracula", new(0x282a36, 0xf8f8f2, 0x6272a4, 0x44475a, 0x6272a4,
            0xff5555, 0x50fa7b, 0xf1fa8c, 0x8be9fd, 0xbd93f9)),
        new("Rosé Pine", new(0x191724, 0xe0def4, 0x908caa, 0x1f1d2e, 0x26233a,
            0xeb6f92, 0x9ccfd8, 0xf6c177, 0x9ccfd8, 0xc4a7e7)),
        new("Everforest", new(0x2d353b, 0xd3c6aa, 0x859289, 0x343f44, 0x475258,
            0xe67e80, 0xa7c080, 0xdbbc7f, 0x83c092, 0x7fbbb3)),
        new("Tokyo Night", new(0x1a1b26, 0xc0caf5, 0x737aa2, 0x292e42, 0x394b70,
            0xf7768e, 0x9ece6a, 0xe0af68, 0x7dcfff, 0xbb9af7)),
        new("Gruvbox", new(0x282828, 0xebdbb2, 0x928374, 0x3c3836, 0x504945,
            0xfb4934, 0xb8bb26, 0xfabd2f, 0x8ec07c, 0xd3869b)),
        new("default v1")
    });
    public static int IndexOf(string? name)
    {
        // Existing Standard settings follow the new default. The old colors remain selectable.
        if (string.Equals(name, "Standard", StringComparison.OrdinalIgnoreCase)) return 0;
        for (var i = 0; i < All.Count; i++)
            if (string.Equals(name, All[i].Name, StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }
}

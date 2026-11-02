namespace KubLog;

public sealed class ThemePicker(LogSettings settings)
{
    public bool IsOpen { get; private set; }
    public int Cursor { get; private set; }
    public int FirstRow { get; private set; }
    public string Error { get; private set; } = "";
    public string? InvalidName => settings.InvalidThemeName;
    public string PreviewTheme => IsOpen ? Themes.All[Cursor].Name : settings.Theme;
    public string SavedTheme => settings.Theme;
    private int pageSize = 7;

    public void Open()
    {
        Cursor = Math.Max(0, Themes.IndexOf(settings.Theme));
        FirstRow = 0; Error = ""; IsOpen = true;
    }

    public void Resize(int rows) { pageSize = Math.Max(1, rows); KeepVisible(); }

    public void Handle(ConsoleKey key)
    {
        switch (key)
        {
            case ConsoleKey.UpArrow: Cursor--; break;
            case ConsoleKey.DownArrow: Cursor++; break;
            case ConsoleKey.Home: Cursor = 0; break;
            case ConsoleKey.End: Cursor = Themes.All.Count - 1; break;
            case ConsoleKey.PageUp: Cursor -= pageSize; break;
            case ConsoleKey.PageDown: Cursor += pageSize; break;
            case ConsoleKey.Enter:
                try { settings.SaveTheme(Themes.All[Cursor].Name); IsOpen = false; }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException) { Error = error.Message; }
                return;
            case ConsoleKey.Escape:
            case ConsoleKey.T: IsOpen = false; return;
        }
        Cursor = Math.Clamp(Cursor, 0, Themes.All.Count - 1);
        Error = ""; KeepVisible();
    }

    private void KeepVisible()
    {
        FirstRow = Math.Clamp(FirstRow, 0, Math.Max(0, Themes.All.Count - pageSize));
        if (Cursor < FirstRow) FirstRow = Cursor;
        if (Cursor >= FirstRow + pageSize) FirstRow = Cursor - pageSize + 1;
    }
}

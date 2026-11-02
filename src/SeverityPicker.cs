namespace KubLog;

public sealed class SeverityPicker
{
    public int Selected { get; private set; } = 7;
    public int Cursor { get; private set; }
    public bool IsOpen { get; private set; }

    public void Open() { Cursor = Selected; IsOpen = true; }
    public bool Handle(ConsoleKey key)
    {
        switch (key)
        {
            case ConsoleKey.UpArrow: Cursor = Math.Max(0, Cursor - 1); break;
            case ConsoleKey.DownArrow: Cursor = Math.Min(7, Cursor + 1); break;
            case ConsoleKey.Home:
            case ConsoleKey.PageUp: Cursor = 0; break;
            case ConsoleKey.End:
            case ConsoleKey.PageDown: Cursor = 7; break;
            case ConsoleKey.Enter: Selected = Cursor; IsOpen = false; return true;
            case ConsoleKey.Escape:
            case ConsoleKey.F4: IsOpen = false; break;
        }
        return false;
    }
}

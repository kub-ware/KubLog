using System.Globalization;

namespace KubLog;

public sealed class RotationEditor(LogSettings settings)
{
    public bool IsOpen { get; private set; }
    public string Draft { get; private set; } = "";
    public string Error { get; private set; } = "";
    private bool replace;

    public void Open()
    {
        Draft = settings.Megabytes.ToString(CultureInfo.InvariantCulture);
        Error = "";
        replace = true;
        IsOpen = true;
    }

    public void Handle(ConsoleKeyInfo key)
    {
        if (key.Key is ConsoleKey.Escape or ConsoleKey.F5) { IsOpen = false; return; }
        if (key.Key == ConsoleKey.Enter)
        {
            if (!int.TryParse(Draft, NumberStyles.None, CultureInfo.InvariantCulture, out var value) || value is < 1 or > 100_000)
            { Error = "Bitte 1 bis 100000 MB eingeben."; return; }
            try { settings.SaveMegabytes(value); IsOpen = false; }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { Error = error.Message; }
            return;
        }
        Error = "";
        if (key.Key == ConsoleKey.Backspace) { Draft = Draft.Length > 0 ? Draft[..^1] : ""; replace = false; }
        else if (key.Key == ConsoleKey.Delete) { Draft = ""; replace = false; }
        else if (key.KeyChar is >= '0' and <= '9')
        {
            if (replace) { Draft = ""; replace = false; }
            if (Draft.Length < 6) Draft += key.KeyChar;
        }
    }
}

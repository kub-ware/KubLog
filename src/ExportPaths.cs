namespace KubLog;

public static class ExportPaths
{
    public static string UserDirectory()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrWhiteSpace(home)) throw new IOException("Das Benutzerverzeichnis konnte nicht ermittelt werden.");
        return Path.GetFullPath(home);
    }

    public static string Resolve(string configured, string? baseDirectory = null)
    {
        if (string.IsNullOrWhiteSpace(configured)) throw new ArgumentException("exportPath darf nicht leer sein.");
        if (configured == "~") return UserDirectory();
        if (configured.StartsWith("~/", StringComparison.Ordinal) || configured.StartsWith("~\\", StringComparison.Ordinal))
            configured = Path.Combine(UserDirectory(), configured[2..].Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar));
        if (!OperatingSystem.IsWindows() && ((configured.Length >= 2 && char.IsAsciiLetter(configured[0]) && configured[1] == ':') || configured.StartsWith("\\\\", StringComparison.Ordinal)))
            throw new ArgumentException("exportPath enthaelt einen Windows-Pfad. Unter Linux bitte /home/name oder ~ verwenden.");
        return Path.GetFullPath(configured, Path.GetFullPath(baseDirectory ?? Environment.CurrentDirectory));
    }
}

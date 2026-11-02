namespace KubLog;

public static class AppVersion
{
    public static string Current { get; } = Format(typeof(AppVersion).Assembly.GetName().Version!);
    public static string Format(Version version) => $"v.{version.Major}.{version.Minor}.{version.Build}";
}

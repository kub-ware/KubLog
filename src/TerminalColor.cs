using System.Runtime.InteropServices;

namespace KubLog;

public static class TerminalColor
{
    public static string Escape(int foreground, int background) =>
        $"\x1b[38;2;{foreground >> 16 & 255};{foreground >> 8 & 255};{foreground & 255};48;2;{background >> 16 & 255};{background >> 8 & 255};{background & 255}m";

    public static bool EnableVirtualTerminal()
    {
        if (!OperatingSystem.IsWindows()) return Environment.GetEnvironmentVariable("TERM") != "dumb";
        var handle = GetStdHandle(-11);
        return GetConsoleMode(handle, out var mode) && SetConsoleMode(handle, mode | 0x0004);
    }

    public static ConsoleColor Nearest(int color)
    {
        int[] values = [0x000000, 0x000080, 0x008000, 0x008080, 0x800000, 0x800080, 0x808000, 0xc0c0c0,
            0x808080, 0x0000ff, 0x00ff00, 0x00ffff, 0xff0000, 0xff00ff, 0xffff00, 0xffffff];
        var best = 0;
        var distance = int.MaxValue;
        for (var i = 0; i < values.Length; i++)
        {
            var r = (color >> 16 & 255) - (values[i] >> 16 & 255);
            var g = (color >> 8 & 255) - (values[i] >> 8 & 255);
            var b = (color & 255) - (values[i] & 255);
            var current = r * r + g * g + b * b;
            if (current < distance) { best = i; distance = current; }
        }
        return (ConsoleColor)best;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GetStdHandle(int standardHandle);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetConsoleMode(IntPtr handle, out uint mode);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetConsoleMode(IntPtr handle, uint mode);
}

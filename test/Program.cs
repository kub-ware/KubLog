using System.Net;
using System.Net.Sockets;
using System.IO.Compression;
using System.Text;
using Microsoft.VisualBasic.FileIO;
using KubLog;

var tests = new (string Name, Func<Task> Run)[]
{
    ("Record-only option preserves defaults and combines with plain and format", () => Check(() => {
        Equal(false, Options.Parse([]).RecordOnly);
        var options = Options.Parse(["-d", "--plain", "--format", "txt"]);
        Equal(true, options.RecordOnly); Equal(true, options.Plain);
        Equal(514, options.Port); Equal(LogFormat.Txt, options.Format);
    })),
    ("Export default resolves to the native user directory and supports portable home paths", () => Check(() => {
        Equal(Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)), ExportPaths.UserDirectory());
        Equal(ExportPaths.UserDirectory(), ExportPaths.Resolve("~"));
        Equal(Path.Combine(ExportPaths.UserDirectory(), "Syslog"), ExportPaths.Resolve("~/Syslog"));
        Equal(Path.Combine(ExportPaths.UserDirectory(), "Syslog"), ExportPaths.Resolve("~\\Syslog"));
        Throws<ArgumentException>(() => ExportPaths.Resolve(" "));
        if (!OperatingSystem.IsWindows()) Throws<ArgumentException>(() => ExportPaths.Resolve("C:\\Users\\Name\\Logs"));
    })),
    ("Export path is documented, persists and is preserved by theme and size changes", () => Check(() => {
        var directory = TempDirectory();
        try
        {
            var settings = LogSettings.Load(directory);
            Equal("~", settings.ExportPath); Equal(ExportPaths.UserDirectory(), settings.ExportDirectory);
            var path = Path.Combine(directory, "kublog.settings.yaml");
            Equal(true, File.ReadAllText(path).Contains("exportPath: \"~\""));
            Equal(true, File.ReadAllText(path).Contains("# exportPath:"));
            settings.SaveExportPath("exported files"); settings.SaveTheme("Dracula"); settings.SaveMegabytes(250);
            var restarted = LogSettings.Load(directory);
            Equal("exported files", restarted.ExportPath);
            Equal(Path.Combine(directory, "exported files"), restarted.ExportDirectory);
            Equal("Dracula", restarted.Theme); Equal(250, restarted.Megabytes);
            var absolute = Path.Combine(directory, "more logs");
            settings.SaveExportPath(absolute); Equal(absolute, LogSettings.Load(directory).ExportDirectory);
            Equal(true, Options.Parse(["--log-dir", absolute]).LogDirectorySpecified);
            Equal(false, Options.Parse([]).LogDirectorySpecified);
        }
        finally { Directory.Delete(directory, true); }
    })),
    ("Existing block and flow YAML gain exportPath without losing values or comments", () => Check(() => {
        var directory = TempDirectory();
        try
        {
            var path = Path.Combine(directory, "kublog.settings.yaml");
            foreach (var yaml in new[] { "# own comment\nmaxLogMegabytes: 250\ntheme: Dracula\n", "{maxLogMegabytes: 250, theme: Dracula} # own comment\n", "# own comment\n" })
            {
                File.WriteAllText(path, yaml);
                var settings = LogSettings.Load(directory);
                Equal("~", settings.ExportPath); Equal(ExportPaths.UserDirectory(), settings.ExportDirectory);
                var updated = File.ReadAllText(path); Equal(true, updated.Contains("# own comment"));
                var reloaded = LogSettings.Load(directory); Equal(updated, File.ReadAllText(path));
                Equal(settings.Megabytes, reloaded.Megabytes); Equal(settings.Theme, reloaded.Theme);
            }
        }
        finally { Directory.Delete(directory, true); }
    })),
    ("OneDark Pro is the black default and default v1 preserves legacy colors", () => Check(() => {
        Equal("OneDark Pro", new LogSettings().Theme);
        Equal(0, Themes.IndexOf("Standard"));
        var normal = new TerminalSpan("Log", ConsoleColor.White, ConsoleColor.Black);
        var theme = Themes.All[Themes.IndexOf(Themes.DefaultName)];
        Equal(0x000000, theme.Apply(normal).BackgroundRgb);
        Equal(0xabb2bf, theme.Apply(normal).ForegroundRgb);
        Equal(normal, Themes.All[Themes.IndexOf("default v1")].Apply(normal));
        var directory = TempDirectory();
        try {
            File.WriteAllText(Path.Combine(directory, "kublog.settings.yaml"), "theme: Standard\n");
            var settings = LogSettings.Load(directory);
            Equal("OneDark Pro", settings.Theme); Equal(null, settings.InvalidThemeName);
            settings.SaveTheme("default v1");
            Equal("default v1", LogSettings.Load(directory).Theme);
        } finally { Directory.Delete(directory, true); }
    })),
    ("Theme popup applies choices with Enter and preserves Standard colors", () => Check(() => {
        Equal(8, Themes.All.Count); Equal("OneDark Pro", Themes.All[0].Name);
        var original = new TerminalSpan("Default colors", ConsoleColor.White, ConsoleColor.DarkBlue);
        Equal(original, Themes.All[^1].Apply(original));
        var view = new TerminalView(Options.Parse([]));
        for (var i = 1; i < Themes.All.Count - 1; i++)
        {
            view.Handle(new ConsoleKeyInfo('t', ConsoleKey.T, false, false, false));
            Equal(Themes.All[i - 1].Name, view.ThemeName);
            view.Handle(new ConsoleKeyInfo('\0', ConsoleKey.DownArrow, false, false, false));
            Equal(Themes.All[i].Name, view.ThemeName);
            view.Handle(new ConsoleKeyInfo('\r', ConsoleKey.Enter, false, false, false));
            Equal(Themes.All[i].Name, view.ThemeName);
            var themed = Themes.All[i].Apply(original);
            Equal(original.Text, themed.Text); Equal(true, themed.ForegroundRgb.HasValue);
            Equal(true, themed.BackgroundRgb.HasValue);
        }
        view.Handle(new ConsoleKeyInfo('T', ConsoleKey.T, true, false, false));
        view.Handle(new ConsoleKeyInfo('\0', ConsoleKey.Home, false, false, false));
        view.Handle(new ConsoleKeyInfo('\r', ConsoleKey.Enter, false, false, false)); Equal("OneDark Pro", view.ThemeName);
        view.Handle(new ConsoleKeyInfo('\0', ConsoleKey.F7, false, false, false));
        view.Handle(new ConsoleKeyInfo('t', ConsoleKey.T, false, false, false)); Equal("OneDark Pro", view.ThemeName);
    })),
    ("YAML settings preserve theme and rotation size across changes and restart", () => Check(() => {
        var directory = TempDirectory();
        try
        {
            var settings = LogSettings.Load(directory);
            settings.SaveMegabytes(250); settings.SaveTheme("Dracula");
            var path = Path.Combine(directory, "kublog.settings.yaml");
            var yaml = File.ReadAllText(path);
            Equal(true, yaml.Contains("maxLogMegabytes: 250")); Equal(true, yaml.Contains("theme: Dracula"));
            Equal(true, yaml.Contains("# maxLogMegabytes:")); Equal(true, yaml.Contains("1 bis 100000"));
            Equal(true, yaml.Contains("# theme:"));
            foreach (var theme in Themes.All) Equal(true, yaml.Contains("#   - " + theme.Name));
            Equal(false, File.Exists(Path.Combine(directory, "kublog.settings.json")));
            var restarted = LogSettings.Load(directory);
            Equal(250, restarted.Megabytes); Equal("Dracula", new TerminalView(Options.Parse([]), restarted).ThemeName);
            restarted.SaveMegabytes(50); Equal("Dracula", LogSettings.Load(directory).Theme);
            restarted.SaveTheme("Rosé Pine");
            Equal(50, LogSettings.Load(directory).Megabytes); Equal("Rosé Pine", LogSettings.Load(directory).Theme);
            File.WriteAllText(path, "# manually edited YAML\nmaxLogMegabytes: 75\ntheme: 'Tokyo Night' # preferred palette\n");
            Equal("Tokyo Night", LogSettings.Load(directory).Theme); Equal(75, LogSettings.Load(directory).Megabytes);
            var annotated = File.ReadAllText(path);
            Equal(true, annotated.Contains("# manually edited YAML")); Equal(true, annotated.Contains("# preferred palette"));
            Equal(true, annotated.Contains("# theme:"));
            LogSettings.Load(directory); Equal(annotated, File.ReadAllText(path));
        }
        finally { Directory.Delete(directory, true); }
    })),
    ("Legacy JSON migrates once and YAML takes precedence", () => Check(() => {
        var directory = TempDirectory();
        try
        {
            var legacy = Path.Combine(directory, "kublog.settings.json");
            File.WriteAllText(legacy, "{\"maxLogMegabytes\": 250}");
            var settings = LogSettings.Load(directory);
            Equal(250, settings.Megabytes); Equal("OneDark Pro", settings.Theme);
            Equal(true, File.Exists(Path.Combine(directory, "kublog.settings.yaml")));
            Equal(true, File.Exists(legacy));
            settings.SaveTheme("Gruvbox");
            File.WriteAllText(legacy, "{\"maxLogMegabytes\": 999}");
            Equal(250, LogSettings.Load(directory).Megabytes); Equal("Gruvbox", LogSettings.Load(directory).Theme);
        }
        finally { Directory.Delete(directory, true); }
    })),
    ("Theme popup cancels without saving, pages, and reports write errors", () => Check(() => {
        var directory = TempDirectory();
        try
        {
            var settings = LogSettings.Load(directory); var picker = new ThemePicker(settings);
            var beforeCancel = File.ReadAllText(Path.Combine(directory, "kublog.settings.yaml"));
            picker.Open(); picker.Resize(3); picker.Handle(ConsoleKey.End);
            Equal(7, picker.Cursor); Equal(5, picker.FirstRow);
            picker.Handle(ConsoleKey.Escape); Equal("OneDark Pro", settings.Theme);
            Equal(beforeCancel, File.ReadAllText(Path.Combine(directory, "kublog.settings.yaml")));
            picker.Open(); picker.Handle(ConsoleKey.DownArrow); picker.Handle(ConsoleKey.Enter);
            Equal("Catppuccin Mocha", LogSettings.Load(directory).Theme);
            picker.Open(); Equal(1, picker.Cursor); picker.Handle(ConsoleKey.T); Equal(false, picker.IsOpen);
            File.Delete(Path.Combine(directory, "kublog.settings.yaml"));
            Directory.CreateDirectory(Path.Combine(directory, "kublog.settings.yaml"));
            picker.Open(); picker.Handle(ConsoleKey.DownArrow); picker.Handle(ConsoleKey.Enter);
            Equal(true, picker.IsOpen); Equal(true, picker.Error.Length > 0); Equal("Catppuccin Mocha", settings.Theme);
        }
        finally { Directory.Delete(directory, true); }
    })),
    ("Invalid YAML settings are rejected without overwriting them", () => Check(() => {
        var directory = TempDirectory();
        try
        {
            var path = Path.Combine(directory, "kublog.settings.yaml");
            foreach (var invalid in new[] { "theme: [broken", "maxLogMegabytes: 0\n", "theme: Dracula\ntheme: Gruvbox\n" })
            {
                File.WriteAllText(path, invalid);
                Throws<InvalidDataException>(() => LogSettings.Load(directory));
                Equal(invalid, File.ReadAllText(path));
            }
        }
        finally { Directory.Delete(directory, true); }
    })),
    ("Invalid theme uses Standard and automatically opens correction without losing other settings", () => Check(() => {
        var directory = TempDirectory();
        try
        {
            var path = Path.Combine(directory, "kublog.settings.yaml");
            File.WriteAllText(path, "maxLogMegabytes: 250\ntheme: Draculla\n");
            var settings = LogSettings.Load(directory);
            Equal("OneDark Pro", settings.Theme); Equal("Draculla", settings.InvalidThemeName); Equal(250, settings.Megabytes);
            var view = new TerminalView(Options.Parse([]), settings);
            Equal(true, view.ThemeSelectionOpen); Equal("OneDark Pro", view.ThemeName);
            view.Handle(new ConsoleKeyInfo('\0', ConsoleKey.DownArrow, false, false, false));
            Equal("Catppuccin Mocha", view.ThemeName); Equal("OneDark Pro", settings.Theme);
            view.Handle(new ConsoleKeyInfo('\r', ConsoleKey.Enter, false, false, false));
            Equal(false, view.ThemeSelectionOpen); Equal(null, settings.InvalidThemeName);
            Equal("Catppuccin Mocha", LogSettings.Load(directory).Theme); Equal(250, LogSettings.Load(directory).Megabytes);
            foreach (var value in new[] { "''", "null", "Nonexistent" })
            {
                File.WriteAllText(path, "maxLogMegabytes: 250\ntheme: " + value + "\n");
                var fallback = LogSettings.Load(directory);
                Equal("OneDark Pro", fallback.Theme); Equal(true, fallback.InvalidThemeName is not null);
                Equal(250, fallback.Megabytes);
            }
            File.WriteAllText(path, "theme: dracula\n");
            Equal("Dracula", LogSettings.Load(directory).Theme); Equal(null, LogSettings.Load(directory).InvalidThemeName);
        }
        finally { Directory.Delete(directory, true); }
    })),
    ("Theme preview is temporary until confirmed and Escape restores the saved palette", () => Check(() => {
        var settings = new LogSettings(); settings.SaveTheme("Dracula");
        var view = new TerminalView(Options.Parse([]), settings);
        view.Handle(new ConsoleKeyInfo('t', ConsoleKey.T, false, false, false));
        view.Handle(new ConsoleKeyInfo('\0', ConsoleKey.DownArrow, false, false, false));
        Equal("Rosé Pine", view.ThemeName); Equal("Dracula", settings.Theme);
        view.Handle(new ConsoleKeyInfo('\0', ConsoleKey.Escape, false, false, false));
        Equal("Dracula", view.ThemeName); Equal("Dracula", settings.Theme);
    })),
    ("Each theme keeps selected rows distinct and theme changes repaint cached rows", () => Check(() => {
        var normal = new TerminalSpan("text", ConsoleColor.White, ConsoleColor.Black);
        var selected = new TerminalSpan("text", ConsoleColor.Black, ConsoleColor.Gray);
        var popup = new TerminalSpan("text", ConsoleColor.White, ConsoleColor.DarkBlue);
        foreach (var theme in Themes.All.Where(theme => theme.Palette is not null))
        {
            Equal(false, theme.Apply(normal).BackgroundRgb == theme.Apply(selected).BackgroundRgb);
            Equal(false, theme.Apply(popup).BackgroundRgb == theme.Apply(selected).BackgroundRgb);
            Equal(theme.Palette!.Red, theme.Apply(new TerminalSpan("PAUSE", ConsoleColor.Red, ConsoleColor.Black)).ForegroundRgb);
        }
        var screen = new TerminalScreen(); var writes = 0;
        void Write(int x, int y, TerminalSpan span) => writes++;
        screen.Present([[normal]], 80, Write); writes = 0;
        screen.Present([[Themes.All[1].Apply(normal)]], 80, Write); Equal(1, writes);
        writes = 0; screen.Present([[Themes.All[1].Apply(normal)]], 80, Write); Equal(0, writes);
        screen.Present([[normal]], 80, Write); Equal(1, writes);
        Equal("\x1b[38;2;30;30;46;48;2;49;50;68m", TerminalColor.Escape(0x1e1e2e, 0x313244));
        Equal(ConsoleColor.Red, TerminalColor.Nearest(0xff0000));
    })),
    ("Failed archive commit preserves the uncompressed log", async () => {
        var directory = TempDirectory();
        try
        {
            Directory.CreateDirectory(Path.Combine(directory, "kublog-127.0.0.1-2026-11-02-000001.txt.gz"));
            var entry = Parse("<14>" + new string('x', 300)) with { ReceivedAt = DateTimeOffset.Parse("2026-11-02T12:00:00Z") };
            await using (var log = new FileLog(directory, LogFormat.Txt, new LogSettings(200)))
            {
                try { await log.WriteAsync(entry); throw new Exception("Expected archive failure"); }
                catch (IOException) { }
            }
            Equal(LogOutput.Record(entry, LogFormat.Txt) + "\n",
                await File.ReadAllTextAsync(Path.Combine(directory, "kublog-127.0.0.1-2026-11-02.txt")));
            Equal(0, Directory.GetFiles(directory, "*.tmp").Length);
        }
        finally { Directory.Delete(directory, true); }
    }),
    ("Size rotation compresses complete CSV records without loss across restarts", async () => {
        var directory = TempDirectory();
        try
        {
            var settings = new LogSettings(800);
            var time = DateTimeOffset.Parse("2026-11-02T12:00:00Z");
            for (var run = 0; run < 2; run++)
            {
                await using var log = new FileLog(directory, LogFormat.Csv, settings);
                for (var i = 0; i < 8; i++)
                    await log.WriteAsync(Parse($"<14>event-{run * 8 + i:D2}, \"Grüße\"\n" + new string('x', 50)) with { Source = "192.0.2.1", ReceivedAt = time });
                await log.WriteAsync(Parse("<14>other source") with { Source = "192.0.2.2", ReceivedAt = time });
            }
            var messages = new List<string>();
            var archives = Directory.GetFiles(directory, "kublog-192.0.2.1-*.gz");
            Equal(true, archives.Length > 1);
            foreach (var file in archives.Append(Path.Combine(directory, "kublog-192.0.2.1-2026-11-02.csv")))
            {
                string text;
                if (file.EndsWith(".gz", StringComparison.Ordinal))
                {
                    await using var input = File.OpenRead(file);
                    await using var gzip = new GZipStream(input, CompressionMode.Decompress);
                    using var reader = new StreamReader(gzip);
                    text = await reader.ReadToEndAsync();
                }
                else text = await File.ReadAllTextAsync(file);
                var rows = CsvRows(text); Equal("receivedAt", rows[0][0]);
                messages.AddRange(rows.Skip(1).Select(row => row[9]));
            }
            Equal(16, messages.Count); Equal(16, messages.Distinct().Count());
            Equal(false, messages.Any(message => message.Contains("other source")));
            Equal(3, CsvRows(await File.ReadAllTextAsync(Path.Combine(directory, "kublog-192.0.2.2-2026-11-02.csv"))).Count);
            Equal(0, Directory.GetFiles(directory, "*.tmp").Length);
        }
        finally { Directory.Delete(directory, true); }
    }),
    ("TXT rotates oversized individual records and starts a new file", async () => {
        var directory = TempDirectory();
        try
        {
            var entry = Parse("<14>Grüße " + new string('x', 300)) with { ReceivedAt = DateTimeOffset.Parse("2026-11-02T12:00:00Z") };
            await using (var log = new FileLog(directory, LogFormat.Txt, new LogSettings(200))) await log.WriteAsync(entry);
            var archive = Directory.GetFiles(directory, "*.txt.gz").Single();
            await using var input = File.OpenRead(archive);
            await using var gzip = new GZipStream(input, CompressionMode.Decompress);
            using var reader = new StreamReader(gzip);
            Equal(LogOutput.Record(entry, LogFormat.Txt) + "\n", await reader.ReadToEndAsync());
            Equal(0L, new FileInfo(Directory.GetFiles(directory, "*.txt").Single()).Length);
        }
        finally { Directory.Delete(directory, true); }
    }),
    ("Rotation settings default to 100 MB, persist, validate and cancel", () => Check(() => {
        var directory = TempDirectory();
        try
        {
            var settings = LogSettings.Load(directory); Equal(100_000_000L, settings.MaximumBytes);
            var editor = new RotationEditor(settings); editor.Open();
            editor.Handle(new ConsoleKeyInfo('1', ConsoleKey.D1, false, false, false));
            editor.Handle(new ConsoleKeyInfo('\r', ConsoleKey.Enter, false, false, false));
            Equal(false, editor.IsOpen); Equal(1_000_000L, settings.MaximumBytes);
            Equal(1, LogSettings.Load(directory).Megabytes);
            editor.Open(); editor.Handle(new ConsoleKeyInfo('2', ConsoleKey.D2, false, false, false));
            editor.Handle(new ConsoleKeyInfo('\0', ConsoleKey.Escape, false, false, false)); Equal(1, settings.Megabytes);
            editor.Open(); editor.Handle(new ConsoleKeyInfo('0', ConsoleKey.D0, false, false, false));
            editor.Handle(new ConsoleKeyInfo('\r', ConsoleKey.Enter, false, false, false));
            Equal(true, editor.IsOpen); Equal(true, editor.Error.Length > 0); Equal(1, settings.Megabytes);
            Throws<ArgumentOutOfRangeException>(() => settings.ApplyMegabytes(0));
        }
        finally { Directory.Delete(directory, true); }
    })),
    ("Lowering rotation limit applies to an already open log", async () => {
        var directory = TempDirectory();
        try
        {
            var settings = new LogSettings();
            await using (var log = new FileLog(directory, LogFormat.Txt, settings))
            {
                await log.WriteAsync(Parse("<14>" + new string('x', 600_000)));
                settings.ApplyMegabytes(1);
                await log.WriteAsync(Parse("<14>after limit change"));
            }
            Equal(1, Directory.GetFiles(directory, "*.gz").Length);
            Equal(true, (await File.ReadAllTextAsync(Directory.GetFiles(directory, "*.txt").Single())).Contains("after limit change"));
        }
        finally { Directory.Delete(directory, true); }
    }),
    ("Home and End jump through the filtered list and restore live following", () => Check(() => {
        var entries = Enumerable.Range(0, 40).Select(i => Parse($"<14>row {i}")).ToArray();
        var view = new LogViewport(); view.Update(entries, 8, 80);
        view.JumpToStart(); Equal(0, view.SelectedIndex); Equal(0, view.FirstRow); Equal(false, view.Following);
        var extended = entries.Append(Parse("<14>new row")).ToArray();
        view.Update(extended, 8, 80); Equal(0, view.SelectedIndex);
        view.JumpToEnd(); Equal(40, view.SelectedIndex); Equal(33, view.FirstRow); Equal(true, view.Following);
        view.Update(extended.Append(Parse("<14>next row")).ToArray(), 8, 80); Equal(41, view.SelectedIndex);
        view.Update([], 8, 80); view.JumpToStart(); view.JumpToEnd();
        Equal(-1, view.SelectedIndex); Equal(0, view.FirstRow);
    })),
    ("Pause flashes red once per second without changing the rest of the header", () => Check(() => {
        Equal(true, TerminalStyle.PauseVisible(0)); Equal(true, TerminalStyle.PauseVisible(999));
        Equal(false, TerminalStyle.PauseVisible(1000)); Equal(false, TerminalStyle.PauseVisible(1999));
        Equal(true, TerminalStyle.PauseVisible(2000));
        var header = TerminalStyle.Header(100, "v.1.0.2", true, "192.0.2.10", 42);
        var visible = TerminalStyle.HeaderSpans(header, true, true);
        var hidden = TerminalStyle.HeaderSpans(header, true, false);
        Equal("PAUSE", visible[1].Text); Equal(ConsoleColor.Red, visible[1].Foreground);
        Equal("     ", hidden[1].Text); Equal(visible[0], hidden[0]); Equal(visible[2], hidden[2]);
        var live = TerminalStyle.HeaderSpans(TerminalStyle.Header(100, "v.1.0.2", false, null, 42), false, false);
        Equal(1, live.Length); Equal(true, live[0].Text.Contains("LIVE")); Equal(ConsoleColor.White, live[0].Foreground);
    })),
    ("Header centers live state and right-aligns source and packet count", () => Check(() => {
        var header = TerminalStyle.Header(100, "v.1.0.1", false, "192.0.2.10", 1234);
        Equal(100, header.Length); Equal(true, header.StartsWith("KubLog v.1.0.1"));
        Equal((100 - 4) / 2, header.IndexOf("LIVE", StringComparison.Ordinal));
        Equal(true, header.EndsWith("Pakete: 1234"));
        Equal(true, header.IndexOf("Quelle: 192.0.2.10", StringComparison.Ordinal) < header.IndexOf("Pakete:", StringComparison.Ordinal));
        Equal(false, header.Contains("UDP"));
        Equal((100 - 5) / 2, TerminalStyle.Header(100, "v.1.0.1", true, null, 0).IndexOf("PAUSE", StringComparison.Ordinal));
        foreach (var width in new[] { 1, 10, 40, 79 }) Equal(width, TerminalStyle.Header(width, "v.1.0.1", false, "2001:db8::1", 10).Length);
    })),
    ("Interface lines are gray independently of row and popup colors", () => Check(() => {
        var spans = TerminalStyle.GrayLines([new("Label │ value", ConsoleColor.Green, ConsoleColor.Black),
            new("├───┤", ConsoleColor.White, ConsoleColor.DarkBlue)]);
        Equal("Label │ value├───┤", string.Concat(spans.Select(span => span.Text)));
        foreach (var span in spans)
            if (span.Text.Any(character => character is '│' or '─' or '├' or '┤')) Equal(ConsoleColor.Gray, span.Foreground);
        Equal(ConsoleColor.Green, spans[0].Foreground);
    })),
    ("Severity popup applies with Enter and cancels without changing the filter", () => Check(() => {
        var picker = new SeverityPicker();
        picker.Open(); picker.Handle(ConsoleKey.UpArrow);
        Equal(7, picker.Selected); Equal(6, picker.Cursor);
        picker.Handle(ConsoleKey.Escape); Equal(7, picker.Selected); Equal(false, picker.IsOpen);
        picker.Open(); Equal(7, picker.Cursor);
        picker.Handle(ConsoleKey.Home); picker.Handle(ConsoleKey.DownArrow);
        picker.Handle(ConsoleKey.Enter); Equal(1, picker.Selected);
        picker.Open(); picker.Handle(ConsoleKey.End); picker.Handle(ConsoleKey.F4);
        Equal(1, picker.Selected); Equal(false, picker.IsOpen);
    })),
    ("Popup keeps background information and displays source details", () => Check(() => {
        var frame = Enumerable.Range(0, 24).Select(i => new[] {
            new TerminalSpan(TerminalView.Fit($"background {i}", 79), ConsoleColor.Gray, ConsoleColor.Black)
        }).ToArray();
        var top = frame[0]; var menu = frame[23];
        PopupMenu.Overlay(frame, 79, "Quellen", "Absender-IP / Hostname / empfangen",
            ["Alle Quellen  42", "192.0.2.10  router-a  30", "192.0.2.20  router-b  12"], 1, 0);
        Equal(true, ReferenceEquals(top, frame[0])); Equal(true, ReferenceEquals(menu, frame[23]));
        var text = string.Join('\n', frame.Select(row => string.Concat(row.Select(span => span.Text))));
        Equal(true, text.Contains("192.0.2.10  router-a  30"));
        Equal(true, text.Contains("192.0.2.20  router-b  12"));
        Equal(true, frame.SelectMany(row => row).Any(span => span.Background == ConsoleColor.Gray && span.Text.Contains("router-a")));
        foreach (var row in frame) Equal(79, row.Sum(span => span.Text.Length));
    })),
    ("Column rules align through header, data and blank rows", () => Check(() => {
        var table = new FieldTable();
        var entry = Parse("<14>log_id=\"1\" action=\"allow\"");
        table.Update([entry], 80);
        var header = table.HeaderLine(); var row = table.Row(entry); var empty = table.EmptyLine(); var rule = table.RuleLine();
        for (var i = 0; i < header.Length; i++)
            if (header[i] == '│') { Equal('│', row[i]); Equal('│', empty[i]); Equal('┼', rule[i]); }
        Equal("v.1.0.100", AppVersion.Format(new Version(1, 0, 100)));
    })),
    ("Separate daily files per source in CSV and TXT, including IPv6", async () => {
        foreach (var format in new[] { LogFormat.Csv, LogFormat.Txt })
        {
            var directory = TempDirectory();
            try
            {
                var time = DateTimeOffset.Parse("2026-11-02T23:59:59Z");
                var first = Parse("<14>only-source-a") with { Source = "192.0.2.1", Hostname = "same-host", ReceivedAt = time };
                var second = Parse("<14>only-source-b") with { Source = "2001:db8::1", Hostname = "same-host", ReceivedAt = time };
                await using (var log = new FileLog(directory, format))
                {
                    await log.WriteAsync(first); await log.WriteAsync(second); await log.WriteAsync(first);
                    await log.WriteAsync(second with { ReceivedAt = time.AddSeconds(1) });
                }
                var extension = format.ToString().ToLowerInvariant();
                var a = await File.ReadAllTextAsync(Path.Combine(directory, $"kublog-192.0.2.1-2026-11-02.{extension}"));
                var b = await File.ReadAllTextAsync(Path.Combine(directory, $"kublog-2001_db8__1-2026-11-02.{extension}"));
                Equal(true, a.Contains("only-source-a")); Equal(false, a.Contains("only-source-b"));
                Equal(true, b.Contains("only-source-b")); Equal(false, b.Contains("only-source-a"));
                Equal(true, File.Exists(Path.Combine(directory, $"kublog-2001_db8__1-2026-11-03.{extension}")));
                Equal(3, Directory.GetFiles(directory).Length);
                if (format == LogFormat.Csv) { Equal(3, CsvRows(a).Count); Equal(2, CsvRows(b).Count); }
                else { Equal(2, a.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length); }
            }
            finally { Directory.Delete(directory, true); }
        }
    }),
    ("Many sources reopen files without duplicate CSV headers", async () => {
        var directory = TempDirectory();
        try
        {
            var first = Parse("<14>first") with { Source = "192.0.2.1", ReceivedAt = DateTimeOffset.Parse("2026-11-02T12:00:00Z") };
            await using (var log = new FileLog(directory))
            {
                for (var i = 1; i <= 70; i++) await log.WriteAsync(first with { Source = $"192.0.2.{i}" });
                await log.WriteAsync(first);
            }
            Equal(70, Directory.GetFiles(directory).Length);
            var rows = CsvRows(await File.ReadAllTextAsync(Path.Combine(directory, "kublog-192.0.2.1-2026-11-02.csv")));
            Equal(3, rows.Count); Equal("receivedAt", rows[0][0]); Equal("192.0.2.1", rows[2][1]);
        }
        finally { Directory.Delete(directory, true); }
    }),
    ("Incoming log updates do not repaint the selected column header or menu", () => Check(() => {
        var screen = new TerminalScreen();
        TerminalSpan[] header = [new("log_id", ConsoleColor.Black, ConsoleColor.Cyan),
            new(" action", ConsoleColor.Cyan, ConsoleColor.Black)];
        TerminalSpan[] menu = [new("F7 Suche", ConsoleColor.Black, ConsoleColor.Cyan)];
        var writes = new List<(int Column, int Row, TerminalSpan Span)>();
        void Write(int x, int y, TerminalSpan span) => writes.Add((x, y, span));
        screen.Present([header, [new("old message", ConsoleColor.Green, ConsoleColor.Black)], menu], 80, Write);
        Equal(1, writes.Count(write => write.Row == 0 && write.Column == 0));
        Equal(ConsoleColor.Cyan, writes.First(write => write.Row == 0).Span.Background);
        writes.Clear();
        screen.Present([header, [new("new message", ConsoleColor.Green, ConsoleColor.Black)], menu], 80, Write);
        Equal(1, writes.Count); Equal(1, writes[0].Row);
        writes.Clear();
        screen.Present([header, [new("new message", ConsoleColor.Green, ConsoleColor.Black)], menu], 80, Write);
        Equal(0, writes.Count);
        screen.Present([header, [new("new message", ConsoleColor.Green, ConsoleColor.Black)], menu], 60, Write);
        Equal(true, writes.Any(write => write.Row == 0));
    })),
    ("Column position remains stable when long buffered messages expire", () => Check(() => {
        var table = new FieldTable();
        var longEntry = Parse("<14>log_id=\"123456789012345678901234567890\" action=\"allow\"");
        var shortEntry = Parse("<14>log_id=\"1\" action=\"deny\"");
        table.Update([longEntry, shortEntry], 80); table.Move(1);
        var position = table.SelectedStart;
        table.Update([shortEntry], 80);
        Equal("action", table.SelectedName); Equal(position, table.SelectedStart);
        table.ResetLayout(); table.Update([shortEntry], 80);
        Equal(true, table.SelectedStart < position);
    })),
    ("Source selection filters by sender IP and can return to all sources", () => Check(() => {
        var first = Parse("<14>log_id=\"1\"") with { Source = "192.0.2.1", Hostname = "router-a" };
        var second = Parse("<14>action=\"deny\"") with { Source = "192.0.2.2", Hostname = "router-a" };
        var sources = new SourcePicker();
        sources.Observe(first); sources.Observe(second); sources.Observe(first);
        Equal(3, sources.Choices().Length); Equal(3L, sources.Choices()[0].Count);
        Equal(2L, sources.Choices()[1].Count);
        sources.Open(); sources.Handle(ConsoleKey.DownArrow); sources.Handle(ConsoleKey.Enter);
        Equal("192.0.2.1", sources.SelectedSource);
        Equal(true, sources.Matches(first)); Equal(false, sources.Matches(second));
        var table = new FieldTable();
        table.Update(new[] { first, second }.Where(sources.Matches).ToArray(), 80);
        Equal(true, table.Headers.Contains("log_id")); Equal(false, table.Headers.Contains("action"));
        sources.Open(); sources.Handle(ConsoleKey.Home); sources.Handle(ConsoleKey.Enter);
        Equal(null, sources.SelectedSource); Equal(true, sources.Matches(second));
    })),
    ("Source picker cancellation, paging and live discovery preserve selection", () => Check(() => {
        var sources = new SourcePicker();
        for (var i = 1; i <= 20; i++) sources.Observe(Parse("<14>test") with { Source = $"192.0.2.{i}" });
        sources.Open(); sources.Resize(5); sources.Handle(ConsoleKey.PageDown);
        Equal(5, sources.Cursor); Equal(1, sources.FirstRow);
        sources.Handle(ConsoleKey.Enter); Equal("192.0.2.5", sources.SelectedSource);
        sources.Open(); sources.Handle(ConsoleKey.DownArrow);
        sources.Observe(Parse("<14>new source") with { Source = "2001:db8::1" });
        Equal(6, sources.Cursor);
        sources.Handle(ConsoleKey.Escape); Equal("192.0.2.5", sources.SelectedSource);
        sources.Open(); Equal(5, sources.Cursor);
        sources.Handle(ConsoleKey.End); sources.Handle(ConsoleKey.Enter);
        Equal("2001:db8::1", sources.SelectedSource);
    })),
    ("Structured fields: empty values, spaces, quotes and unquoted values", () => Check(() => {
        var fields = MessageFields.Parse("prefix log_id=\"\" action=\"allow\" msg=\"hello world\" path=\"C:\\\\logs\" quote=\"say \\\"yes\\\"\" count=42");
        Equal("", fields["log_id"]); Equal("allow", fields["action"]);
        Equal("hello world", fields["msg"]); Equal("C:\\logs", fields["path"]);
        Equal("say \"yes\"", fields["quote"]); Equal("42", fields["count"]);
        Equal(0, MessageFields.Parse("ordinary message without fields").Count);
    })),
    ("Dynamic columns align mixed schemas and keep selected column visible", () => Check(() => {
        var first = Parse("<14>log_id=\"123\" action=\"allow\"");
        var second = Parse("<14>log_id=\"\" srcip=\"192.0.2.10\"");
        var table = new FieldTable();
        table.Update([first, second, Parse("<14>plain message")], 40);
        Equal(true, table.Active); Equal("log_id", table.SelectedName);
        Equal("Zeit,Quelle,Level,log_id,action,srcip,Nachricht", string.Join(',', table.Headers));
        Equal(true, table.Row(first).Contains("123"));
        Equal(true, table.Row(second).Contains("192.0.2.10"));
        table.Move(1); Equal("action", table.SelectedName);
        Equal(true, table.SelectedStart >= table.Offset);
        Equal(true, table.SelectedStart + table.SelectedWidth <= table.Offset + 40);
        table.Update([first, second, Parse("<14>new_field=\"new\"")], 40);
        Equal("action", table.SelectedName);
        table.Move(-100); Equal("Zeit", table.SelectedName); Equal(0, table.Offset);
        table.Update([], 40); Equal(false, table.Active);
    })),
    ("Scroll by row and page, preserve selection during live arrival and eviction", () => Check(() => {
        var entries = Enumerable.Range(0, 30).Select(i => Parse($"<14>message {i}")).ToArray();
        var viewport = new LogViewport();
        viewport.Update(entries, 8, 80);
        Equal(29, viewport.SelectedIndex); Equal(22, viewport.FirstRow);
        viewport.Move(-1);
        Equal(28, viewport.SelectedIndex); Equal(false, viewport.Following);
        viewport.Page(-1);
        Equal(20, viewport.SelectedIndex); Equal(14, viewport.FirstRow);
        var extended = entries.Append(Parse("<14>new arrival")).ToArray();
        viewport.Update(extended, 8, 80);
        Equal(20, viewport.SelectedIndex); Equal(14, viewport.FirstRow);
        viewport.Update(extended.Skip(1).ToArray(), 8, 80);
        Equal(19, viewport.SelectedIndex); Equal(13, viewport.FirstRow);
        viewport.Page(1);
        Equal(27, viewport.SelectedIndex); Equal(21, viewport.FirstRow);
        viewport.Move(100);
        Equal(29, viewport.SelectedIndex); Equal(true, viewport.Following);
        viewport.Update(extended, 8, 80);
        Equal(30, viewport.SelectedIndex);
    })),
    ("Horizontal scroll bounds, empty results and terminal resize", () => Check(() => {
        var viewport = new LogViewport();
        viewport.Update([Parse("<14>" + new string('x', 200))], 10, 80);
        viewport.ScrollHorizontal(1); Equal(1, viewport.HorizontalOffset);
        viewport.ScrollHorizontal(-1); Equal(0, viewport.HorizontalOffset);
        viewport.ScrollHorizontal(-100); Equal(0, viewport.HorizontalOffset);
        viewport.ScrollHorizontal(10000); Equal(true, viewport.HorizontalOffset > 0);
        viewport.Update([Parse("<14>short")], 20, 1000); Equal(0, viewport.HorizontalOffset);
        viewport.Update([], 0, 1); viewport.Page(-1); viewport.Move(1);
        Equal(-1, viewport.SelectedIndex); Equal(0, viewport.FirstRow);
        Equal("ße t", TerminalView.Fit("Grüße test", 4, 3));
    })),
    ("Default is IPv4 UDP 514", () => Check(() => {
        var options = Options.Parse([]);
        Equal(514, options.Port); Equal(IPAddress.Any, options.Host); Equal("logs", options.LogDirectory);
        Equal(LogFormat.Csv, options.Format);
        Equal(LogFormat.Txt, Options.Parse(["--format", "TXT"]).Format);
        var custom = Options.Parse(["--port", "5514", "--host", "::", "--plain", "--log-dir", "custom"]);
        Equal(5514, custom.Port); Equal(IPAddress.IPv6Any, custom.Host); Equal(true, custom.Plain);
    })),
    ("Reject invalid arguments", () => Check(() => {
        foreach (var args in new[] { new[] { "--port", "0" }, ["--port", "65536"], ["--port", "-1"],
            ["--port", "abc"], ["--host", "invalid"], ["--port"], ["--unknown"], ["--log-dir", " "],
            ["--format", "json"], ["--format"], ["--format", "0"] })
            Throws<ArgumentException>(() => Options.Parse(args));
    })),
    ("RFC3164 priority and headers", () => Check(() => {
        var entry = Parse("<34>Oct 11 22:14:15 router sshd: login");
        Equal(4, entry.Facility); Equal(2, entry.Severity);
        Equal("router", entry.Hostname); Equal("sshd: login", entry.Message);
        Equal("Oct 11 22:14:15", entry.Timestamp);
    })),
    ("RFC5424 structured data and UTF-8", () => Check(() => {
        var entry = Parse("<165>1 2026-11-02T12:00:00Z router app 12 ID [meta x=\"a\"] Grüße");
        Equal("app", entry.App); Equal(5, entry.Severity); Equal("12", entry.Procid);
        Equal("ID", entry.Msgid); Equal("[meta x=\"a\"] Grüße", entry.Message);
    })),
    ("Raw input and priority boundaries", () => Check(() => {
        foreach (var raw in new[] { "", "<999>bad", "<192>bad", "<x>bad", "plain\nmessage" })
        { var entry = Parse(raw); Equal(null, entry.Severity); Equal(raw, entry.Raw); Equal(raw, entry.Message); }
        Equal(0, Parse("<0>x").Severity); Equal(23, Parse("<191>x").Facility); Equal(7, Parse("<191>x").Severity);
    })),
    ("Control sequences removed only from display", () => Check(() => {
        const string raw = "\x1b[2Jhello\n\x1b]0;title\a" + "world";
        Equal("hello world", Syslog.Safe(raw)); Equal(raw, Parse(raw).Raw);
        Equal("abc", Syslog.Safe("\x1b]8;;https://example.org\x1b\\abc\x1b]8;;\x1b\\"));
    })),
    ("CSV roundtrip, daily rotation and single header on append", async () => {
        var directory = TempDirectory();
        try
        {
            var first = Parse("<14>Grüße, \"quoted\"\r\nsecond line\\path") with { ReceivedAt = DateTimeOffset.Parse("2026-11-02T23:59:59Z") };
            await using (var log = new FileLog(directory)) {
                await log.WriteAsync(first);
                await log.WriteAsync(first with { ReceivedAt = first.ReceivedAt.AddSeconds(1) });
            }
            await using (var log = new FileLog(directory)) await log.WriteAsync(first);
            var rows = CsvRows(await File.ReadAllTextAsync(Path.Combine(directory, "kublog-127.0.0.1-2026-11-02.csv")));
            Equal(3, rows.Count); Equal(11, rows[0].Length);
            Equal("receivedAt", rows[0][0]); Equal("raw", rows[0][10]);
            Equal(first.Raw, rows[1][10]); Equal(first.Message, rows[1][9]); Equal(first.Raw, rows[2][10]);
            Equal(2, CsvRows(await File.ReadAllTextAsync(Path.Combine(directory, "kublog-127.0.0.1-2026-11-03.csv"))).Count);
        }
        finally { Directory.Delete(directory, true); }
    }),
    ("TXT preserves Unicode and escapes line breaks and controls", async () => {
        var directory = TempDirectory();
        try
        {
            var entry = Parse("<14>Grüße, \"quoted\"\r\nline\t\\path\x1b[2J");
            await using (var log = new FileLog(directory, LogFormat.Txt)) await log.WriteAsync(entry);
            await using (var log = new FileLog(directory, LogFormat.Txt)) await log.WriteAsync(entry);
            var file = Directory.GetFiles(directory, "*.txt").Single();
            var lines = await File.ReadAllLinesAsync(file);
            Equal(2, lines.Length);
            Equal(true, lines[0].Contains("message=Grüße, \"quoted\"\\r\\nline\\t\\\\path\\u001b[2J"));
            Equal(true, lines[0].Contains("raw=<14>Grüße"));
            Equal(false, lines[0].Contains('\x1b'));
        }
        finally { Directory.Delete(directory, true); }
    }),
    ("Real IPv4 UDP persisted before notification and clean cancellation", () => Receive(IPAddress.Loopback, IPAddress.Loopback)),
    ("Real UDP in TXT format", () => Receive(IPAddress.Loopback, IPAddress.Loopback, LogFormat.Txt)),
    ("Real IPv6 UDP and dual-stack IPv4", async () => {
        if (!Socket.OSSupportsIPv6) { Console.WriteLine("  IPv6 unavailable, skipped"); return; }
        await Receive(IPAddress.IPv6Loopback, IPAddress.IPv6Loopback);
        await Receive(IPAddress.IPv6Any, IPAddress.Loopback);
    }),
    ("Log write failures reach caller", async () => {
        var directory = TempDirectory();
        var blocker = Path.Combine(directory, "file");
        await File.WriteAllTextAsync(blocker, "not a directory");
        using var server = new SyslogServer(IPAddress.Loopback, 0);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var receive = server.RunAsync(blocker, _ => throw new Exception("Must not display unpersisted entry"), cancellation.Token);
        using var client = new UdpClient(AddressFamily.InterNetwork);
        try
        {
            await client.SendAsync(Encoding.UTF8.GetBytes("<14>disk error"), server.Endpoint);
            try { await receive; throw new Exception("Expected file error"); }
            catch (IOException) { }
        }
        finally { cancellation.Cancel(); Directory.Delete(directory, true); }
    })
};

var failures = 0;
foreach (var test in tests)
{
    try { await test.Run(); Console.WriteLine($"PASS {test.Name}"); }
    catch (Exception error) { failures++; Console.Error.WriteLine($"FAIL {test.Name}: {error}"); }
}
Console.WriteLine($"{tests.Length - failures}/{tests.Length} passed");
return failures == 0 ? 0 : 1;

static SyslogEntry Parse(string raw) => Syslog.Parse(Encoding.UTF8.GetBytes(raw), "127.0.0.1");
static Task Check(Action action) { action(); return Task.CompletedTask; }
static void Equal<T>(T expected, T actual) {
    if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new Exception($"Expected '{expected}', got '{actual}'");
}
static void Throws<T>(Action action) where T : Exception {
    try { action(); } catch (T) { return; }
    throw new Exception($"Expected {typeof(T).Name}");
}
static string TempDirectory() => Directory.CreateTempSubdirectory("kublog-test-").FullName;

static List<string[]> CsvRows(string text)
{
    using var parser = new TextFieldParser(new StringReader(text)) { HasFieldsEnclosedInQuotes = true, TrimWhiteSpace = false };
    parser.SetDelimiters(",");
    var rows = new List<string[]>();
    while (!parser.EndOfData) rows.Add(parser.ReadFields()!);
    return rows;
}

static async Task Receive(IPAddress host, IPAddress destination, LogFormat format = LogFormat.Csv)
{
    var directory = TempDirectory();
    using var server = new SyslogServer(host, 0);
    using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(5));
    var notified = new TaskCompletionSource<SyslogEntry>(TaskCreationOptions.RunContinuationsAsynchronously);
    var receive = server.RunAsync(directory, entry => {
        try {
            var file = Directory.GetFiles(directory, $"*.{format.ToString().ToLowerInvariant()}").Single();
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(stream);
            var saved = reader.ReadToEnd();
            if (format == LogFormat.Csv) Equal(entry.Raw, CsvRows(saved)[1][10]);
            else Equal(true, saved.Contains($"raw={entry.Raw}"));
            notified.TrySetResult(entry);
        } catch (Exception error) { notified.TrySetException(error); }
    }, cancellation.Token, format);
    using var client = new UdpClient(destination.AddressFamily);
    try
    {
        const string raw = "<14>Nov  2 12:00:00 testhost demo: Grüße";
        await client.SendAsync(Encoding.UTF8.GetBytes(raw), new IPEndPoint(destination, server.Endpoint.Port));
        var entry = await notified.Task.WaitAsync(cancellation.Token);
        Equal(raw, entry.Raw); Equal("testhost", entry.Hostname); Equal(6, entry.Severity);
        cancellation.Cancel();
        await receive.WaitAsync(TimeSpan.FromSeconds(2));
    }
    finally { cancellation.Cancel(); await receive; Directory.Delete(directory, true); }
}

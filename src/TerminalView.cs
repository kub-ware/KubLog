using System.Globalization;
using System.Text;

namespace KubLog;

public sealed class TerminalView
{
    private readonly Options options;
    private readonly LogSettings logSettings;
    private readonly RotationEditor rotation;
    private readonly ThemePicker themePicker;
    public TerminalView(Options options, LogSettings? settings = null)
    {
        this.options = options;
        logSettings = settings ?? new LogSettings();
        rotation = new RotationEditor(logSettings);
        themePicker = new ThemePicker(logSettings);
        if (logSettings.InvalidThemeName is not null) themePicker.Open();
    }
    private readonly object gate = new();
    private readonly Queue<SyslogEntry> entries = new();
    private long total;
    private bool paused, editing, help;
    private string filter = "", draft = "";
    private readonly SeverityPicker severity = new();
    private int maxSeverity => severity.Selected;
    private int revision, renderedRevision = -1, lastWidth, lastHeight;
    private long pauseStarted;
    private bool renderedPauseVisible = true;
    private SyslogEntry[] frozen = [];
    private readonly LogViewport viewport = new();
    private readonly FieldTable table = new();
    private readonly SourcePicker sources = new();
    private readonly TerminalScreen screen = new();
    private int themeIndex => Math.Max(0, Themes.IndexOf(ThemeName));
    public string ThemeName => themePicker.PreviewTheme;
    public bool ThemeSelectionOpen => themePicker.IsOpen;
    private static readonly ConsoleColor[] Colors = [ConsoleColor.Red, ConsoleColor.Red, ConsoleColor.Red,
        ConsoleColor.DarkRed, ConsoleColor.Yellow, ConsoleColor.Cyan, ConsoleColor.Green, ConsoleColor.DarkGray];

    public void Add(SyslogEntry entry)
    {
        lock (gate)
        {
            total++;
            sources.Observe(entry);
            entries.Enqueue(entry);
            if (entries.Count > 2000) entries.Dequeue();
            Interlocked.Increment(ref revision);
        }
    }

    public bool Handle(ConsoleKeyInfo key)
    {
        Interlocked.Increment(ref revision);
        if (key.Key == ConsoleKey.C && key.Modifiers.HasFlag(ConsoleModifiers.Control)) return false;
        if (key.Key == ConsoleKey.F10) return false;
        if (themePicker.IsOpen) { themePicker.Handle(key.Key); return true; }
        if (key.Key == ConsoleKey.T && !editing) { themePicker.Open(); return true; }
        if (rotation.IsOpen) { rotation.Handle(key); return true; }
        if (sources.IsOpen)
        {
            if (sources.Handle(key.Key)) { viewport.Reset(); table.ResetLayout(); }
            return true;
        }
        if (severity.IsOpen)
        {
            if (severity.Handle(key.Key)) viewport.Reset();
            return true;
        }
        if (key.Key == ConsoleKey.F1) { help = !help; return true; }
        if (editing)
        {
            if (key.Key == ConsoleKey.Escape) editing = false;
            else if (key.Key == ConsoleKey.Enter) { filter = draft; editing = false; viewport.Reset(); }
            else if (key.Key == ConsoleKey.Backspace) draft = draft.Length == 0 ? "" : draft[..^1];
            else if (!char.IsControl(key.KeyChar)) draft += key.KeyChar;
            return true;
        }
        switch (key.Key)
        {
            case ConsoleKey.LeftArrow:
                if (!help) { if (table.Active) table.Move(-1); else viewport.ScrollHorizontal(-1); } break;
            case ConsoleKey.RightArrow:
                if (!help) { if (table.Active) table.Move(1); else viewport.ScrollHorizontal(1); } break;
            case ConsoleKey.UpArrow: if (!help) viewport.Move(-1); break;
            case ConsoleKey.DownArrow: if (!help) viewport.Move(1); break;
            case ConsoleKey.PageUp: if (!help) viewport.Page(-1); break;
            case ConsoleKey.PageDown: if (!help) viewport.Page(1); break;
            case ConsoleKey.Home: if (!help) viewport.JumpToStart(); break;
            case ConsoleKey.End: if (!help) viewport.JumpToEnd(); break;
            case ConsoleKey.Q: return false;
            case ConsoleKey.F3: sources.Open(); help = false; break;
            case ConsoleKey.F5: rotation.Open(); help = false; break;
            case ConsoleKey.Spacebar:
            case ConsoleKey.P:
                lock (gate)
                {
                    paused = !paused;
                    if (paused) { frozen = entries.ToArray(); pauseStarted = Environment.TickCount64; }
                }
                break;
            case ConsoleKey.F7: editing = true; draft = filter; help = false; break;
            case ConsoleKey.F4:
            case ConsoleKey.S: severity.Open(); help = false; break;
            case ConsoleKey.F8:
            case ConsoleKey.C: lock (gate) { entries.Clear(); frozen = []; } viewport.Reset(); table.ResetLayout(); break;
            default: if (key.KeyChar == '/') { editing = true; draft = filter; } break;
        }
        return true;
    }

    public void Render()
    {
        var width = Math.Max(1, Console.WindowWidth - 1);
        var height = Math.Max(1, Console.WindowHeight);
        var currentRevision = Volatile.Read(ref revision);
        var pauseVisible = !paused || TerminalStyle.PauseVisible(Environment.TickCount64 - pauseStarted);
        if (currentRevision == renderedRevision && width == lastWidth && height == lastHeight && pauseVisible == renderedPauseVisible) return;
        SyslogEntry[] snapshot;
        long count;
        lock (gate) { snapshot = paused ? frozen : entries.ToArray(); count = total; }
        var sourceSnapshot = snapshot.Where(sources.Matches).ToArray();
        var matching = sourceSnapshot.Where(e => (e.Severity is null || e.Severity <= maxSeverity) &&
            Syslog.Line(e).Contains(filter, StringComparison.OrdinalIgnoreCase)).ToArray();
        table.Update(sourceSnapshot, width);
        var searchVisible = editing || filter.Length > 0;
        var headerRow = searchVisible ? 4 : 2;
        var logStart = headerRow + (table.Active ? 2 : 0);
        var pageRows = Math.Max(0, height - logStart - 2);
        viewport.Update(matching, pageRows, width);
        var rows = new List<(string Text, ConsoleColor Color)>
        {
            (TerminalStyle.Header(width, AppVersion.Current, paused, sources.SelectedSource, count), ConsoleColor.White),
            (new string('─', width), ConsoleColor.Gray)
        };
        if (searchVisible)
        {
            rows.Add(($" Suche: {(editing ? draft + "_" : filter)}", ConsoleColor.White));
            rows.Add((new string('─', width), ConsoleColor.Gray));
        }
        if (table.Active && !help)
        {
            rows.Add((table.HeaderLine(), ConsoleColor.White));
            rows.Add((table.RuleLine(), ConsoleColor.Gray));
        }
        if (help)
        {
            string[] helpRows = ["", " KubLog - Hilfe", "",
                " Space / P: Pause/Weiter; Empfang und Dateien laufen weiter.",
                " F3: Quelle waehlen. Enter anwenden, Escape abbrechen.",
                " F7 / /: Textsuche. Enter anwenden, Escape abbrechen.",
                " F4 / S: Logstufen-Popup. F8 / C: Ansicht leeren.",
                " F5: Loggroesse in MB und GZIP-Rotation einstellen.",
                " T: Theme-Popup oeffnen; Auswahl wird gespeichert.",
                " Pfeile: Zeile hoch/runter, links/rechts zwischen Spalten.",
                " Bild auf/ab: Eine Seite. Aktuelle Zeile ist invertiert.",
                " Pos 1 / Ende: Erste bzw. letzte Nachricht anzeigen.",
                " F10 / Q / Strg+C: Beenden. F1: Hilfe ein-/ausblenden.", "",
                " Startoptionen:", " --host <IP>       Empfangsadresse (Standard 0.0.0.0)",
                " --port <Port>     UDP-Port (Standard 514)",
                " --format csv|txt  Dateiformat (Standard CSV)",
                " --log-dir <Pfad>  Exportpfad ueberschreiben (sonst YAML / Home)",
                " --plain           CSV/TXT-Ausgabe ohne TUI", " --help            Kommandozeilenhilfe"];
            rows.AddRange(helpRows.Select(text => (text, ConsoleColor.Gray)));
        }
        else
        {
            var visible = matching.Skip(viewport.FirstRow).Take(pageRows);
            foreach (var entry in visible)
                rows.Add((table.Active ? table.Row(entry) : Syslog.Line(entry), entry.Severity is int s ? Colors[s] : ConsoleColor.Gray));
        }
        var bodyHeight = Math.Max(0, height - 2);
        if (rows.Count > bodyHeight) rows.RemoveRange(bodyHeight, rows.Count - bodyHeight);
        while (rows.Count < bodyHeight) rows.Add((table.Active && !help ? table.EmptyLine() : "", ConsoleColor.Gray));
        rows.Add(($" Theme: {ThemeName} | Zeile {viewport.SelectedIndex + 1}/{matching.Length} | Spalte {(table.Active ? table.SelectedName : (viewport.HorizontalOffset + 1).ToString())} | {Syslog.Severities[maxSeverity]}+ | {(viewport.Following ? "Folgen" : "Blaettern")}", ConsoleColor.Gray));
        var frame = new TerminalSpan[height][];
        for (var y = 0; y < Math.Min(height - 1, rows.Count); y++)
        {
            var isLog = !help && y >= logStart && y - logStart < Math.Min(pageRows, matching.Length - viewport.FirstRow);
            var selected = isLog && viewport.FirstRow + y - logStart == viewport.SelectedIndex;
            var background = selected ? ConsoleColor.Gray : ConsoleColor.Black;
            var foreground = selected ? ConsoleColor.Black : rows[y].Color;
            var isHeader = !help && table.Active && y == headerRow;
            var isTable = !help && table.Active && y >= headerRow && y < height - 2;
            var text = Fit(rows[y].Text, width, isTable ? table.Offset : isLog ? viewport.HorizontalOffset : 0);
            frame[y] = [new TerminalSpan(text, foreground, background)];
            if (isHeader)
            {
                var column = table.SelectedStart - table.Offset;
                var length = Math.Min(table.SelectedWidth, width - column);
                if (column >= 0 && length > 0)
                {
                    // Compose the selected header before writing, with no unselected pass.
                    frame[y] = [
                        new TerminalSpan(Fit(text, column), foreground, background),
                        new TerminalSpan(Fit(table.SelectedName, length), ConsoleColor.White, ConsoleColor.DarkBlue),
                        new TerminalSpan(Fit(text, width - column - length, column + length), foreground, background)
                    ];
                }
            }
        }
        frame[height - 1] = Menu(width);
        if (height > 1) frame[0] = TerminalStyle.HeaderSpans(rows[0].Text, paused, pauseVisible);
        if (sources.IsOpen)
        {
            sources.Resize(PopupMenu.VisibleRows(height));
            var choices = sources.Choices();
            PopupMenu.Overlay(frame, width, "Quellen", "Absender-IP          Hostname                  Empfangen",
                choices.Select(source => $" {source.Address ?? "Alle Quellen",-20} {source.Hostname,-24} {source.Count}").ToArray(),
                sources.Cursor, sources.FirstRow);
        }
        if (severity.IsOpen)
            PopupMenu.Overlay(frame, width, "Logstufe", "Gewaehlte Stufe und dringender; RAW bleibt sichtbar",
                Syslog.Severities.Select((name, level) => $" {level}  {name,-8} {(level == 7 ? "Alle Logstufen" : "und dringender")}").ToArray(),
                severity.Cursor, Math.Max(0, severity.Cursor - PopupMenu.VisibleRows(height) + 1), 60);
        if (rotation.IsOpen)
            PopupMenu.Overlay(frame, width, "Log-Rotation", "Maximale Dateigroesse je Quelle (1 MB = 1000000 Byte)",
                [$" Groesse: {rotation.Draft}_ MB", " Bei Erreichen: GZIP-Archiv und neue Logdatei.",
                 " Gilt fuer alle Quellen; wird dauerhaft gespeichert.", rotation.Error.Length > 0 ? " " + rotation.Error : " Enter speichern, Escape abbrechen."], 0, 0, 70);
        if (themePicker.IsOpen)
        {
            themePicker.Resize(PopupMenu.VisibleRows(height));
            var warning = themePicker.InvalidName;
            var heading = themePicker.Error.Length > 0 ? themePicker.Error : warning is not null
                ? $"Falscher Theme-Name: {warning}. Standard als Ersatz."
                : "Vorschau: Pfeile; Enter: speichern; Escape: zurueck";
            PopupMenu.Overlay(frame, width, warning is null ? "Themes" : "Theme-Fehler / Auswahl", heading,
                Themes.All.Select(theme => $" {theme.Name}{(theme.Name == themePicker.SavedTheme ? "  [ausgewaehlt]" : "")}").ToArray(),
                themePicker.Cursor, themePicker.FirstRow, warning is null ? 62 : 76);
        }
        for (var y = 0; y < frame.Length; y++)
            frame[y] = TerminalStyle.GrayLines(frame[y]).Select(Themes.All[themeIndex].Apply).ToArray();
        screen.Present(frame, width);
        renderedRevision = currentRevision;
        renderedPauseVisible = pauseVisible;
        lastWidth = width;
        lastHeight = height;
    }

    private TerminalSpan[] Menu(int width)
    {
        (string Key, string Label, string Short)[] actions = themePicker.IsOpen
            ? [("↑↓", "Theme", "Wahl"), ("Enter", "Speichern", "OK"), ("Esc", "Abbrechen", "Abbr."), ("F10", "Ende", "Q")]
            : rotation.IsOpen
            ? [("0-9", "MB", "MB"), ("Enter", "Speichern", "OK"), ("Esc", "Abbrechen", "Abbr."), ("T", "Themes", "T"), ("F10", "Ende", "Q")]
            : sources.IsOpen || severity.IsOpen
            ? [("↑↓", sources.IsOpen ? "Quelle" : "Logstufe", "Wahl"), ("PgUp/Dn", "Seite", "S"), ("Enter", "Auswaehlen", "OK"), ("Esc", "Abbrechen", "Abbr."), ("T", "Themes", "T"), ("F10", "Ende", "Q")]
            : editing
            ? [("Enter", "Anwenden", "OK"), ("Esc", "Abbrechen", "Abbr."), ("F1", "Hilfe", "?"), ("F10", "Ende", "Ende")]
            : [("F1", help ? "Zurueck" : "Hilfe", "?"), (width < 88 ? "Spc" : "Space", paused ? "Weiter" : "Pause", "P"),
               ("F3", "Quelle", "Q"), ("F4", "Level", "S"), ("F5", "Logs", "Logs"), ("T", "Themes", "T"), ("F7", "Suche", "/"), ("F8", "Leeren", "C"), ("F10", "Ende", "Q")];
        var labels = actions.Select(action => action.Label).ToArray();
        int Required() => actions.Select((action, i) => action.Key.Length + 1 + labels[i].Length).Sum();
        foreach (var i in Enumerable.Range(0, actions.Length).OrderByDescending(i => labels[i].Length))
            if (Required() > width && actions[i].Short.Length < labels[i].Length) labels[i] = actions[i].Short;
        var extra = Math.Max(0, width - Required());
        var used = 0;
        var spans = new List<TerminalSpan>();
        for (var i = 0; i < actions.Length; i++)
        {
            var cellWidth = Math.Min(width - used, actions[i].Key.Length + 1 + labels[i].Length + extra / actions.Length + (i < extra % actions.Length ? 1 : 0));
            used += cellWidth;
            var keyWidth = Math.Min(cellWidth, actions[i].Key.Length);
            spans.Add(new TerminalSpan(Fit(actions[i].Key, keyWidth), ConsoleColor.White, ConsoleColor.Black));
            var labelWidth = cellWidth - keyWidth;
            var label = labels[i];
            spans.Add(new TerminalSpan(Fit(" " + label, labelWidth), ConsoleColor.White, ConsoleColor.DarkBlue));
        }
        return spans.ToArray();
    }

    public static string Fit(string text, int width, int offset = 0)
    {
        var output = new StringBuilder();
        var used = 0;
        var skipped = 0;
        foreach (var rune in Syslog.Safe(text).EnumerateRunes())
        {
            var category = Rune.GetUnicodeCategory(rune);
            // Combining sequences and emoji presentation vary across terminals. Keep the
            // fixed-width view predictable while preserving ordinary Unicode such as umlauts.
            if (category is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark or UnicodeCategory.Format)
                continue;
            var wide = rune.Value is >= 0x1100 and <= 0x115f or >= 0x2329 and <= 0x232a or
                >= 0x2e80 and <= 0xa4cf or >= 0xac00 and <= 0xd7a3 or >= 0xf900 and <= 0xfaff or
                >= 0xfe10 and <= 0xfe6f or >= 0xff01 and <= 0xff60 or >= 0xffe0 and <= 0xffe6 or >= 0x1f000;
            var value = wide ? "?" : rune.ToString();
            if (skipped++ < offset) continue;
            if (used == width) break;
            output.Append(value);
            used++;
        }
        return output.Append(' ', Math.Max(0, width - used)).ToString();
    }
}

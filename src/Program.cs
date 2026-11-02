using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;

namespace KubLog;

internal static class Program
{
    private static string Help => $"""
        KubLog {AppVersion.Current} - Syslog im Terminal (C# / .NET 10)

        Start: KubLog [--host 0.0.0.0] [--port 514] [--log-dir <Pfad>] [--format csv|txt] [--plain] [-d]
        Ausgabeformat: CSV (Standard) oder TXT, fuer Protokolldateien und --plain.
        Export: exportPath in logs/kublog.settings.yaml; Standard ~ = Benutzerverzeichnis.
        --log-dir <Pfad> ueberschreibt exportPath und verwendet Einstellungen aus diesem Ordner.
        UDP-Port 514 ist Standard. --host :: aktiviert IPv6 und IPv4 (Dual Stack).
        Menueleiste: F1 Hilfe | Space Pause | F3 Quelle | F4 Level | F5 Logs | F7 Suche | F8 Leeren | F10 Ende
        F3: Absender-IP mit Hoch/Runter waehlen, Enter anwenden, Escape abbrechen.
        F4: Logstufen-Popup oeffnen; Enter uebernimmt, Escape verwirft die Auswahl.
        F5: Log-Rotation einstellen (Standard 100 MB); alte Dateien werden als GZIP archiviert.
        T: Theme-Popup oeffnen. Enter speichert die Auswahl auch fuer den naechsten Start.
        Alternativ: P Pause | / Filter | S Schweregrad | C Ansicht leeren | Q Beenden
        Pfeile: Zeile hoch/runter, Feldspalte links/rechts. Bild auf/ab: Eine Seite.
        Pos 1 / Ende: An den Anfang bzw. ans Ende der Nachrichtenliste springen.
        Enter bestaetigt die Suche, Escape bricht sie ab. Strg+C beendet sauber.
        -d: Nur in Dateien aufzeichnen, ohne TUI und ohne Ausgabe einzelner Datensaetze.
        Aufnahme, Paketzahl und Dateipfade werden angezeigt; Strg+C beendet die Aufnahme.
        --plain: Datensaetze ohne TUI, automatisch bei umgeleiteter Ein-/Ausgabe.
        Unter Linux kann Port 514 CAP_NET_BIND_SERVICE erfordern (siehe README).
        """;

    public static async Task<int> Main(string[] args)
    {
        if (args.Contains("--help") || args.Contains("-h")) { Console.WriteLine(Help); return 0; }
        var interactive = false;
        var cursorHidden = false;
        using var shutdown = new CancellationTokenSource();
        ConsoleCancelEventHandler cancelHandler = (_, e) => { e.Cancel = true; shutdown.Cancel(); };
        Console.CancelKeyPress += cancelHandler;
        using var term = !OperatingSystem.IsWindows()
            ? PosixSignalRegistration.Create(PosixSignal.SIGTERM, context => { context.Cancel = true; shutdown.Cancel(); })
            : null;
        try
        {
            var options = Options.Parse(args);
            var logSettings = LogSettings.Load(options.LogDirectory);
            var exportDirectory = options.LogDirectorySpecified ? Path.GetFullPath(options.LogDirectory) : logSettings.ExportDirectory;
            Directory.CreateDirectory(exportDirectory);
            options = options with { LogDirectory = exportDirectory };
            using var server = new SyslogServer(options.Host, options.Port);
            Console.OutputEncoding = new UTF8Encoding(false);
            interactive = !options.RecordOnly && !options.Plain && !Console.IsInputRedirected && !Console.IsOutputRedirected;
            var view = interactive ? new TerminalView(options, logSettings) : null;
            if (interactive)
            {
                Console.Clear();
                Console.CursorVisible = false;
                cursorHidden = true;
            }
            else
            {
                if (logSettings.InvalidThemeName is string invalidTheme)
                    Console.Error.WriteLine($"KubLog: Falscher Theme-Name '{Syslog.Safe(invalidTheme)}'. OneDark Pro wird verwendet.");
                Console.Error.WriteLine($"KubLog lauscht auf UDP {server.Endpoint}; Logs: {options.LogDirectory}; Format: {options.Format}");
                if (options.RecordOnly)
                    Console.Error.WriteLine($"Aufnahme laeuft. Speicherordner: {options.LogDirectory}; Dateipfade folgen beim Empfang. Beenden mit Strg+C.");
                else if (options.Format == LogFormat.Csv) Console.WriteLine(LogOutput.CsvHeader);
            }
            long receivedPackets = 0;
            void ShowPacketCount()
            {
                var status = $"Aufnahme laeuft. Empfangene Pakete: {receivedPackets}";
                if (Console.IsErrorRedirected) Console.Error.WriteLine(status);
                else Console.Error.Write($"\r{status}");
            }
            if (options.RecordOnly) ShowPacketCount();
            var receive = server.RunAsync(options.LogDirectory,
                options.RecordOnly ? _ => { receivedPackets++; ShowPacketCount(); } : interactive ? view!.Add : entry => Console.WriteLine(Console.IsOutputRedirected
                    ? LogOutput.Record(entry, options.Format) : Syslog.Safe(LogOutput.Record(entry, options.Format))),
                shutdown.Token, options.Format, logSettings,
                options.RecordOnly ? path => {
                    if (!Console.IsErrorRedirected) Console.Error.WriteLine();
                    Console.Error.WriteLine($"Aufnahme laeuft. Logdatei: {path}");
                } : null);
            try
            {
                if (interactive)
                {
                    while (!shutdown.IsCancellationRequested && !receive.IsCompleted)
                    {
                        while (Console.KeyAvailable)
                            if (!view!.Handle(Console.ReadKey(true))) { shutdown.Cancel(); break; }
                        view!.Render();
                        await Task.Delay(100, shutdown.Token);
                    }
                }
                else await receive;
            }
            catch (OperationCanceledException) when (shutdown.IsCancellationRequested) { }
            finally
            {
                shutdown.Cancel();
                try { await receive; }
                finally { if (options.RecordOnly && !Console.IsErrorRedirected) Console.Error.WriteLine(); }
            }
            return 0;
        }
        catch (SocketException error) when (error.SocketErrorCode == SocketError.AccessDenied)
        {
            Console.Error.WriteLine("KubLog: UDP-Port nicht erlaubt. Fuer Port 514 unter Linux CAP_NET_BIND_SERVICE setzen (README).");
            return 1;
        }
        catch (Exception error) when (error is ArgumentException or IOException or SocketException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"KubLog: {error.Message}");
            return 1;
        }
        finally
        {
            Console.CancelKeyPress -= cancelHandler;
            if (interactive)
            {
                Console.ResetColor();
                if (cursorHidden) Console.CursorVisible = true;
                Console.WriteLine();
            }
        }
    }
}

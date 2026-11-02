# KubLog

Syslog-Empfänger in **C# / .NET 10** mit farbiger Terminalansicht für **Windows und Linux**. Standardmäßig hört KubLog auf **UDP-Port 514** an allen IPv4-Adressen (`0.0.0.0:514`). YAML-Einstellungen werden mit YamlDotNet verarbeitet; die veröffentlichten Builds enthalten diese Abhängigkeit bereits.

## Starten

Mit installiertem .NET-10-SDK:

```sh
dotnet run --project KubLog.csproj
```

Alternativ die selbstständig lauffähige Anwendung aus den GitHub-Actions-Artefakten `KubLog-win-x64` oder `KubLog-linux-x64` herunterladen und entpacken. Dafür ist keine separate .NET-Installation nötig.

Windows:

```powershell
.\KubLog.exe
```

Linux:

```sh
chmod +x ./KubLog
# Falls der Benutzer keine niedrigen Ports binden darf (einmalig pro neuer Binärdatei):
sudo setcap 'cap_net_bind_service=+ep' ./KubLog
./KubLog
```

Die Capability erlaubt ausschließlich das Binden niedriger Ports. Sie gilt für diese Binärdatei und muss nach Austausch/Download erneut gesetzt werden. Ein eventuell bereits laufender Syslog-Dienst wie rsyslog darf nicht dieselbe Adresse auf UDP 514 belegen. Syslog-Sender auf die IP-Adresse dieses Rechners und **UDP-Port 514** konfigurieren; eingehenden UDP-Verkehr in der Firewall gezielt erlauben. KubLog ändert keine Firewall- oder Systemberechtigungen selbstständig.

## Linux-Pakete (DEB / RPM)

Im GitHub-Release stehen zusätzlich selbstständig lauffähige x64-Pakete bereit:

```sh
# Debian / Ubuntu:
sudo apt install ./kublog_1.0.17-1_amd64.deb
# Fedora / RHEL-kompatible Systeme mit passenden Laufzeitbibliotheken:
sudo dnf install ./kublog-1.0.17-1.x86_64.rpm
kublog
# Aufnahme ohne TUI:
kublog -d
```

Die Pakete installieren die Anwendung als `/usr/bin/kublog`, die Anleitung unter `/usr/share/doc/kublog` und das Icon unter `/usr/share/pixmaps`. Die .NET-Laufzeit ist enthalten; native Systembibliotheken werden als Paketabhängigkeiten installiert. Es wird kein Dienst eingerichtet oder automatisch gestartet. Einstellungen und Logdateien bleiben wie bisher benutzerbezogen. Falls UDP 514 erhöhte Rechte erfordert: `sudo setcap 'cap_net_bind_service=+ep' /usr/bin/kublog` (nach einem Upgrade erneut setzen).

Entfernen: `sudo apt remove kublog` beziehungsweise `sudo dnf remove kublog`. Persönliche Einstellungen und Logs bleiben erhalten. Prüfsummen: `SHA256SUMS-linux-packages.txt` im Release. Die Pakete sind nicht signiert.

Paketbau auf Linux mit .NET-10-SDK, `dpkg-deb` und `rpmbuild`: `bash packaging/build-linux.sh`. Der manuell startbare GitHub-Actions-Workflow **Linux packages** baut einen bestehenden Release-Tag, prüft DEB-Installation unter Ubuntu und RPM-Installation in Fedora einschließlich Start und Deinstallation und lädt erfolgreiche Pakete in das zugehörige Release. Die Anwendungsversion wird dabei nicht erhöht.

## Optionen

```sh
./KubLog --host 127.0.0.1 --plain
./KubLog --host :: --log-dir /var/log/kublog
./KubLog --format csv
./KubLog --format txt
./KubLog --port 5514
./KubLog --help
```

Bei Ausführung über das SDK Optionen hinter `--` übergeben, beispielsweise `dotnet run --project KubLog.csproj -- --port 5514`. Port 5514 ist eine ausdrücklich wählbare Alternative; Standard bleibt 514. `--host ::` aktiviert IPv6 mit IPv4-Dual-Stack. Das Protokollverzeichnis muss für den Benutzer beschreibbar sein und wird bei Bedarf erstellt; Ohne eigene Vorgabe wird im Benutzerverzeichnis gespeichert (`exportPath: "~"`); die Konfiguration liegt standardmäßig unter `logs` im Arbeitsverzeichnis.

## Bedienung

Die dunkelblaue Funktionstastenleiste steht wie bei Midnight Commander fest in der **untersten Terminalzeile**. Die Kopfzeile zeigt links Name und Version, mittig LIVE/PAUSE sowie rechts die aktuelle Quelle vor dem rechtsbündigen Paketzähler. Interface-Linien sind grau, Spaltenüberschriften weiß. Die Leiste passt sich der Fensterbreite an; beim Suchen zeigt sie die verfügbaren Eingabeaktionen.

- `F1`: Hilfe mit allen Tasten und Startoptionen ein-/ausblenden.
- `Leertaste` (Space) oder `P`: Anzeige pausieren/fortsetzen; Empfang und Protokollierung laufen weiter.
- `F3`: Quellenauswahl als Popup über der Protokollansicht öffnen. IP-Adresse, Hostname und Nachrichtenanzahl bleiben enthalten. Mit Hoch/Runter oder Bild auf/Bild ab einen Absender wählen, mit Enter anwenden, mit Escape abbrechen. „Alle Quellen“ zeigt wieder alle Absender an.
- `F7` oder `/`: Suchfeld zwischen Kopfzeile und Tabellenüberschriften öffnen. Graue horizontale Linien begrenzen es oben und unten. Enter wendet den Filter an, Escape verwirft die Eingabe. Bei aktivem Filter bleibt das Suchfeld sichtbar; eine leere bestätigte Suche entfernt den Filter und blendet das Feld aus.
- `F4` oder `S`: Popup zur Auswahl der Logstufe öffnen. Hoch/Runter wählt, Enter übernimmt, Escape verwirft die Änderung. Angezeigt werden die gewählte Stufe und dringendere Meldungen; unbekannte Schweregrade bleiben sichtbar.
- `F5`: Log-Rotation einstellen. Neue Grenze in MB eingeben, mit Enter speichern oder mit Escape abbrechen. Standard: **100 MB**; erlaubt: 1 bis 100000 MB.
- `T`: Theme-Popup öffnen. Hoch/Runter wählt, Enter übernimmt und speichert das Theme für den nächsten Start. Escape oder T bricht ab. Standard ist OneDark Pro mit schwarzem Terminalhintergrund; das bisherige Farbschema bleibt als `default v1` verfügbar. Gespeichertes `Standard` verwendet ebenfalls OneDark Pro; während der Suche schreibt T ins Suchfeld. Details und Originalpaletten stehen in [docs/Themes.md](docs/Themes.md).
- Im Theme-Popup wird beim Bewegen des Cursors das **gesamte Fenster als Livevorschau** eingefärbt. Erst Enter speichert; Escape stellt die bisherige Auswahl wieder her. Bei einem unbekannten Theme-Namen in der YAML-Datei startet KubLog mit OneDark Pro und öffnet automatisch das Theme-Popup mit Fehlermeldung und den gültigen Optionen. Andere Einstellungen bleiben erhalten. Im Modus `--plain` wird die Fehlermeldung auf stderr ausgegeben und OneDark Pro verwendet.
- `F8` oder `C`: Anzeigepuffer leeren; Dateien bleiben erhalten.
- `F10`, `Q` oder Strg+C: Empfang beenden und laufenden Schreibvorgang abschließen.
- `Links` / `Rechts`: Bei strukturierten Nachrichten zur vorherigen/nächsten Feldspalte wechseln; die aktive Spaltenüberschrift wird hervorgehoben und bei Bedarf ins Bild geschoben. Bei reinem Freitext horizontal um ein Zeichen verschieben.
- `Hoch` / `Runter`: Aktuelle Zeile um eine Zeile verschieben; am Fensterrand scrollt die Ansicht mit. Die aktuelle Zeile wird invertiert angezeigt.
- `Bild auf` / `Bild ab`: Eine ganze Seite zurück/vor. Beim Blättern bleibt die Auswahl auch bei neuen Nachrichten erhalten. Sobald die letzte Zeile wieder erreicht wird, folgt die Ansicht neuen Nachrichten automatisch.
- `Pos 1` / `Ende`: Zur ersten bzw. letzten Nachricht der aktuellen gefilterten Liste springen. `Ende` aktiviert wieder das automatische Folgen neuer Nachrichten.

Bei pausierter Ansicht blinkt **PAUSE** mittig in der Kopfzeile langsam rot (eine Sekunde sichtbar, eine Sekunde ausgeblendet). Empfang und Protokollierung laufen weiter. Die Anzeige blinkt auch ohne neue Nachrichten; beim Fortsetzen erscheint wieder LIVE.

Mit `./KubLog -d` (Windows: `.\KubLog.exe -d`) läuft die Aufnahme ohne TUI bis zum Beenden mit Strg+C; unter Linux auch mit SIGTERM. Die Konsole zeigt den Aufnahmestatus, die laufende Anzahl empfangener Pakete (ab 0) und den Speicherordner sowie beim Öffnen jeder Logdatei deren vollständigen Pfad. Die Dateien entstehen beim ersten Empfang je Absender und UTC-Tag. Einzelne Nachrichten werden nicht auf der Konsole ausgegeben. `-d` hat Vorrang vor `--plain` und funktioniert auch bei umgeleiteter Ein-/Ausgabe. Alle Empfangs-, Format- und Rotationseinstellungen gelten weiterhin; Standard bleibt UDP 514. Beispiel: `./KubLog -d --log-dir ./logs --format txt`.

Die Ansicht enthält die letzten 2000 Nachrichten. Filter gelten nur für die Anzeige. Breite Zeichen (etwa CJK und Emoji) werden in der festen Terminalansicht durch `?` ersetzt; Originaltexte bleiben im Protokoll erhalten. `--plain` gibt Datensätze im gewählten CSV- oder TXT-Format aus, ebenso bei umgeleiteter Ein-/Ausgabe. Statusmeldungen gehen nach stderr. Bei direkter Terminalausgabe werden Steuerzeichen bereinigt; umgeleitete CSV-Ausgabe erhält den Originaltext. Unter Linux beendet auch SIGTERM den Empfänger sauber.

## Protokolle

Der Exportpfad wird in `logs/kublog.settings.yaml` eingestellt. Standard ist das Benutzerverzeichnis des angemeldeten Benutzers:

```yaml
# ~ wird plattformgerecht aufgeloest: Windows C:\Users\Name, Linux /home/name.
exportPath: "~"
```

Eigene Pfade sind ebenfalls möglich. Windows: `exportPath: 'D:\Syslog'`; Linux: `exportPath: '/var/log/kublog'`. `~/Syslog` verwendet unter beiden Systemen einen Unterordner des Benutzerverzeichnisses. Relative Pfade beziehen sich auf den Ordner der YAML-Datei. Fehlende Zielordner werden angelegt; der Benutzer benötigt Schreibrechte. Änderungen gelten ab dem nächsten Start.

Die Einstellungsdatei bleibt unabhängig vom Exportziel standardmäßig in `logs` im Arbeitsverzeichnis. Falls `--log-dir <Pfad>` angegeben wird, hat dieser Pfad Vorrang vor `exportPath`; zur Kompatibilität werden dann auch die Einstellungen aus diesem Ordner geladen.

Die Quellenauswahl unterscheidet Absender anhand ihrer **IP-Adresse** (IPv4/IPv6). Zusätzlich zeigt sie den zuletzt empfangenen Syslog-Hostnamen und die Zahl der seit Programmstart empfangenen Nachrichten je Quelle an. Neue Absender erscheinen automatisch. Die gewählte Quelle steht oben in der Statuszeile; Text- und Schweregradfilter gelten zusätzlich. Auch die dynamischen Feldspalten richten sich nach dieser Quelle. Empfang und CSV-/TXT-Protokollierung laufen immer für **alle** Quellen weiter. Die Auswahl filtert ausschließlich den gemeinsamen Anzeigepuffer mit den letzten 2000 Nachrichten; bereits aus dem Puffer verdrängte Nachrichten bleiben in den Dateien erhalten.

Nachrichten wie `log_id="123" action="allow" srcip="192.0.2.10"` werden in der TUI automatisch als Tabelle dargestellt: `Zeit`, `Quelle`, `Level`, die erkannten Feldnamen und `Nachricht`. Auch leere Werte wie `log_id=""`, Werte mit Leerzeichen und unquotierte Werte wie `count=42` werden erkannt. Unterschiedliche Nachrichten dürfen unterschiedliche Felder haben; fehlende Werte bleiben leer. Bis zu 64 Feldspalten aus dem aktuellen Anzeigepuffer werden zusammengeführt. Die Spaltenüberschrift bleibt beim vertikalen Blättern oben stehen. Die vollständige Nachricht bleibt in der letzten Spalte und in den CSV-/TXT-Dateien erhalten.

Jede **Absender-IP erhält eine eigene Datei pro UTC-Tag**. Standard ist CSV, beispielsweise `<Exportpfad>/kublog-192.0.2.10-2026-11-02.csv`. Mit `--format txt` entsteht stattdessen `<Exportpfad>/kublog-192.0.2.10-2026-11-02.txt`. In IPv6-Adressen werden Doppelpunkte für plattformverträgliche Dateinamen durch Unterstriche ersetzt, etwa `kublog-2001_db8__1-2026-11-02.csv`. Die Zuordnung verwendet die tatsächliche Absender-IP und bleibt auch bei wechselnden oder identischen Hostnamen eindeutig.

Vorhandene Dateien werden fortgeschrieben; jede CSV-Datei erhält genau eine Kopfzeile. Beim Tageswechsel wird pro Quelle eine neue Datei begonnen. Auch nicht ausgewählte Quellen werden in ihre eigenen Dateien geschrieben. Bereits vorhandene gemeinsame CSV-/TXT-Dateien und ältere JSONL-Protokolle bleiben erhalten. Es werden höchstens 64 Dateien gleichzeitig offen gehalten; weitere Quellen werden weiterhin protokolliert, ihre Dateien werden bei Bedarf erneut geöffnet. Die umgeleitete Standardausgabe (`--plain > ...`) bleibt ein gemeinsamer Stream mit einer Quellenspalte.

CSV verwendet UTF-8 ohne BOM, Kommas als Trennzeichen und genau eine Kopfzeile pro Datei. Spalten: `receivedAt,source,facility,severity,hostname,app,timestamp,procid,msgid,message,raw`. Empfangszeiten sind ISO-8601-Werte in UTC; Facility und Schweregrad sind numerisch (unbekannte Werte leer). Alle Datenfelder sind in Anführungszeichen eingeschlossen; enthaltene Anführungszeichen werden verdoppelt. Kommas und mehrzeilige Originalnachrichten bleiben dadurch verlustfrei erhalten. Für Tabellenprogramme beim Import UTF-8 und Komma auswählen.

TXT enthält pro Nachricht genau eine Zeile mit durch Tabs getrennten `Feld=Wert`-Angaben für dieselben Felder. Zeilenumbrüche, Tabs und Backslashes innerhalb von Werten werden als `\r`, `\n`, `\t` und `\\` geschrieben; weitere Steuerzeichen als `\uXXXX`. So bleiben die Dateien lesbar und enthalten keine ausführbaren Terminal-Steuersequenzen.

Jede Nachricht wird vor der Liveanzeige geschrieben. CSV bewahrt im Feld `raw` die unveränderte UTF-8-dekodierte Nachricht; TXT speichert dieselbe Nachricht mit den beschriebenen Escape-Sequenzen.

```sh
./KubLog --format csv --plain > syslog.csv
./KubLog --format txt --plain > syslog.txt
```

Unterstützt UDP-Syslog, RFC-3164-Header und RFC-5424-Version 1. Strukturierte RFC-5424-Daten bleiben zusammen mit dem Nachrichtentext erhalten. Noch kein TCP/TLS und keine automatische Löschung alter Protokolle. UDP garantiert keine Zustellung. Empfang und Dateiausgabe erfolgen nacheinander ohne unbegrenzte Anwendungswarteschlange; bei hoher Last kann der Socketpuffer überlaufen.

## Größenrotation und Komprimierung

Die Einstellungsdatei enthält automatisch gepflegte Kommentare zu jeder Funktion. Für Themes werden sämtliche zulässigen Namen aufgelistet; für numerische Einstellungen stehen Einheit, Wertebereich und Wirkung dabei. Vorhandene gültige YAML-Dateien erhalten diese Beschreibung beim nächsten Start, ohne ihre Werte oder eigene Kommentare zu verändern.

Die Einstellungen stehen im YAML-Format in `kublog.settings.yaml` im Konfigurationsverzeichnis (standardmäßig `logs`), zum Beispiel:

```yaml
exportPath: "~"
maxLogMegabytes: 100
theme: Dracula
```

Eine vorhandene `kublog.settings.json` wird beim ersten Start ohne YAML-Datei automatisch übernommen. Die ursprüngliche JSON-Datei bleibt als Sicherung erhalten; danach wird ausschließlich YAML geschrieben und beim Start bevorzugt geladen. Theme-Auswahl und Loggrößenänderungen bewahren jeweils den anderen Wert. YAML kann auch manuell bearbeitet werden, solange KubLog beendet ist.

Jede Quelldatei wird standardmäßig bei **100 MB** rotiert (1 MB = 1000000 Byte). Nachrichten bleiben vollständig: Würde die nächste Nachricht die Grenze überschreiten, wird vorher rotiert. Bei Erreichen der Grenze wird spätestens nach der aktuellen Nachricht archiviert und sofort eine neue aktive Datei angelegt. Ein einzelner übergroßer Datensatz wird nicht geteilt.

Archive sind GZIP-Dateien mit fortlaufender Nummer, beispielsweise `kublog-192.0.2.10-2026-11-02-000001.csv.gz` oder `.txt.gz`. Die aktive Datei behält ihren bisherigen Namen. Auch über Neustarts werden bestehende Archive nicht überschrieben. CSV-Dateien und CSV-Archive enthalten jeweils ihre eigene Kopfzeile. Die ursprüngliche Datei wird erst entfernt, nachdem die Komprimierung vollständig abgeschlossen und das Archiv übernommen wurde. Bei Schreib- oder Komprimierungsfehlern meldet KubLog den Fehler und beendet den Empfänger.

Mit **F5 → Logs** lässt sich die Grenze während des Betriebs ändern. Sie gilt für alle Quellen und wird unter `logs/kublog.settings.yaml` (bei `--log-dir` im dort angegebenen Ordner) gespeichert und beim nächsten Start geladen. Eine niedrigere Grenze wird je Quelle beim nächsten Schreibvorgang berücksichtigt. Empfang und Protokollierung sind von der ausgewählten Ansichtsquelle unabhängig.

## Testnachricht

Linux mit `logger`:

```sh
logger --udp --server 127.0.0.1 --port 514 'Hallo KubLog'
```

PowerShell:

```powershell
$udp = [System.Net.Sockets.UdpClient]::new()
$bytes = [Text.Encoding]::UTF8.GetBytes('<14>Nov  2 12:00:00 testhost demo: Hallo KubLog')
$udp.Send($bytes, $bytes.Length, '127.0.0.1', 514)
$udp.Dispose()
```

## Anwendungssymbol

Das KubLog-Symbol liegt als PNG in `assets/kublog.png` und als mehrstufiges Windows-Icon (16–256 Pixel) in `assets/kublog.ico`. `ApplicationIcon` in `KubLog.csproj` bettet das Icon beim Build in die Windows-EXE ein. Nach Änderungen am PNG lässt sich die ICO-Datei unter Windows mit `./assets/Build-Icon.ps1` neu erstellen.

## Entwicklung und Builds

Die oberste Terminalzeile und die Kommandozeilenhilfe zeigen die aktuelle Version als `KubLog v.<Major>.<Minor>.<Patch>`. Die Version wird ausschließlich in `KubLog.csproj` gepflegt. Nachfolgende Änderungen erhöhen die letzte Stelle einmal pro Änderung: `v.1.0.0`, `v.1.0.1`, …, `v.1.0.100`, danach `v.1.1.0`. Das Hilfsskript `./Bump-Version.ps1` führt den nächsten Schritt aus (`-WhatIf` zeigt ihn nur an). Builds und CI-Läufe erhöhen die Version nicht selbstständig.

In der Tabellenansicht sind die Spalten durch zusammenhängende senkrechte Linien getrennt. Die Linien laufen auch durch leere Tabellenzeilen; eine waagerechte Linie trennt die Überschriften von den Daten.

```sh
dotnet build KubLog.csproj -c Release
dotnet run --project test/KubLog.Tests.csproj -c Release
# Selbstständig lauffähige Ein-Datei-Builds:
dotnet publish KubLog.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist/win-x64
dotnet publish KubLog.csproj -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist/linux-x64
```

Der eigenständige C#-Testläufer benötigt kein Testframework-Paket und liefert bei Fehlern einen Exitcode ungleich null. Er prüft Argumente, Parser, Steuerzeichen, Tageswechsel, echten UDP-Empfang, CSV-Quoting einschließlich mehrzeiliger Nachrichten, TXT-Escaping, Persistierung und Abbruch. GitHub Actions baut und testet auf Windows und Linux, prüft die veröffentlichten Anwendungen in beiden Ausgabeformaten mit echtem Empfang auf dem Standardport 514 und stellt sie als Download-Artefakte bereit.

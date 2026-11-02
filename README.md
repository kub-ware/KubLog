# KubLog

Syslog-Empfänger mit farbiger Liveansicht im Terminal. Benötigt Node.js ab Version 22, keine zusätzlichen Pakete.

## Starten

```powershell
node src/cli.js
```

Standard: UDP auf `0.0.0.0:5514`. Syslog-Sender auf die IP-Adresse dieses Rechners und UDP-Port 5514 konfigurieren. Eingehenden UDP-Verkehr in der Firewall gezielt erlauben.

```powershell
node src/cli.js --port 514 --log-dir D:\Syslog
node src/cli.js --host 127.0.0.1 --port 5514 --plain
node src/cli.js --host :: --port 5514
node src/cli.js --help
```

Port 514 kann unter Linux erhöhte Berechtigungen benötigen. `--host ::` verwendet IPv6; IPv4-Unterstützung dieses Sockets hängt vom Betriebssystem ab.

## Bedienung

- `P`: Anzeige pausieren/fortsetzen; Empfang und Protokollierung laufen weiter.
- `/`: Textfilter eingeben, Enter anwenden, Escape abbrechen.
- `S`: maximal angezeigten numerischen Schweregrad wechseln; unbekannte Schweregrade bleiben sichtbar.
- `C`: Anzeigepuffer leeren; Dateien bleiben erhalten.
- `Q` oder Strg+C: Empfang beenden und ausstehende Schreibvorgänge abschließen.

Die Ansicht enthält die letzten 2000 Nachrichten. Filter gelten nur für die Anzeige. Bei umgeleiteter Ausgabe oder mit `--plain` werden einfache Textzeilen ausgegeben.

## Protokolle und Protokollumfang

Alle empfangenen Datagramme werden vor der Anzeige als JSONL in `logs/kublog-JJJJ-MM-TT.jsonl` gespeichert (UTC-Tageswechsel). Enthalten sind Empfangszeit, Absender-IP, Facility, Schweregrad, erkannte Header sowie die unveränderte UTF-8-dekodierte Nachricht. Ungültige Header werden als Rohtext gespeichert. Terminal-Steuerzeichen werden nur für die Anzeige entfernt.

Unterstützt UDP-Syslog, RFC-3164-Header und RFC-5424-Version 1. Strukturierte RFC-5424-Daten bleiben zusammen mit dem Nachrichtentext erhalten. Noch kein TCP/TLS, keine automatische Löschung alter Protokolle. UDP bietet keine Zustellgarantie; bei hoher Last kann die Schreibwarteschlange wachsen. Für lokale Netze und überschaubare Datenmengen vorgesehen.

## Testnachricht (PowerShell)

```powershell
$udp = [System.Net.Sockets.UdpClient]::new()
$bytes = [Text.Encoding]::UTF8.GetBytes('<14>Nov  2 12:00:00 testhost demo: Hallo KubLog')
$udp.Send($bytes, $bytes.Length, '127.0.0.1', 5514)
$udp.Dispose()
```

## Entwicklung

```powershell
npm test
```

Tests prüfen Parser, Terminal-Steuerzeichen und echten UDP-Empfang einschließlich JSONL-Datei. GitHub Actions führt sie auf Windows und Linux aus.

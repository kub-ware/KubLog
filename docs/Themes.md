# Themes

Beim Bewegen des Cursors wird das gesamte Fenster einschließlich Kopfzeile, Tabelle, Menü und Popups sofort als Vorschau eingefärbt. Enter speichert diese Auswahl; Escape oder T stellt das zuvor gewählte Farbschema wieder her.

Ist der Theme-Name in der YAML-Datei falsch, wird vorläufig OneDark Pro verwendet. Die Anwendung bleibt lauffähig und öffnet die Theme-Auswahl automatisch als Fehlerdialog: Der falsche Name wird angezeigt, alle gültigen Optionen stehen direkt zur Auswahl. Enter korrigiert und speichert die Einstellung. Andere Werte wie die Loggrößengrenze werden beibehalten. Wird die Auswahl abgebrochen, gilt OneDark Pro für diesen Lauf; die YAML-Datei wird erst durch eine bestätigte Einstellung korrigiert. Im nicht interaktiven Modus steht die Fehlermeldung auf stderr.

`T` öffnet das Theme-Popup mit diesen Optionen:

1. OneDark Pro (neuer Standard, schwarzer Terminalhintergrund)
2. Catppuccin Mocha
3. Dracula
4. Rosé Pine
5. Everforest (Dark / Medium)
6. Tokyo Night (Night)
7. Gruvbox (Dark / Medium)
8. default v1 (das bisherige KubLog-Farbschema)

Hoch/Runter, Bild auf/ab und Pos 1/Ende bewegen die Auswahl. Enter übernimmt das Theme und speichert es in `kublog.settings.yaml` im Konfigurationsverzeichnis (standardmäßig `logs`). Beim nächsten Start wird es automatisch geladen. Escape oder T schließt das Popup ohne Änderung. Der aktuelle Name ist im Theme-Popup markiert. Ohne gespeicherte Auswahl ist OneDark Pro aktiv. Der bisherige Einstellungswert `Standard` wird als OneDark Pro geladen; explizit gespeicherte andere Themes bleiben erhalten. Während einer Suche wird T als Suchtext eingegeben. Auch aus anderen Popups kann T die Theme-Auswahl öffnen; nach dem Schließen bleibt die vorherige Auswahl erhalten.

Die zusätzlichen Themes sind KubLog-Anpassungen der folgenden Originalpaletten. Hintergrund, Text, Linien, Logstufen, Auswahl, Menü und Popups werden gemeinsam eingefärbt. Die rote Pause-Anzeige verwendet den Rotton des jeweiligen Themes. `default v1` behält die bisherigen Terminalfarben. OneDark Pro verwendet Schwarz (#000000) als Terminalhintergrund; Auswahl und Popup-Flächen bleiben zur Orientierung dunkel abgesetzt.

| Theme | Originalpalette |
| --- | --- |
| OneDark Pro | [Originalpalette](https://github.com/Binaryify/OneDark-Pro/blob/master/themes/OneDark-Pro.json), angepasst mit schwarzem Hintergrund |
| Catppuccin Mocha | [Catppuccin-Palette](https://github.com/catppuccin/palette/blob/main/palette.json) |
| Dracula | [Dracula OSS-Palette](https://github.com/dracula/dracula-theme#color-palette-oss) |
| Rosé Pine | [Rosé-Pine-Palette](https://github.com/rose-pine/palette/blob/main/palette.json) |
| Everforest | [Everforest-Palette](https://github.com/sainnhe/everforest/blob/master/autoload/everforest.vim) |
| Tokyo Night | [Night](https://github.com/folke/tokyonight.nvim/blob/main/lua/tokyonight/colors/night.lua) und [gemeinsame Palette](https://github.com/folke/tokyonight.nvim/blob/main/lua/tokyonight/colors/storm.lua) |
| Gruvbox | [Gruvbox-Palette](https://github.com/morhetz/gruvbox/blob/master/colors/gruvbox.vim) |

Originalnamen und Paletten gehören zu ihren jeweiligen Projekten; KubLog ist eine unabhängige Anpassung.

Die RGB-Farben werden mit ANSI-True-Color-Sequenzen unter Windows und Linux ausgegeben. Für Windows wird die VT-Ausgabe im aktiven Terminal aktiviert. Wenn die VT-Ausgabe nicht verfügbar ist, verwendet KubLog die nächstliegenden 16 Terminalfarben. Es werden keine globalen Terminalpaletten oder Benutzereinstellungen verändert.

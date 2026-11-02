# Themes

`T` öffnet das Theme-Popup mit diesen Optionen:

1. Standard (das bisherige KubLog-Farbschema)
2. Catppuccin Mocha
3. Dracula
4. Rosé Pine
5. Everforest (Dark / Medium)
6. Tokyo Night (Night)
7. Gruvbox (Dark / Medium)

Hoch/Runter, Bild auf/ab und Pos 1/Ende bewegen die Auswahl. Enter übernimmt das Theme und speichert es in `kublog.settings.yaml` im Protokollverzeichnis. Beim nächsten Start wird es automatisch geladen. Escape oder T schließt das Popup ohne Änderung. Der aktuelle Name steht in der Statuszeile. Ohne gespeicherte Auswahl ist Standard aktiv. Während einer Suche wird T als Suchtext eingegeben. Auch aus anderen Popups kann T die Theme-Auswahl öffnen; nach dem Schließen bleibt die vorherige Auswahl erhalten.

Die zusätzlichen Themes sind KubLog-Anpassungen der folgenden Originalpaletten. Hintergrund, Text, Linien, Logstufen, Auswahl, Menü und Popups werden gemeinsam eingefärbt. Die rote Pause-Anzeige verwendet den Rotton des jeweiligen Themes. Das Standard-Theme bleibt bei den bisherigen Terminalfarben.

| Theme | Originalpalette |
| --- | --- |
| Catppuccin Mocha | [Catppuccin-Palette](https://github.com/catppuccin/palette/blob/main/palette.json) |
| Dracula | [Dracula OSS-Palette](https://github.com/dracula/dracula-theme#color-palette-oss) |
| Rosé Pine | [Rosé-Pine-Palette](https://github.com/rose-pine/palette/blob/main/palette.json) |
| Everforest | [Everforest-Palette](https://github.com/sainnhe/everforest/blob/master/autoload/everforest.vim) |
| Tokyo Night | [Night](https://github.com/folke/tokyonight.nvim/blob/main/lua/tokyonight/colors/night.lua) und [gemeinsame Palette](https://github.com/folke/tokyonight.nvim/blob/main/lua/tokyonight/colors/storm.lua) |
| Gruvbox | [Gruvbox-Palette](https://github.com/morhetz/gruvbox/blob/master/colors/gruvbox.vim) |

Originalnamen und Paletten gehören zu ihren jeweiligen Projekten; KubLog ist eine unabhängige Anpassung.

Die RGB-Farben werden mit ANSI-True-Color-Sequenzen unter Windows und Linux ausgegeben. Für Windows wird die VT-Ausgabe im aktiven Terminal aktiviert. Wenn die VT-Ausgabe nicht verfügbar ist, verwendet KubLog die nächstliegenden 16 Terminalfarben. Es werden keine globalen Terminalpaletten oder Benutzereinstellungen verändert.

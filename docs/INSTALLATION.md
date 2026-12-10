# Installation, Autostart und Deinstallation

## Installieren und aktualisieren

```
build.cmd
install.cmd
```

`build.cmd` baut `publish\LuefterPilot.exe`, `install.cmd` installiert sie. Das
Skript fragt einmal nach Administratorrechten und

1. beendet ein laufendes LüfterPilot sauber (die Lüfter gehen kurz an das BIOS zurück),
2. kopiert EXE und DLLs in den Installationsordner (außerhalb von Program Files werden
   vorher die Ordnerrechte eingeschränkt, siehe unten),
3. legt im Startmenü den Eintrag **LüfterPilot** an,
4. richtet den Autostart ein und entfernt alte Autostart-Einträge,
5. startet LüfterPilot im Infobereich.

**Installationsordner:** Ist schon ein Autostart eingerichtet, wird an derselben Stelle
aktualisiert. Sonst `%ProgramFiles%\LuefterPilot`. Ein anderer Ordner:

```
install.cmd -Ziel C:\tools\LuefterPilot
```

Weitere Schalter: `-OhneAutostart`, `-NichtStarten`.

**Ordnerrechte:** Die Autostart-Aufgabe startet LüfterPilot mit Administratorrechten,
ohne nachzufragen. Könnte ein normales Programm die EXE oder eine DLL im
Installationsordner austauschen, bekäme es so Administratorrechte. Ordner direkt unter
`C:\` (z. B. `C:\tools`) sind standardmäßig für alle angemeldeten Benutzer beschreibbar.
Liegt der Installationsordner nicht unter Program Files, setzt `install.cmd` deshalb
dessen Rechte: Besitzer und Vollzugriff Administratoren und SYSTEM, Benutzer nur Lesen
und Ausführen. Prüfen mit `icacls C:\tools\LuefterPilot`.

Die nativen WPF-DLLs liegen neben der EXE und nicht in ihr. Eingebettet würden sie bei
jedem Start nach `%TEMP%\.net` entpackt und von dort geladen, also aus einem Ordner,
den jedes Programm des Benutzers beschreiben kann. Ältere Versionen haben dort einen
Ordner `LuefterPilot` hinterlassen, der gelöscht werden kann.

Die Konfiguration liegt unabhängig davon in `%AppData%\LuefterPilot\config.json` und
wird weder beim Installieren noch beim Aktualisieren angefasst.

Ab Version 0.6 beendet `install.cmd` eine laufende Instanz selbst. Läuft noch eine
ältere Version, bittet das Skript darum, sie über das Tray-Menü mit **Beenden** zu
schließen.

## Autostart

Es gibt genau einen Autostart-Weg: die Aufgabe **LuefterPilot** in der
Aufgabenplanung (`taskschd.msc`, oberste Ebene). Sie

- startet beim Anmelden des eigenen Benutzers, 10 Sekunden verzögert, mit `--minimized`,
- läuft mit höchsten Rechten, deshalb gibt es keine UAC-Abfrage,
- hat kein Zeitlimit, startet auch im Akkubetrieb und läuft mit normaler Priorität.

Ein- und ausschalten geht im Reiter **Einstellungen** („Mit Windows starten“). Darunter
steht, welche EXE der Autostart startet. Zeigt er auf eine andere EXE als die gerade
laufende, steht das dort als Hinweis. Haken aus- und wieder einschalten stellt auf die
laufende EXE um.

Beim Einschalten werden doppelte Autostart-Wege entfernt: Run-Einträge in der
Registry (`HKCU`/`HKLM ...\CurrentVersion\Run`), die `LuefterPilot.exe` starten, und
LüfterPilot-Verknüpfungen im Autostart-Ordner.

Beim Programmstart bringt LüfterPilot eine Aufgabe aus Version 0.5 oder älter selbst auf
den neuen Stand. Diese war mit `schtasks /SC ONLOGON` angelegt und hatte die
Windows-Vorgaben: Abbruch nach 72 Stunden, kein Start im Akkubetrieb, niedrige
Priorität. Zeigt die Aufgabe auf eine EXE, die es nicht mehr gibt, wird sie auf die
laufende EXE umgestellt. Eine funktionierende Installation wird dabei nie auf eine
andere EXE umgebogen.

## Befehlszeile

Für Skripte, ohne Fenster und ohne Hardwarezugriff (Exitcode 0 = erledigt):

| Befehl | Wirkung |
| --- | --- |
| `LuefterPilot.exe --autostart-ein` | Autostart-Aufgabe für diese EXE anlegen bzw. ersetzen |
| `LuefterPilot.exe --autostart-aus` | Autostart-Aufgabe und alte Autostart-Einträge entfernen |
| `LuefterPilot.exe --beenden` | laufende Instanz sauber beenden (Exitcode 2, wenn sie nach 15 s noch läuft) |
| `LuefterPilot.exe --minimized` | normal starten, aber nur im Infobereich |

## Deinstallieren

```
uninstall.cmd
```

beendet LüfterPilot, entfernt Autostart und Startmenü-Eintrag und löscht die
installierte EXE. Den Ordner löscht es nur, wenn er danach leer ist. Die
Konfiguration bleibt erhalten, außer mit `uninstall.cmd -MitKonfiguration`. Liegt die
Installation woanders und ist kein Autostart eingerichtet: `uninstall.cmd -Ziel <Ordner>`.

Danach steuert wieder das BIOS alle Lüfter.

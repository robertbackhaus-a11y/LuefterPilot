# Sicherheit

LüfterPilot braucht Administratorrechte für den Zugriff auf Super-I/O und EC und
startet über die Aufgabenplanung beim Anmelden ohne UAC-Abfrage. Ein Fehler in der
Lüftersteuerung kann im schlimmsten Fall Hardware überhitzen. Daraus ergeben sich zwei
Ziele: Kein normales Programm soll über LüfterPilot an Administratorrechte kommen, und
keine Einstellung soll die Kühlung im Ernstfall verhindern können.

## Administratorrechte und Autostart

- **Installationsordner:** Die Aufgabe startet die EXE mit höchsten Rechten. Darf ein
  normales Programm die EXE oder eine DLL daneben austauschen, bekommt es so
  Administratorrechte. Unter `%ProgramFiles%` sind die Rechte schon richtig. Für jeden
  anderen Ordner (z. B. `C:\tools\LuefterPilot`) setzt `install.cmd` Besitzer und
  Vollzugriff auf Administratoren und SYSTEM, Benutzer dürfen nur lesen und ausführen.
  Prüfen: `icacls C:\tools\LuefterPilot`.
- **Keine Dateien aus `%TEMP%`:** Die nativen WPF-DLLs liegen neben der EXE statt in ihr
  (sonst würden sie bei jedem Start nach `%TEMP%\.net` entpackt und von dort geladen).
  Die Autostart-Aufgabe wird direkt über die COM-Schnittstelle der Aufgabenplanung
  angelegt, ohne Zwischendatei.
- **Beenden-Signal:** `LuefterPilot.exe --beenden` beendet eine laufende Instanz. Das
  Signal nutzt LüfterPilot nur, wenn es selbst angelegt wurde. Ein anderes Programm, das
  den Namen vorher belegt, kann LüfterPilot so nicht beenden.

## Konfiguration

`%AppData%\LuefterPilot\config.json` kann jedes Programm des Benutzers ändern. Beim Laden
werden deshalb alle Werte geprüft und begrenzt, fehlende Listen ergänzt. Die
Regelschleife begrenzt die sicherheitsrelevanten Zeiten zusätzlich selbst:
`SensorHoldSeconds` höchstens 60 s, `DelaySeconds` des Not-Aus höchstens 300 s.

## Schutz der Hardware

| Fall | Verhalten |
| --- | --- |
| Sensor einer Kurve fehlt länger als `SensorHoldSeconds` | Lüfter sofort auf 100 % (Failsafe) |
| Not-Aus-Regel erfüllt (z. B. Wasser ≥ 42 °C, Durchfluss ≤ 20 L/h) | alle gesteuerten Lüfter auf 100 % |
| CPU ≥ 98 °C, GPU-Kern ≥ 90 °C oder Wasser ≥ 50 °C für 5 s | **Notbremse**: alle gesteuerten Lüfter auf 100 %, nicht abschaltbar |
| 3 Fehler der Regelschleife hintereinander | Pause, das BIOS übernimmt |
| Regelschleife liefert länger als 10 s keinen Durchlauf | Warnung in Statuszeile und Infobereich |
| Beenden, Abmelden, Programmfehler | alle Lüfter zurück an das BIOS |
| Prozess hart beendet (Task-Manager) | letzter Wert bleibt, bis LüfterPilot neu startet (nicht abfangbar) |

Die Regelschleife läuft auf einem eigenen Thread. Ein hängendes Fenster hält sie nicht an.

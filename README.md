# LüfterPilot

Lüftersteuerung für Windows mit eigenen Lüfterkurven. Gedacht für Mainboards mit
Nuvoton/ITE Super-I/O (getestet mit ASUS ROG) und externe Radiatoren wie den MO-RA.
Sensoren und Lüfter werden über
[LibreHardwareMonitorLib](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor)
angesprochen.

> **Hinweis:** LüfterPilot schreibt direkt in die Lüfterregister des Mainboards.
> Die Nutzung erfolgt auf eigene Gefahr. Beobachte die ersten Läufe mit offenem Fenster.

![Übersicht mit Messwerten und Kurven](docs/screenshots/uebersicht.png)

## Funktionen

- **Übersicht**: Kacheln für Durchfluss, Wassertemperatur, Wasserqualität
  (Aquacomputer high flow NEXT), GPU-Temperatur und CPU-Kerntemperatur mit aktuellem
  Wert, Verlaufsdiagramm und Min/Ø/Max für 5 min bis 24 h. Der Sensor jeder Kachel ist
  wählbar. Der Verlauf liegt nur im Arbeitsspeicher und läuft auch im Infobereich weiter.
  Darunter alle Kurven mit Live-Punkt, Ausgangswert und den Lüftern, die sie steuern.
- **Lüfter**: alle steuerbaren Ausgänge (Mainboard-Header, GPU-Lüfter) mit Drehzahl,
  Ausgangswert und Status. Jeder Ausgang wird einzeln freigegeben, alles andere
  bleibt beim BIOS.
- **Kurventypen**
  - *Kurve*: frei ziehbare Stützpunkte (Doppelklick = Punkt hinzufügen,
    Rechtsklick = entfernen), der aktuelle Messwert wird live eingeblendet
  - *Linear* und *Fester Wert*
  - *Differenz*: Sensor A − Sensor B, z. B. Wasser minus Raumluft (ΔT-Regelung)
  - *Automatische Sensoren*: „alle RAM-Module“ oder „alle SSDs/M.2“ als Eingang,
    der heißeste zählt
  - *Mix*: Maximum, Mittelwert oder Minimum beliebig vieler Kurven (Quellen ohne
    Messwert werden übersprungen)
- **Test-Knopf** pro Lüfter: dreht den Ausgang 8 s auf 100 %, um herauszufinden,
  welcher Lüfter an welchem Kanal hängt.
- **Pro Lüfter**: „nach Kurve“ oder „fester Wert (%)“, Minimum/Maximum, Stopp mit
  Anlaufwert, getrennte Rampen für schneller/langsamer (kein Aufheulen bei kurzen
  Lastspitzen).
- **Hysterese** pro Kurve: steigende Temperatur wirkt sofort, fallende erst nach x °C.
- **Sicherheit**: fehlt ein Sensor, läuft der Lüfter sofort auf 100 %. Beim Beenden,
  bei „Pause“ und bei Programmfehlern gehen alle Ausgänge zurück an das BIOS.
- **Not-Aus**: Grenzwerte wie Wasser ≥ 42 °C oder Durchfluss ≤ 20 L/h. Dann laufen
  alle gesteuerten Lüfter sofort auf 100 % und die Kopfzeile wird rot.
- **Notbremse**: fest eingebaut und nicht abschaltbar. CPU ≥ 98 °C, GPU-Kern ≥ 90 °C
  oder Wasser ≥ 50 °C für 5 s → alle gesteuerten Lüfter auf 100 %, unabhängig von
  Kurven, manuellen Werten und Konfigurationsdatei.
- Infobereich (Tray), Autostart über eine Aufgabe in der Aufgabenplanung (ohne
  UAC-Abfrage), Installation per `install.cmd`, Konfiguration als JSON
  unter `%AppData%\LuefterPilot\config.json` (wird automatisch gespeichert).

## Screenshots

| Lüfter | Kurveneditor |
| --- | --- |
| ![Lüfter](docs/screenshots/luefter.png) | ![Kurven](docs/screenshots/kurven.png) |

| Sensoren | Einstellungen und Not-Aus |
| --- | --- |
| ![Sensoren](docs/screenshots/sensoren.png) | ![Einstellungen](docs/screenshots/einstellungen.png) |

## Voraussetzungen

1. Windows 10/11 x64
2. **PawnIO-Treiber** von <https://pawnio.eu>. LibreHardwareMonitor 0.9.6 nutzt ihn
   statt des alten WinRing0; ohne ihn fehlen die Mainboard-Sensoren und Lüfter.
3. Zum Bauen: **.NET SDK ab Version 8** (<https://dotnet.microsoft.com/download>)
   oder Visual Studio 2022 mit „.NET-Desktopentwicklung“.
4. **Armoury Crate / AI Suite (Fan Xpert) beenden oder deinstallieren**. Zwei
   Programme, die dieselben Register schreiben, kämpfen gegeneinander.

## Bauen und starten

```
build.cmd
```

führt die Tests aus und legt `publish\LuefterPilot.exe` mit einigen nativen WPF-DLLs daneben an. Alternativ
`LuefterPilot.sln` in Visual Studio öffnen und das Projekt `LuefterPilot` starten.
Die EXE fragt nach Administratorrechten, die für den Hardwarezugriff nötig sind.

## Installieren

```
install.cmd
```

kopiert EXE und DLLs nach `%ProgramFiles%\LuefterPilot` (bzw. an den bisherigen Ort), legt
einen Startmenü-Eintrag an und richtet den Autostart ein. `uninstall.cmd` entfernt
alles wieder, die Konfiguration bleibt. Details: [Installation und Autostart](docs/INSTALLATION.md).

Ein fertiges Paket zum Weitergeben (EXE, DLLs, Installationsskripte, Doku) baut

```
release.cmd
```

nach `release\LuefterPilot-<Version>.zip`. Entpacken und `install.cmd` ausführen, ein .NET
SDK braucht man dafür nicht.

Nur die Tests:

```
dotnet test tests\LuefterPilot.Tests
```

## Erste Schritte

1. Reiter **Sensoren**: prüfen, ob CPU, GPU, Wassertemperatur und Lüfterdrehzahlen da sind.
2. Reiter **Kurven**: beim ersten Start werden „CPU“ und „Wasser (MO-RA)“ angelegt.
   Die Wasserkurve nimmt automatisch den Temperatursensor eines Aquacomputer-Geräts
   (z. B. high flow NEXT) oder des ASUS-EC (Water In / T_Sensor), falls vorhanden.
3. Reiter **Lüfter**: beim gewünschten Ausgang „Von LüfterPilot steuern“ anhaken,
   Kurve wählen, Minimum setzen. Erst ab hier fasst das Programm den Lüfter an.
4. Mit dem Test-Knopf prüfen, ob der richtige Lüfter reagiert.

## Dokumentation

- [Installation, Autostart und Deinstallation](docs/INSTALLATION.md)
- [Konfigurationsdatei](docs/KONFIGURATION.md): alle Felder der `config.json`
- [Beispiel: ROG MAXIMUS Z790 HERO BTF mit MO-RA](docs/BEISPIEL-Z790-MORA.md)
  inklusive fertiger Konfiguration [`config-maximus-z790-mora.json`](config-maximus-z790-mora.json)
- [Tipps für Radiatoren und viele Lüfter](docs/TIPPS.md)
- [Sicherheit](docs/SICHERHEIT.md): Adminrechte, Autostart, Failsafe, Not-Aus und Notbremse
- [Änderungen](CHANGELOG.md)

## Bekannte Grenzen

- Wird der Prozess hart beendet (Task-Manager), bleibt der zuletzt gesetzte Wert
  aktiv, bis LüfterPilot neu startet oder der PC neu bootet. Normales Beenden,
  Pause und Abstürze im Programm geben die Lüfter an das BIOS zurück.
- Welche Header steuerbar sind, hängt vom Board und von LibreHardwareMonitor ab.
- NVIDIA blendet den GPU Hot Spot bei der RTX-50-Serie aus. Die Kachel
  „GPU-Temperatur“ zeigt dann GPU Core (umstellbar in der Kachel).
- Die Regelung ist mit simulierter Hardware (Unit-Tests) geprüft, die Kanalzuordnung an
  einem ASUS ROG MAXIMUS Z790 HERO BTF bestätigt. Andere Boards sind ungetestet.

## Aufbau

```
src/LuefterPilot.Core     Kurven, Regelschleife (eigener Thread), Notbremse, Konfiguration, Messwertverlauf,
                          Sensorwahl der Übersicht, LHM-Anbindung (net8.0)
src/LuefterPilot          WPF-Oberfläche, Tray, Autostart, App-Symbol (net8.0-windows)
tests/LuefterPilot.Tests  xUnit-Tests für Kurven, Regelung, Notbremse, Konfiguration und Übersicht
docs/                     Dokumentation
install.cmd, uninstall.cmd  Installation/Deinstallation (scripts/ enthält Hilfsfunktionen)
build.cmd, release.cmd    Bauen mit Tests, Release-ZIP
```

## Lizenz

Copyright 2026 Robert Backhaus

Lizenziert unter der [Apache License 2.0](LICENSE). Wer LüfterPilot oder Teile davon
weitergibt oder in eigene Software übernimmt, muss die Datei [`NOTICE`](NOTICE) mit
der Namensnennung beilegen (Abschnitt 4 der Lizenz).

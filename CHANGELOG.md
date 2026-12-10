# Änderungen

## 0.8.0

- **Feste Notbremse**, nicht abschaltbar: CPU ≥ 98 °C, GPU-Kern ≥ 90 °C oder Wasser
  ≥ 50 °C für 5 s → alle gesteuerten Lüfter auf 100 %, auch im manuellen Modus und bei
  erlaubtem Lüfterstopp. Aufheben erst 5 °C unter der Grenze. Die Grenzen stehen im Code,
  nicht in der Konfiguration. Siehe [Konfiguration](docs/KONFIGURATION.md#notbremse-fest-eingebaut).

## 0.7.0

- **Regelschleife auf eigenem Thread**: Sensoren lesen und Lüfter setzen laufen
  unabhängig von der Oberfläche. Ein beschäftigtes oder hängendes Fenster hält die
  Regelung nicht mehr an, die Oberfläche ruckelt beim Lesen der Sensoren nicht mehr.
- Wächter: Kommt länger als 10 s kein Durchlauf, meldet das die Statuszeile und der
  Infobereich.
- Beim Beenden werden die Lüfter auch dann an das BIOS zurückgegeben, wenn die
  Regelschleife in einem Hardwarezugriff hängt.
- Not-Aus: Die Verzögerung beginnt bei Änderungen an der Konfiguration nicht mehr neu.

## 0.6.1 (Sicherheit)

- Autostart-Aufgabe wird direkt über die Aufgabenplanung angelegt, nicht mehr über eine
  XML-Datei in `%TEMP%`.
- Native WPF-DLLs liegen neben der EXE und werden nicht mehr nach `%TEMP%\.net`
  entpackt. `install.cmd` kopiert sie mit, `uninstall.cmd` entfernt sie.
- `install.cmd` schränkt die Rechte eines Installationsordners außerhalb von Program
  Files ein (nur Administratoren dürfen schreiben).
- Die Konfiguration wird beim Laden geprüft und begrenzt (u. a. `SensorHoldSeconds`
  höchstens 60 s, `DelaySeconds` höchstens 300 s, fehlende Listen werden ergänzt).
- Mutex und Beenden-Signal im globalen Namensraum, das Signal wird nur genutzt, wenn
  LüfterPilot es selbst angelegt hat.

Details: [Sicherheit](docs/SICHERHEIT.md).

## 0.6.0

- Installation und Autostart bereinigt: `install.cmd`/`uninstall.cmd`, genau eine
  Autostart-Aufgabe, `--beenden` für ein sauberes Update.

## 0.5.0

- Erste veröffentlichte Version.

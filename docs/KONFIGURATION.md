# Konfigurationsdatei

LüfterPilot speichert alle Einstellungen automatisch in
`%AppData%\LuefterPilot\config.json`. Normalerweise wird alles in der Oberfläche
eingestellt. Wer die Datei von Hand bearbeitet, beendet LüfterPilot vorher über das
Tray-Menü (**Beenden**), sonst wird die Datei beim nächsten Speichern überschrieben.

Beim Laden werden alle Zahlen auf gültige Bereiche begrenzt und fehlende Listen ergänzt.
So kann auch eine von einem anderen Programm veränderte Datei Failsafe und Not-Aus
nicht aushebeln (z. B. höchstens 60 s `SensorHoldSeconds`).

Sensor- und Lüfter-IDs sind die Identifier von LibreHardwareMonitor, zum Beispiel
`/intelcpu/0/temperature/26` oder `/lpc/nct6798d/0/control/2`. Sie stehen im Reiter
**Sensoren**.

## Oberste Ebene

| Feld | Standard | Bedeutung |
| --- | --- | --- |
| `UpdateIntervalMs` | 1000 | Takt der Regelschleife in Millisekunden |
| `MinimizeToTray` | true | Schließen/Minimieren legt das Fenster in den Infobereich |
| `StartMinimized` | false | Beim Start nur im Infobereich erscheinen |
| `SensorHoldSeconds` | 10 | So lange wird der letzte gültige Messwert weiterverwendet, wenn ein Sensor kurz ausfällt (USB-Geräte tun das gelegentlich). Höchstens 60 |
| `Curves` | | Liste der Kurven, siehe unten |
| `Fans` | | Liste der Lüfterausgänge, siehe unten |
| `Alarms` | | Not-Aus-Regeln, siehe unten |
| `OverviewSensors` | | Sensor je Übersichtskachel. Schlüssel: `flow`, `water`, `quality`, `gpuhotspot` (Kachel „GPU-Temperatur“), `cpucore`. Fehlende Einträge werden automatisch gewählt |
| `HistoryMinutes` | 30 | Angezeigter Zeitraum der Verlaufsdiagramme |

## Kurven (`Curves`)

| Feld | Standard | Bedeutung |
| --- | --- | --- |
| `Id` | zufällig | Eindeutige ID, auf die Lüfter und Mix-Kurven verweisen |
| `Name` | „Neue Kurve“ | Anzeigename |
| `Kind` | `Graph` | `Graph` (Stützpunkte), `Linear`, `Fixed`, `Mix`, `Difference` |
| `SensorId` | | Eingangssensor; bei `Difference` Sensor A |
| `ExtraSensorIds` | [] | Weitere Eingangssensoren, der höchste Wert zählt |
| `AutoSensorType` | null | `Memory` (alle RAM-Module) oder `Storage` (alle SSDs/M.2). Ersetzt beim Start `SensorId` und `ExtraSensorIds` |
| `SensorId2` | | Nur `Difference`: Sensor B, Eingang = A − B |
| `Points` | 4 Punkte | Nur `Graph`: Liste aus `Temperature` (°C) und `Percent` |
| `FixedPercent` | 50 | Nur `Fixed` |
| `MinTemp`, `MaxTemp`, `MinPercent`, `MaxPercent` | 30, 80, 30, 100 | Nur `Linear`: Gerade von (MinTemp, MinPercent) nach (MaxTemp, MaxPercent) |
| `MixMode` | `Max` | Nur `Mix`: `Max`, `Min` oder `Average` |
| `SourceCurveIds` | [] | Nur `Mix`: IDs der kombinierten Kurven. Quellen ohne Messwert werden übersprungen |
| `Hysteresis` | 2 | Steigende Werte wirken sofort, fallende erst nach diesem Abstand (°C) |
| `EditorMinTemp`, `EditorMaxTemp` | 20, 100 | Sichtbarer Bereich im Kurveneditor |

## Lüfter (`Fans`)

| Feld | Standard | Bedeutung |
| --- | --- | --- |
| `ControlId` | | LibreHardwareMonitor-ID des Steuerausgangs |
| `Name` | | Anzeigename |
| `Enabled` | false | `false`: der Ausgang bleibt beim BIOS (Q-Fan) |
| `Mode` | `Curve` | `Curve` (Wert aus `CurveId`) oder `Manual` (fester Wert) |
| `CurveId` | | Kurve für `Mode = Curve` |
| `ManualPercent` | 50 | Fester Wert für `Mode = Manual` |
| `MinPercent`, `MaxPercent` | 20, 100 | Grenzen, gelten auch für feste Werte |
| `AllowStop` | false | Erlaubt 0 %, wenn die Kurve 0 liefert |
| `StartPercent` | 35 | Anlaufwert, wenn ein stehender Lüfter wieder starten soll |
| `StepUpPerSecond` | 10 | Maximaler Anstieg in Prozentpunkten pro Sekunde (0 = unbegrenzt) |
| `StepDownPerSecond` | 3 | Maximaler Abfall in Prozentpunkten pro Sekunde |

## Not-Aus (`Alarms`)

Greift eine Regel, laufen alle gesteuerten Lüfter auf 100 % und die Kopfzeile wird rot.

| Feld | Standard | Bedeutung |
| --- | --- | --- |
| `SensorId` | | Überwachter Sensor |
| `Above` | true | `true`: Alarm bei Wert ≥ `Threshold`, `false`: bei Wert ≤ `Threshold` |
| `Threshold` | | Grenzwert in der Einheit des Sensors (°C, L/h, …) |
| `TriggerWhenMissing` | true | Alarm auch, wenn der Sensor keinen Wert liefert |
| `DelaySeconds` | 5 | So lange muss die Bedingung ununterbrochen erfüllt sein. Höchstens 300 |

Ein vollständiges Beispiel ist [`config-maximus-z790-mora.json`](../config-maximus-z790-mora.json).

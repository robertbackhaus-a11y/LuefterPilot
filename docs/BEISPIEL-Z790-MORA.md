# Beispiel: ROG MAXIMUS Z790 HERO BTF mit MO-RA

System: ASUS ROG MAXIMUS Z790 HERO BTF, Super-I/O Nuvoton NCT6798D,
Aquacomputer high flow NEXT, externer Radiator MO-RA.

| Was | In LüfterPilot |
| --- | --- |
| Top-Lüfter | „Fan #1“, `/lpc/nct6798d/0/control/0`, Kurve „Gehäuse“ |
| MO-RA-Lüfter | „Fan #3“, `/lpc/nct6798d/0/control/2`, Kurve „Wasser (MO-RA)“. Liefert hier **keine Drehzahl**, die Anzeige „– U/min“ ist normal |
| Front-Lüfter | „Fan #4“, `/lpc/nct6798d/0/control/3`, Kurve „Gehäuse“ |
| Pumpe | „Fan #6“, `/lpc/nct6798d/0/control/5`, **nie an eine Lüfterkurve hängen**, sondern „fester Wert (%)“ (70 %, Minimum 60 %) |
| Wassertemperatur | „Water Temperature (high flow NEXT)“, wird für „Wasser (MO-RA)“ automatisch gewählt |
| Durchfluss | „Flow (high flow NEXT)“, Not-Aus-Regel ≤ 20 L/h wird automatisch angelegt |

Die Zuordnung wurde mit dem Test-Knopf bestätigt. Der ASUS-EC (T_Sensor/Water In)
wird bei der BTF-Variante nicht erkannt, deshalb kommt die Wassertemperatur vom
high flow NEXT.

## Fertige Konfiguration

[`config-maximus-z790-mora.json`](../config-maximus-z790-mora.json):

- MO-RA an Fan #3 nach Wassertemperatur: 28 °C → 25 %, 32 → 40 %, 35 → 60 %, 38 → 100 %
- Top (Fan #1) und Front (Fan #4) an „Gehäuse“ (höchster Wert aus Wasser-, CPU-, RAM-
  und M.2-Kurve), Minimum 30 %. RAM: 40 °C → 20 % … 70 °C → 100 %,
  M.2: 45 °C → 20 % … 75 °C → 100 %. RAM- und M.2-Kurve finden ihre Sensoren
  automatisch.
- Pumpe an Fan #6 fest auf 70 %, nie unter 60 %
- Not-Aus: Wasser ≥ 42 °C oder Durchfluss ≤ 20 L/h für je 5 s

Die Sensor-IDs des high flow NEXT (`/usbhid/0C70/F012/<Seriennummer>/…`) enthalten die
Seriennummer des Geräts. Auf einem anderen System die IDs im Reiter **Sensoren**
nachschlagen und in der Datei ersetzen, oder die Sensoren in der Oberfläche neu wählen.

## Übernehmen

1. LüfterPilot über das Tray-Menü **Beenden**.
2. Die Datei als `%AppData%\LuefterPilot\config.json` speichern (alte Datei ersetzen).
3. LüfterPilot neu starten.

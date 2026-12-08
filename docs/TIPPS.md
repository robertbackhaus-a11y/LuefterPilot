# Tipps für Radiatoren und viele Lüfter

- Header im BIOS auf **PWM-Modus** stellen (nicht DC/Auto), wenn die Lüfter über
  einen PWM-Hub oder Splitter laufen. Die Q-Fan-Einstellung im BIOS bleibt die
  Rückfallebene, wenn LüfterPilot die Ausgänge freigibt.
- Viele Lüfter an einem Header: auf die Strombelastbarkeit achten (typisch 1 A je
  Header), besser einen Hub mit eigener SATA- oder Molex-Versorgung nutzen. Nur ein
  Lüfter bzw. der Hub sollte das Tachosignal liefern.
- Wassertemperatur reagiert langsam: Hysterese klein (0,5 °C), Rampe „langsamer
  werden“ niedrig (2–3 %/s).
- Eine **Differenz-Kurve** Wasser minus Raumluft (z. B. 3 K → 30 %, 8 K → 100 %)
  hält die Lüfter im Sommer wie im Winter gleich effizient.
- Lüfterstopp nur mit „Stopp erlauben“ und einem Anlaufwert von 30–40 %. Viele
  140er-Lüfter starten unter 25 % nicht zuverlässig.
- Pumpen nie an eine Temperaturkurve hängen, sondern auf einen festen Wert mit
  Minimum setzen.

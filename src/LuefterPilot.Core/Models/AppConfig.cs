namespace LuefterPilot.Core.Models;

/// <summary>Gesamte Konfiguration, wird als JSON gespeichert.</summary>
public sealed class AppConfig
{
    public int UpdateIntervalMs { get; set; } = 1000;
    public bool MinimizeToTray { get; set; } = true;
    public bool StartMinimized { get; set; }
    /// <summary>
    /// Wie lange der letzte gültige Messwert weiterverwendet wird, wenn ein Sensor kurz
    /// keinen Wert liefert (USB-Geräte wie der high flow NEXT tun das gelegentlich).
    /// </summary>
    public double SensorHoldSeconds { get; set; } = 10;
    public List<CurveConfig> Curves { get; set; } = new();
    public List<FanConfig> Fans { get; set; } = new();
    /// <summary>Not-Aus-Regeln: greift eine, laufen alle gesteuerten Lüfter auf 100 %.</summary>
    public List<AlarmRule> Alarms { get; set; } = new();

    /// <summary>Übersicht: Sensor je Kachel (Schlüssel siehe Overview.OverviewSlots).</summary>
    public Dictionary<string, string?> OverviewSensors { get; set; } = new();
    /// <summary>Angezeigter Zeitraum der Verlaufsdiagramme in Minuten.</summary>
    public int HistoryMinutes { get; set; } = 30;
}

public sealed class AlarmRule
{
    public string? SensorId { get; set; }
    /// <summary>true: Alarm wenn Wert &gt;= Threshold, false: wenn Wert &lt;= Threshold.</summary>
    public bool Above { get; set; } = true;
    public double Threshold { get; set; }
    /// <summary>Alarm auch auslösen, wenn der Sensor keinen Wert liefert.</summary>
    public bool TriggerWhenMissing { get; set; } = true;
    /// <summary>So lange muss die Bedingung ununterbrochen erfüllt sein, bevor der Alarm auslöst.</summary>
    public double DelaySeconds { get; set; } = 5;
}

public enum CurveKind
{
    /// <summary>Frei editierbare Kurve mit Stützpunkten.</summary>
    Graph,
    /// <summary>Zwei Punkte: von MinTemp/MinPercent bis MaxTemp/MaxPercent.</summary>
    Linear,
    /// <summary>Fester Wert.</summary>
    Fixed,
    /// <summary>Kombination mehrerer Kurven (Max/Min/Mittelwert).</summary>
    Mix,
    /// <summary>Kurve über die Differenz zweier Sensoren, z. B. Wasser minus Raumluft.</summary>
    Difference,
}

public enum MixMode { Max, Min, Average }

public sealed class CurvePoint
{
    public CurvePoint() { }
    public CurvePoint(double temperature, double percent) { Temperature = temperature; Percent = percent; }
    public double Temperature { get; set; }
    public double Percent { get; set; }
}

public sealed class CurveConfig
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Neue Kurve";
    public CurveKind Kind { get; set; } = CurveKind.Graph;

    /// <summary>Eingangssensor (bei Difference: Sensor A).</summary>
    public string? SensorId { get; set; }
    /// <summary>Weitere Eingangssensoren; der höchste Wert aller Sensoren zählt.</summary>
    public List<string> ExtraSensorIds { get; set; } = new();
    /// <summary>
    /// Automatische Sensorwahl beim Start: alle Temperaturen dieses Hardwaretyps
    /// (z. B. "Memory" = RAM-Module, "Storage" = SSDs/M.2). Überschreibt SensorId/ExtraSensorIds.
    /// </summary>
    public string? AutoSensorType { get; set; }
    /// <summary>Nur Difference: Sensor B, Eingang = A - B.</summary>
    public string? SensorId2 { get; set; }

    public List<CurvePoint> Points { get; set; } = new()
    {
        new(30, 30), new(50, 40), new(70, 70), new(85, 100),
    };

    public double FixedPercent { get; set; } = 50;

    public double MinTemp { get; set; } = 30;
    public double MaxTemp { get; set; } = 80;
    public double MinPercent { get; set; } = 30;
    public double MaxPercent { get; set; } = 100;

    public MixMode MixMode { get; set; } = MixMode.Max;
    public List<string> SourceCurveIds { get; set; } = new();

    /// <summary>Steigende Temperatur wirkt sofort, fallende erst nach diesem Abstand (°C).</summary>
    public double Hysteresis { get; set; } = 2;

    /// <summary>Sichtbarer X-Bereich im Kurven-Editor.</summary>
    public double EditorMinTemp { get; set; } = 20;
    public double EditorMaxTemp { get; set; } = 100;
}

public enum FanMode
{
    /// <summary>Wert kommt aus der gewählten Kurve.</summary>
    Curve,
    /// <summary>Fester Prozentwert direkt am Lüfter.</summary>
    Manual,
}

public sealed class FanConfig
{
    /// <summary>LibreHardwareMonitor-Identifier des Control-Sensors.</summary>
    public string ControlId { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>false = Lüfter bleibt beim BIOS (Q-Fan).</summary>
    public bool Enabled { get; set; }
    public FanMode Mode { get; set; } = FanMode.Curve;
    public string? CurveId { get; set; }
    /// <summary>Nur Mode = Manual: gewünschter Wert in Prozent (Minimum/Maximum gelten trotzdem).</summary>
    public double ManualPercent { get; set; } = 50;

    public double MinPercent { get; set; } = 20;
    public double MaxPercent { get; set; } = 100;
    /// <summary>Erlaubt 0 % (Lüfterstopp), wenn die Kurve 0 liefert.</summary>
    public bool AllowStop { get; set; }
    /// <summary>Anlaufwert, wenn ein stehender Lüfter wieder starten soll.</summary>
    public double StartPercent { get; set; } = 35;

    /// <summary>Maximale Änderung in Prozentpunkten pro Sekunde (0 = unbegrenzt).</summary>
    public double StepUpPerSecond { get; set; } = 10;
    public double StepDownPerSecond { get; set; } = 3;
}

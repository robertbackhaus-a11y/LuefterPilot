using System.Text.Json;
using System.Text.Json.Serialization;
using LuefterPilot.Core.Hardware;
using LuefterPilot.Core.Models;
using LuefterPilot.Core.Overview;

namespace LuefterPilot.Core.Config;

public static class ConfigStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LuefterPilot", "config.json");

    public static AppConfig? Load(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            var config = JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(path), Options);
            return config is null ? null : Sanitize(config);
        }
        catch (JsonException)
        {
            // Defekte Datei sichern statt überschreiben.
            File.Copy(path, path + ".defekt", overwrite: true);
            return null;
        }
    }

    /// <summary>Obergrenze für das Überbrücken fehlender Messwerte (Sekunden).</summary>
    public const double MaxSensorHoldSeconds = 60;
    /// <summary>Obergrenze für die Verzögerung einer Not-Aus-Regel (Sekunden).</summary>
    public const double MaxAlarmDelaySeconds = 300;

    /// <summary>
    /// Bringt eine geladene Konfiguration in gültige Grenzen. Die Datei liegt in %AppData% und
    /// kann von jedem Programm des Benutzers geändert werden, LüfterPilot läuft aber mit
    /// Administratorrechten. Fehlende Listen (null) werden ergänzt, Zahlen begrenzt, damit
    /// z. B. ein riesiges SensorHoldSeconds den Failsafe nicht aushebeln kann.
    /// </summary>
    public static AppConfig Sanitize(AppConfig c)
    {
        c.UpdateIntervalMs = Math.Clamp(c.UpdateIntervalMs, 250, 10000);
        c.SensorHoldSeconds = Limit(c.SensorHoldSeconds, 0, MaxSensorHoldSeconds, 10);
        c.HistoryMinutes = Math.Clamp(c.HistoryMinutes, 1, 1440);
        c.OverviewSensors ??= new();

        c.Curves = (c.Curves ?? new()).Where(x => x is not null).ToList();
        foreach (var k in c.Curves)
        {
            if (string.IsNullOrWhiteSpace(k.Id)) k.Id = Guid.NewGuid().ToString("N");
            k.Name ??= "";
            k.ExtraSensorIds = (k.ExtraSensorIds ?? new()).Where(x => x is not null).ToList();
            k.SourceCurveIds = (k.SourceCurveIds ?? new()).Where(x => x is not null).ToList();
            k.Points = (k.Points ?? new())
                .Where(p => p is not null && double.IsFinite(p.Temperature) && double.IsFinite(p.Percent))
                .ToList();
            foreach (var p in k.Points) p.Percent = Math.Clamp(p.Percent, 0, 100);
            k.FixedPercent = Limit(k.FixedPercent, 0, 100, 100);
            k.MinPercent = Limit(k.MinPercent, 0, 100, 30);
            k.MaxPercent = Limit(k.MaxPercent, 0, 100, 100);
            k.MinTemp = Limit(k.MinTemp, -50, 200, 30);
            k.MaxTemp = Limit(k.MaxTemp, -50, 200, 80);
            k.Hysteresis = Limit(k.Hysteresis, 0, 20, 2);
        }

        c.Fans = (c.Fans ?? new()).Where(x => x is not null && !string.IsNullOrEmpty(x.ControlId)).ToList();
        foreach (var f in c.Fans)
        {
            f.Name ??= "";
            f.ManualPercent = Limit(f.ManualPercent, 0, 100, 50);
            f.MinPercent = Limit(f.MinPercent, 0, 100, 20);
            f.MaxPercent = Limit(f.MaxPercent, 0, 100, 100);
            f.StartPercent = Limit(f.StartPercent, 0, 100, 35);
            f.StepUpPerSecond = Limit(f.StepUpPerSecond, 0, 100, 10);
            f.StepDownPerSecond = Limit(f.StepDownPerSecond, 0, 100, 3);
        }

        c.Alarms = (c.Alarms ?? new()).Where(x => x is not null).ToList();
        foreach (var a in c.Alarms)
        {
            a.DelaySeconds = Limit(a.DelaySeconds, 0, MaxAlarmDelaySeconds, 5);
            if (!double.IsFinite(a.Threshold)) a.Threshold = 0;
        }
        return c;
    }

    private static double Limit(double value, double min, double max, double fallback) =>
        double.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;

    /// <summary>Tiefe Kopie, z. B. für die Regelschleife, die auf einem eigenen Thread läuft.</summary>
    public static AppConfig Clone(AppConfig config) =>
        JsonSerializer.Deserialize<AppConfig>(JsonSerializer.SerializeToUtf8Bytes(config, Options), Options)!;

    public static void Save(AppConfig config, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(config, Options));
        File.Move(tmp, path, overwrite: true);
    }

    /// <summary>
    /// Ergänzt die Konfiguration um neu erkannte Lüfterausgänge (standardmäßig aus = BIOS)
    /// und legt beim ersten Start sinnvolle Beispielkurven an.
    /// </summary>
    public static void Merge(AppConfig config, IHardwareBackend hw)
    {
        foreach (var c in hw.Controls.Where(c => config.Fans.All(f => f.ControlId != c.Id)))
            config.Fans.Add(new FanConfig { ControlId = c.Id, Name = c.Name });

        ResolveAutoSensors(config, hw);
        OverviewSlots.Fill(config, hw);

        if (config.Curves.Count > 0) return;

        var temps = hw.Sensors.Where(s => s.Kind == SensorKind.Temperature).ToList();

        var cpu = temps.FirstOrDefault(s => s.Name.Contains("Tctl", StringComparison.OrdinalIgnoreCase))
               ?? temps.FirstOrDefault(s => s.Name.Contains("Package", StringComparison.OrdinalIgnoreCase))
               ?? temps.FirstOrDefault(s => s.HardwareName.Contains("CPU", StringComparison.OrdinalIgnoreCase)
                                         || s.Id.StartsWith("/amdcpu") || s.Id.StartsWith("/intelcpu"));
        if (cpu is not null)
            config.Curves.Add(new CurveConfig
            {
                Name = "CPU",
                SensorId = cpu.Id,
            });

        // Wassertemperatur: zuerst Aquacomputer per USB-HID (z. B. high flow NEXT,
        // "Water Temperature"), dann ASUS-EC ("Water In", "T Sensor") oder "Coolant".
        // Sensoren ohne Messwert (kein Fühler angeschlossen) werden übersprungen.
        var withValue = temps.Where(s => hw.GetValue(s.Id) is not null).ToList();
        var water = withValue.FirstOrDefault(s => s.Id.StartsWith("/usbhid/", StringComparison.OrdinalIgnoreCase)
                                               && s.Name.Contains("Water", StringComparison.OrdinalIgnoreCase))
                 ?? withValue.FirstOrDefault(s =>
            s.Name.Contains("Water", StringComparison.OrdinalIgnoreCase) ||
            s.Name.Contains("Coolant", StringComparison.OrdinalIgnoreCase) ||
            s.Name.Contains("T Sensor", StringComparison.OrdinalIgnoreCase) ||
            s.Name.Contains("T_Sensor", StringComparison.OrdinalIgnoreCase));
        var flow = hw.Sensors.FirstOrDefault(s => s.Kind == SensorKind.Flow && hw.GetValue(s.Id) is not null);

        // Not-Aus-Vorschläge für eine Wasserkühlung.
        if (config.Alarms.Count == 0)
        {
            if (water is not null) config.Alarms.Add(new AlarmRule { SensorId = water.Id, Above = true, Threshold = 42 });
            if (flow is not null) config.Alarms.Add(new AlarmRule { SensorId = flow.Id, Above = false, Threshold = 20 });
        }

        config.Curves.Add(new CurveConfig
        {
            Name = "Wasser (MO-RA)",
            SensorId = water?.Id,
            Hysteresis = 0.5,
            EditorMinTemp = 20,
            EditorMaxTemp = 50,
            Points = new() { new(26, 25), new(30, 40), new(34, 65), new(38, 100) },
        });
    }

    /// <summary>Kurven mit AutoSensorType bekommen bei jedem Start alle passenden Temperaturfühler.</summary>
    public static void ResolveAutoSensors(AppConfig config, IHardwareBackend hw)
    {
        foreach (var c in config.Curves.Where(c => !string.IsNullOrEmpty(c.AutoSensorType)))
        {
            var ids = hw.Sensors
                .Where(s => s.Kind == SensorKind.Temperature
                            && string.Equals(s.HardwareType, c.AutoSensorType, StringComparison.OrdinalIgnoreCase)
                            && !s.Name.Contains("Warning", StringComparison.OrdinalIgnoreCase)
                            && !s.Name.Contains("Critical", StringComparison.OrdinalIgnoreCase)
                            && !s.Name.Contains("Limit", StringComparison.OrdinalIgnoreCase))
                .Select(s => s.Id).ToList();
            c.SensorId = ids.FirstOrDefault();
            c.ExtraSensorIds = ids.Skip(1).ToList();
        }
    }
}

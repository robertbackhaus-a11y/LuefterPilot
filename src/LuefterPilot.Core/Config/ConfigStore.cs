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
        try { return JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(path), Options); }
        catch (JsonException)
        {
            // Defekte Datei sichern statt überschreiben.
            File.Copy(path, path + ".defekt", overwrite: true);
            return null;
        }
    }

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

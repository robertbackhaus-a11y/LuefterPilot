using LuefterPilot.Core.Hardware;
using LuefterPilot.Core.Models;

namespace LuefterPilot.Core.Overview;

/// <summary>
/// Die festen Kacheln der Übersicht und die automatische Sensorwahl dafür.
/// Die Wahl kann in der Übersicht pro Kachel geändert werden und wird in
/// <see cref="AppConfig.OverviewSensors"/> gespeichert.
/// </summary>
public static class OverviewSlots
{
    public const string Flow = "flow";
    public const string WaterTemperature = "water";
    public const string WaterQuality = "quality";
    public const string GpuHotSpot = "gpuhotspot";
    public const string CpuCore = "cpucore";

    public static IReadOnlyList<string> All { get; } = new[] { Flow, WaterTemperature, WaterQuality, GpuHotSpot, CpuCore };

    /// <summary>Welche Sensorart zur Kachel passt (für die Auswahlliste).</summary>
    public static SensorKind KindOf(string slot) => slot switch
    {
        Flow => SensorKind.Flow,
        WaterQuality => SensorKind.Level,
        _ => SensorKind.Temperature,
    };

    /// <summary>Ergänzt fehlende Kacheln um einen automatisch gewählten Sensor.</summary>
    public static void Fill(AppConfig config, IHardwareBackend hw)
    {
        foreach (var slot in All)
            if (!config.OverviewSensors.TryGetValue(slot, out var id) || string.IsNullOrEmpty(id))
                config.OverviewSensors[slot] = PickDefault(slot, hw);
    }

    private static bool Has(SensorInfo s, string text) => s.Name.Contains(text, StringComparison.OrdinalIgnoreCase);
    private static bool IsUsb(SensorInfo s) => s.Id.StartsWith("/usbhid/", StringComparison.OrdinalIgnoreCase);
    private static bool IsGpu(SensorInfo s) => s.HardwareType.StartsWith("Gpu", StringComparison.OrdinalIgnoreCase)
                                               || s.Id.StartsWith("/gpu", StringComparison.OrdinalIgnoreCase);
    private static bool IsCpu(SensorInfo s) => s.HardwareType.Equals("Cpu", StringComparison.OrdinalIgnoreCase)
                                               || s.Id.StartsWith("/intelcpu", StringComparison.OrdinalIgnoreCase)
                                               || s.Id.StartsWith("/amdcpu", StringComparison.OrdinalIgnoreCase);

    /// <summary>Bester Sensor für die Kachel, oder null, wenn nichts passt.</summary>
    public static string? PickDefault(string slot, IHardwareBackend hw)
    {
        var kind = KindOf(slot);
        var list = hw.Sensors.Where(s => s.Kind == kind).ToList();

        SensorInfo? pick = slot switch
        {
            // Aquacomputer per USB (high flow NEXT) zuerst
            Flow => list.FirstOrDefault(IsUsb) ?? list.FirstOrDefault(),
            WaterTemperature => list.FirstOrDefault(s => IsUsb(s) && Has(s, "Water"))
                                ?? list.FirstOrDefault(s => Has(s, "Water") || Has(s, "Coolant") || Has(s, "T Sensor") || Has(s, "T_Sensor")),
            WaterQuality => list.FirstOrDefault(s => Has(s, "Quality"))
                            ?? list.FirstOrDefault(s => IsUsb(s) && s.HardwareType.Equals("Cooler", StringComparison.OrdinalIgnoreCase)),
            // RTX 50: NVIDIA blendet den Hot Spot aus, LHM liefert ihn nicht; dann ersatzweise die GPU-Kerntemperatur.
            GpuHotSpot => list.FirstOrDefault(s => IsGpu(s) && (Has(s, "Hot Spot") || Has(s, "Hotspot")))
                          ?? list.FirstOrDefault(s => IsGpu(s) && Has(s, "Core"))
                          ?? list.FirstOrDefault(IsGpu),
            // Intel: „Core Max“ (heißester Kern), AMD: „Core (Tctl/Tdie)“
            CpuCore => list.FirstOrDefault(s => IsCpu(s) && Has(s, "Core Max"))
                       ?? list.FirstOrDefault(s => IsCpu(s) && Has(s, "Tctl"))
                       ?? list.FirstOrDefault(s => IsCpu(s) && Has(s, "Package"))
                       ?? list.FirstOrDefault(IsCpu),
            _ => null,
        };
        return pick?.Id;
    }
}

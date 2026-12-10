using LuefterPilot.Core.Hardware;

namespace LuefterPilot.Core.Engine;

/// <summary>
/// Feste Notbremse, unabhängig von der Konfiguration: Bleibt eine dieser Temperaturen
/// <see cref="DelaySeconds"/> lang über ihrer Grenze, laufen alle gesteuerten Lüfter auf 100 %,
/// egal was Kurven, manuelle Werte oder Not-Aus-Regeln sagen. Die Grenzen sind bewusst
/// Konstanten im Code, damit weder ein Bedienfehler noch eine veränderte config.json sie
/// abschalten kann. Sie liegen über normalen Betriebswerten und greifen nur, wenn die Kühlung
/// offensichtlich nicht mehr reicht.
/// </summary>
public static class SafetyLimits
{
    /// <summary>CPU-Package / Core Max / Tctl (Intel drosselt bei 100 °C).</summary>
    public const double CpuCelsius = 98;
    /// <summary>GPU-Kern (Hot Spot und Speicher laufen normal deutlich heißer und zählen nicht).</summary>
    public const double GpuCelsius = 90;
    /// <summary>Kühlwasser (Schläuche, Pumpe und Acryl sind meist bis etwa 60 °C freigegeben).</summary>
    public const double WaterCelsius = 50;

    /// <summary>So lange muss eine Grenze ununterbrochen überschritten sein (kurze Spitzen zählen nicht).</summary>
    public const double DelaySeconds = 5;
    /// <summary>Aufgehoben wird erst, wenn alle Werte so weit unter ihrer Grenze liegen.</summary>
    public const double ReleaseMargin = 5;

    /// <summary>Werte außerhalb dieses Bereichs sind Lesefehler (z. B. 255 °C) und werden ignoriert.</summary>
    public const double MinPlausible = -20, MaxPlausible = 150;

    /// <summary>Grenze für einen Sensor oder null, wenn er nicht überwacht wird.</summary>
    public static double? LimitFor(SensorInfo s)
    {
        if (s.Kind != SensorKind.Temperature) return null;

        if (string.Equals(s.HardwareType, "Cpu", StringComparison.OrdinalIgnoreCase)
            && (Has(s.Name, "Package") || Has(s.Name, "Core Max") || Has(s.Name, "Tctl")))
            return CpuCelsius;

        if (s.HardwareType.StartsWith("Gpu", StringComparison.OrdinalIgnoreCase)
            && string.Equals(s.Name, "GPU Core", StringComparison.OrdinalIgnoreCase))
            return GpuCelsius;

        if (Has(s.Name, "Water") || Has(s.Name, "Coolant"))
            return WaterCelsius;

        return null;
    }

    public static bool IsPlausible(float value) =>
        float.IsFinite(value) && value >= MinPlausible && value <= MaxPlausible;

    private static bool Has(string text, string part) => text.Contains(part, StringComparison.OrdinalIgnoreCase);
}

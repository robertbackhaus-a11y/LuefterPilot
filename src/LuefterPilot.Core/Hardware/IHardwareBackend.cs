namespace LuefterPilot.Core.Hardware;

/// <summary>Level: Prozentwerte wie „Water Quality“ des high flow NEXT.</summary>
public enum SensorKind { Temperature, Fan, Control, Flow, Level }

/// <param name="HardwareType">LHM-Hardwaretyp, z. B. Cpu, Memory, Storage, Cooler.</param>
public sealed record SensorInfo(string Id, string Name, string HardwareName, SensorKind Kind, string HardwareType = "")
{
    public string Display => $"{Name}  ({HardwareName})";
}

/// <summary>Ein steuerbarer Lüfterausgang, gepaart mit dem passenden Drehzahlsensor.</summary>
public sealed record ControlInfo(string Id, string Name, string HardwareName, string? FanSensorId)
{
    public string Display => $"{Name}  ({HardwareName})";
}

/// <summary>Lesezugriff auf Messwerte (Hardware selbst oder ein Schnappschuss der Regelschleife).</summary>
public interface ISensorValues
{
    float? GetValue(string sensorId);
}

public interface IHardwareBackend : ISensorValues, IDisposable
{
    IReadOnlyList<SensorInfo> Sensors { get; }
    IReadOnlyList<ControlInfo> Controls { get; }
    void Open();
    void Update();
    /// <summary>Setzt den Ausgang auf Software-Steuerung mit dem angegebenen Prozentwert.</summary>
    void SetControl(string controlId, float percent);
    /// <summary>Gibt den Ausgang an das BIOS / die Firmware zurück.</summary>
    void ResetControl(string controlId);
    void ResetAll();
}

using LibreHardwareMonitor.Hardware;

namespace LuefterPilot.Core.Hardware;

/// <summary>
/// Zugriff auf Sensoren und Lüfter über LibreHardwareMonitorLib.
/// Deckt u. a. Nuvoton/ITE Super-I/O-Chips auf ASUS-Boards, den ASUS-EC
/// (z. B. "Water In", "T_Sensor"), CPU/GPU und Aquacomputer-Controller ab.
/// Benötigt Administratorrechte.
/// </summary>
public sealed class LhmBackend : IHardwareBackend
{
    private readonly Computer _computer = new()
    {
        IsCpuEnabled = true,
        IsGpuEnabled = true,
        IsMotherboardEnabled = true,
        IsControllerEnabled = true,
        IsStorageEnabled = true,
        IsMemoryEnabled = true, // RAM-Temperaturen (SPD-Sensoren der DIMMs)
    };

    private readonly Dictionary<string, ISensor> _sensors = new();
    private readonly HashSet<string> _touched = new();
    private List<SensorInfo> _sensorInfos = new();
    private List<ControlInfo> _controlInfos = new();
    private bool _open;

    public IReadOnlyList<SensorInfo> Sensors => _sensorInfos;
    public IReadOnlyList<ControlInfo> Controls => _controlInfos;

    public void Open()
    {
        _computer.Open();
        _open = true;
        Update();
        Rebuild();
    }

    public void Update()
    {
        foreach (var hw in _computer.Hardware)
            UpdateRecursive(hw);
    }

    private static void UpdateRecursive(IHardware hw)
    {
        hw.Update();
        foreach (var sub in hw.SubHardware)
            UpdateRecursive(sub);
    }

    private static IEnumerable<IHardware> All(IEnumerable<IHardware> list)
    {
        foreach (var hw in list)
        {
            yield return hw;
            foreach (var sub in All(hw.SubHardware))
                yield return sub;
        }
    }

    private void Rebuild()
    {
        _sensors.Clear();
        var infos = new List<SensorInfo>();
        var controls = new List<ControlInfo>();

        foreach (var hw in All(_computer.Hardware))
        {
            foreach (var s in hw.Sensors)
            {
                SensorKind? kind = s.SensorType switch
                {
                    SensorType.Temperature => SensorKind.Temperature,
                    SensorType.Fan => SensorKind.Fan,
                    SensorType.Control => SensorKind.Control,
                    SensorType.Flow => SensorKind.Flow,
                    SensorType.Level => SensorKind.Level,
                    _ => null,
                };
                if (kind is null) continue;
                var id = s.Identifier.ToString();
                _sensors[id] = s;
                infos.Add(new SensorInfo(id, s.Name, hw.Name, kind.Value, hw.HardwareType.ToString()));
            }

            foreach (var c in hw.Sensors.Where(s => s.SensorType == SensorType.Control && s.Control != null))
            {
                // Super-I/O: Control #n gehört zu Fan #n (gleicher Index, gleicher Chip).
                var fan = hw.Sensors.FirstOrDefault(f => f.SensorType == SensorType.Fan && f.Index == c.Index);
                controls.Add(new ControlInfo(c.Identifier.ToString(), c.Name, hw.Name, fan?.Identifier.ToString()));
            }
        }

        _sensorInfos = infos;
        _controlInfos = controls;
    }

    public float? GetValue(string sensorId) =>
        _sensors.TryGetValue(sensorId, out var s) ? s.Value : null;

    public void SetControl(string controlId, float percent)
    {
        if (!_sensors.TryGetValue(controlId, out var s) || s.Control is not { } c) return;
        c.SetSoftware(Math.Clamp(percent, c.MinSoftwareValue, c.MaxSoftwareValue));
        _touched.Add(controlId);
    }

    public void ResetControl(string controlId)
    {
        if (_sensors.TryGetValue(controlId, out var s) && s.Control is { } c)
            c.SetDefault();
        _touched.Remove(controlId);
    }

    public void ResetAll()
    {
        foreach (var id in _touched.ToList())
        {
            try { ResetControl(id); } catch { /* weiter mit den anderen */ }
        }
    }

    public void Dispose()
    {
        if (!_open) return;
        ResetAll();
        _computer.Close();
        _open = false;
    }
}

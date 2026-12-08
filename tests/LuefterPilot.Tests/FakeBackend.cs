using LuefterPilot.Core.Hardware;

namespace LuefterPilot.Tests;

internal sealed class FakeBackend : IHardwareBackend
{
    public Dictionary<string, float?> Values { get; } = new();
    public Dictionary<string, float> Set { get; } = new();
    public HashSet<string> ResetCalls { get; } = new();

    public IReadOnlyList<SensorInfo> Sensors { get; set; } = new List<SensorInfo>();
    public IReadOnlyList<ControlInfo> Controls { get; set; } = new List<ControlInfo>();
    public void Open() { }
    public void Update() { }
    public float? GetValue(string sensorId) => Values.TryGetValue(sensorId, out var v) ? v : null;
    public void SetControl(string controlId, float percent) { Set[controlId] = percent; ResetCalls.Remove(controlId); }
    public void ResetControl(string controlId) { Set.Remove(controlId); ResetCalls.Add(controlId); }
    public void ResetAll() { foreach (var k in Set.Keys.ToList()) ResetControl(k); }
    public void Dispose() => ResetAll();
}

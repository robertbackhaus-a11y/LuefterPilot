using LuefterPilot.Core.Hardware;

namespace LuefterPilot.ViewModels;

public sealed class SensorViewModel : ObservableObject
{
    private string _valueText = "–";

    public SensorViewModel(SensorInfo info) => Info = info;

    public SensorInfo Info { get; }
    public string Name => Info.Name;
    public string HardwareName => Info.HardwareName;
    public string Id => Info.Id;
    public string KindText => Info.Kind switch
    {
        SensorKind.Temperature => "Temperatur",
        SensorKind.Fan => "Drehzahl",
        SensorKind.Flow => "Durchfluss",
        SensorKind.Level => "Pegel / Qualität",
        _ => "Steuerung",
    };

    public string ValueText { get => _valueText; private set => SetField(ref _valueText, value); }

    public void Refresh(IHardwareBackend hw)
    {
        var v = hw.GetValue(Info.Id);
        ValueText = v is null ? "–" : Info.Kind switch
        {
            SensorKind.Temperature => $"{v:0.0} °C",
            SensorKind.Fan => $"{v:0} U/min",
            SensorKind.Flow => $"{v:0.0} L/h",
            _ => $"{v:0} %",
        };
    }
}

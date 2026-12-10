using System;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using LuefterPilot.Core.Engine;
using LuefterPilot.Core.Hardware;
using LuefterPilot.Core.Models;

namespace LuefterPilot.ViewModels;

public sealed class FanViewModel : ObservableObject
{
    private readonly MainViewModel _owner;
    private string _rpmText = "–";
    private string _outputText = "–";
    private string _statusText = "";
    private Brush _statusBrush = Brushes.Gray;

    public FanViewModel(MainViewModel owner, FanConfig config, ControlInfo? info)
    {
        _owner = owner;
        Config = config;
        Info = info;
        TestCommand = new RelayCommand(() => _owner.TestFan(this), () => Info is not null);
    }

    public RelayCommand TestCommand { get; }

    public FanConfig Config { get; }
    public ControlInfo? Info { get; }

    private void Update(Action apply, [CallerMemberName] string? name = null)
    {
        apply();
        OnPropertyChanged(name);
        _owner.MarkChanged();
    }

    public string Name { get => Config.Name; set => Update(() => Config.Name = value); }
    public bool Enabled { get => Config.Enabled; set => Update(() => Config.Enabled = value); }
    public string? CurveId { get => Config.CurveId; set => Update(() => Config.CurveId = value); }

    public bool IsManual
    {
        get => Config.Mode == FanMode.Manual;
        set
        {
            Update(() => Config.Mode = value ? FanMode.Manual : FanMode.Curve);
            OnPropertyChanged(nameof(IsCurve));
        }
    }

    public bool IsCurve
    {
        get => !IsManual;
        set => IsManual = !value;
    }

    public double ManualPercent
    {
        get => Config.ManualPercent;
        set => Update(() => Config.ManualPercent = Math.Round(Math.Clamp(value, 0, 100)));
    }
    public double MinPercent { get => Config.MinPercent; set => Update(() => Config.MinPercent = Math.Clamp(value, 0, 100)); }
    public double MaxPercent { get => Config.MaxPercent; set => Update(() => Config.MaxPercent = Math.Clamp(value, 0, 100)); }
    public double StartPercent { get => Config.StartPercent; set => Update(() => Config.StartPercent = Math.Clamp(value, 0, 100)); }
    public double StepUpPerSecond { get => Config.StepUpPerSecond; set => Update(() => Config.StepUpPerSecond = Math.Max(0, value)); }
    public double StepDownPerSecond { get => Config.StepDownPerSecond; set => Update(() => Config.StepDownPerSecond = Math.Max(0, value)); }
    public bool AllowStop { get => Config.AllowStop; set => Update(() => Config.AllowStop = value); }

    public string HardwareText => Info?.Display ?? "Ausgang nicht gefunden";

    public string RpmText { get => _rpmText; private set => SetField(ref _rpmText, value); }
    public string OutputText { get => _outputText; private set => SetField(ref _outputText, value); }
    public string StatusText { get => _statusText; private set => SetField(ref _statusText, value); }
    public Brush StatusBrush { get => _statusBrush; private set => SetField(ref _statusBrush, value); }

    public void Refresh(EngineStatus hw)
    {
        var rpm = Info?.FanSensorId is { } fid ? hw.GetValue(fid) : null;
        RpmText = rpm is null ? "– U/min" : $"{rpm:0} U/min";

        var output = hw.GetValue(Config.ControlId);
        OutputText = output is null ? "– %" : $"{output:0} %";

        var state = hw.GetFan(Config.ControlId);
        if (Info is null)
        {
            StatusText = "Hardware nicht vorhanden";
            StatusBrush = Brushes.Gray;
        }
        else if (state is { Testing: true })
        {
            StatusText = "TEST: 100 % für ein paar Sekunden";
            StatusBrush = Brushes.DarkOrange;
        }
        else if (state is { Failsafe: true })
        {
            StatusText = "FAILSAFE: Sensor fehlt, Lüfter auf 100 %";
            StatusBrush = Brushes.Red;
        }
        else if (state?.Output is { } o)
        {
            StatusText = state.Target is { } t && Math.Abs(t - o) > 0.5
                ? $"LüfterPilot · Ziel {t:0} %"
                : "LüfterPilot steuert";
            StatusBrush = Brushes.SeaGreen;
        }
        else
        {
            StatusText = hw.Paused ? "Pausiert: BIOS steuert" : "BIOS steuert";
            StatusBrush = Brushes.Gray;
        }
    }
}

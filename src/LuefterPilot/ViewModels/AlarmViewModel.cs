using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using LuefterPilot.Core.Hardware;
using LuefterPilot.Core.Models;

namespace LuefterPilot.ViewModels;

public sealed class AlarmViewModel : ObservableObject
{
    private readonly MainViewModel _owner;

    public AlarmViewModel(MainViewModel owner, AlarmRule rule)
    {
        _owner = owner;
        Rule = rule;
        RemoveCommand = new RelayCommand(() => _owner.RemoveAlarm(this));
    }

    public AlarmRule Rule { get; }
    public RelayCommand RemoveCommand { get; }

    public static IReadOnlyList<KeyValuePair<bool, string>> DirectionOptions { get; } = new[]
    {
        new KeyValuePair<bool, string>(true, "mindestens"),
        new KeyValuePair<bool, string>(false, "höchstens"),
    };

    private void Update(Action apply, [CallerMemberName] string? name = null)
    {
        apply();
        OnPropertyChanged(name);
        _owner.MarkChanged();
    }

    public string? SensorId
    {
        get => Rule.SensorId;
        set { Update(() => Rule.SensorId = value); OnPropertyChanged(nameof(Unit)); }
    }

    /// <summary>Einheit des Grenzwerts passend zum gewählten Sensor.</summary>
    public string Unit => _owner.AlarmSensors.FirstOrDefault(s => s.Id == SensorId)?.Kind switch
    {
        SensorKind.Temperature => "°C",
        SensorKind.Flow => "L/h",
        SensorKind.Fan => "U/min",
        SensorKind.Level => "%",
        _ => "",
    };
    public bool Above { get => Rule.Above; set => Update(() => Rule.Above = value); }
    public double Threshold { get => Rule.Threshold; set => Update(() => Rule.Threshold = value); }
    public double DelaySeconds { get => Rule.DelaySeconds; set => Update(() => Rule.DelaySeconds = Math.Max(0, value)); }
    public bool TriggerWhenMissing { get => Rule.TriggerWhenMissing; set => Update(() => Rule.TriggerWhenMissing = value); }
}

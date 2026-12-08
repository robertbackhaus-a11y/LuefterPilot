using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Runtime.CompilerServices;
using LuefterPilot.Core.Hardware;
using LuefterPilot.Core.Models;

namespace LuefterPilot.ViewModels;

public sealed class MixSourceItem : ObservableObject
{
    private readonly CurveViewModel _owner;
    private bool _isChecked;

    public MixSourceItem(CurveViewModel owner, string id, string name, bool isChecked)
    {
        _owner = owner;
        Id = id;
        Name = name;
        _isChecked = isChecked;
    }

    public string Id { get; }
    public string Name { get; }

    public bool IsChecked
    {
        get => _isChecked;
        set
        {
            if (!SetField(ref _isChecked, value)) return;
            _owner.SetMixSource(Id, value);
        }
    }
}

public sealed class CurveViewModel : ObservableObject
{
    private readonly MainViewModel _owner;
    private double? _liveInput;
    private int _revision;
    private string _outputText = "";
    private string _fansText = "";

    public CurveViewModel(MainViewModel owner, CurveConfig config)
    {
        _owner = owner;
        Config = config;
        EditCommand = new RelayCommand(() => _owner.EditCurve(this));
    }

    /// <summary>Übersicht: Kurve im Tab „Kurven“ öffnen.</summary>
    public RelayCommand EditCommand { get; }

    public CurveConfig Config { get; }
    public string Id => Config.Id;

    public static IReadOnlyList<KeyValuePair<CurveKind, string>> KindOptions { get; } = new[]
    {
        new KeyValuePair<CurveKind, string>(CurveKind.Graph, "Kurve (Stützpunkte)"),
        new KeyValuePair<CurveKind, string>(CurveKind.Linear, "Linear (von/bis)"),
        new KeyValuePair<CurveKind, string>(CurveKind.Difference, "Differenz (Sensor A − Sensor B)"),
        new KeyValuePair<CurveKind, string>(CurveKind.Mix, "Mix aus Kurven"),
        new KeyValuePair<CurveKind, string>(CurveKind.Fixed, "Fester Wert"),
    };

    public static IReadOnlyList<KeyValuePair<MixMode, string>> MixModeOptions { get; } = new[]
    {
        new KeyValuePair<MixMode, string>(MixMode.Max, "Maximum"),
        new KeyValuePair<MixMode, string>(MixMode.Average, "Mittelwert"),
        new KeyValuePair<MixMode, string>(MixMode.Min, "Minimum"),
    };

    public static IReadOnlyList<KeyValuePair<string, string>> AutoSensorOptions { get; } = new[]
    {
        new KeyValuePair<string, string>("", "aus (Sensor selbst wählen)"),
        new KeyValuePair<string, string>("Memory", "alle RAM-Module (höchster Wert)"),
        new KeyValuePair<string, string>("Storage", "alle SSDs / M.2 (höchster Wert)"),
    };

    private void Update(Action apply, [CallerMemberName] string? name = null)
    {
        apply();
        OnPropertyChanged(name);
        Revision++; // Vorschau in der Übersicht neu zeichnen
        _owner.MarkChanged();
    }

    public string Name { get => Config.Name; set => Update(() => Config.Name = value); }

    public CurveKind Kind
    {
        get => Config.Kind;
        set
        {
            Update(() => Config.Kind = value);
            foreach (var n in new[] { nameof(IsGraphLike), nameof(IsLinear), nameof(IsFixed), nameof(IsMix), nameof(IsDifference), nameof(HasSensor), nameof(CanAutoSensor), nameof(ShowSensorPicker), nameof(HasPreview) })
                OnPropertyChanged(n);
            if (value == CurveKind.Mix) _owner.RefreshMixSources(this);
        }
    }

    public bool IsGraphLike => Kind is CurveKind.Graph or CurveKind.Difference;
    /// <summary>Übersicht zeigt ein Kurvenbild (Stützpunkte, Differenz oder Linear).</summary>
    public bool HasPreview => IsGraphLike || IsLinear;
    public bool IsLinear => Kind == CurveKind.Linear;
    public bool IsFixed => Kind == CurveKind.Fixed;
    public bool IsMix => Kind == CurveKind.Mix;
    public bool IsDifference => Kind == CurveKind.Difference;
    public bool HasSensor => Kind is not (CurveKind.Fixed or CurveKind.Mix);

    public string? SensorId { get => Config.SensorId; set => Update(() => Config.SensorId = value); }

    public bool CanAutoSensor => Kind is CurveKind.Graph or CurveKind.Linear;
    public bool ShowSensorPicker => HasSensor && !(CanAutoSensor && IsAuto);
    public bool IsAuto => !string.IsNullOrEmpty(Config.AutoSensorType);

    public string AutoSensorType
    {
        get => Config.AutoSensorType ?? "";
        set
        {
            Update(() => Config.AutoSensorType = string.IsNullOrEmpty(value) ? null : value);
            if (string.IsNullOrEmpty(value)) Config.ExtraSensorIds.Clear();
            _owner.ResolveAutoSensors();
            OnPropertyChanged(nameof(IsAuto));
            OnPropertyChanged(nameof(ShowSensorPicker));
            OnPropertyChanged(nameof(SensorId));
            OnPropertyChanged(nameof(AutoSensorText));
        }
    }

    public string AutoSensorText => !IsAuto ? ""
        : Config.SensorId is null ? "Keine passenden Sensoren gefunden."
        : $"{1 + Config.ExtraSensorIds.Count} Sensor(en) gefunden, der höchste Wert zählt.";
    public string? SensorId2 { get => Config.SensorId2; set => Update(() => Config.SensorId2 = value); }
    public double Hysteresis { get => Config.Hysteresis; set => Update(() => Config.Hysteresis = Math.Max(0, value)); }
    public double FixedPercent { get => Config.FixedPercent; set => Update(() => Config.FixedPercent = Math.Clamp(value, 0, 100)); }
    public double MinTemp { get => Config.MinTemp; set => Update(() => Config.MinTemp = value); }
    public double MaxTemp { get => Config.MaxTemp; set => Update(() => Config.MaxTemp = value); }
    public double MinPercent { get => Config.MinPercent; set => Update(() => Config.MinPercent = Math.Clamp(value, 0, 100)); }
    public double MaxPercent { get => Config.MaxPercent; set => Update(() => Config.MaxPercent = Math.Clamp(value, 0, 100)); }
    public MixMode MixMode { get => Config.MixMode; set => Update(() => Config.MixMode = value); }

    public double EditorMinTemp
    {
        get => Config.EditorMinTemp;
        set => Update(() => Config.EditorMinTemp = Math.Min(value, Config.EditorMaxTemp - 5));
    }

    public double EditorMaxTemp
    {
        get => Config.EditorMaxTemp;
        set => Update(() => Config.EditorMaxTemp = Math.Max(value, Config.EditorMinTemp + 5));
    }

    public ObservableCollection<MixSourceItem> MixSources { get; } = new();

    /// <summary>Wird bei Punktänderungen erhöht, damit der Editor neu zeichnet.</summary>
    public int Revision { get => _revision; private set => SetField(ref _revision, value); }

    public double? LiveInput { get => _liveInput; private set { if (SetField(ref _liveInput, value)) OnPropertyChanged(nameof(LiveText)); } }

    public string LiveText => IsFixed ? $"{FixedPercent:0} %"
        : IsMix ? "Mix"
        : LiveInput is { } v ? $"{v:0.0} °C" : "kein Sensor";

    /// <summary>Übersicht: aktueller Ausgangswert der Kurve.</summary>
    public string OutputText { get => _outputText; private set => SetField(ref _outputText, value); }
    /// <summary>Übersicht: welche Lüfter diese Kurve nutzen.</summary>
    public string FansText { get => _fansText; private set => SetField(ref _fansText, value); }

    internal void RefreshOverview(double? output, IEnumerable<FanViewModel> fans)
    {
        var input = IsFixed || IsMix ? "" : LiveInput is { } v ? $"{v:0.0} °C" : "Sensor fehlt";
        var result = output is { } o ? $"{o:0} %" : "100 % (Sicherheit)";
        OutputText = input.Length > 0 ? $"{input} → {result}" : result;

        var names = fans.Where(f => f.Enabled && f.IsCurve && f.CurveId == Id).Select(f => f.Name).ToList();
        FansText = names.Count == 0 ? "steuert keinen Lüfter" : "steuert: " + string.Join(", ", names);
    }

    public void NotifyPointsChanged()
    {
        Revision++;
        _owner.MarkChanged();
    }

    internal void SetMixSource(string id, bool on)
    {
        Config.SourceCurveIds.Remove(id);
        if (on) Config.SourceCurveIds.Add(id);
        _owner.MarkChanged();
    }

    internal void RebuildMixSources(IEnumerable<CurveViewModel> all)
    {
        MixSources.Clear();
        foreach (var c in all.Where(c => c != this))
            MixSources.Add(new MixSourceItem(this, c.Id, c.Name, Config.SourceCurveIds.Contains(c.Id)));
    }

    public void Refresh(IHardwareBackend hw)
    {
        double? input = null;
        if (HasSensor && IsDifference)
        {
            if (Config.SensorId is { } a && hw.GetValue(a) is { } va && Config.SensorId2 is { } b && hw.GetValue(b) is { } vb)
                input = va - vb;
        }
        else if (HasSensor)
        {
            foreach (var id in Core.Curves.CurveEvaluator.InputSensorIds(Config))
                if (hw.GetValue(id) is { } v && float.IsFinite(v) && (input is null || v > input))
                    input = v;
        }
        LiveInput = input;
        OnPropertyChanged(nameof(LiveText));
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Media;
using LuefterPilot.Core.Hardware;
using LuefterPilot.Core.History;
using LuefterPilot.Core.Models;
using LuefterPilot.Core.Overview;

namespace LuefterPilot.ViewModels;

/// <summary>Eine Kachel der Übersicht: aktueller Wert, Verlaufsdiagramm und Min/Ø/Max.</summary>
public sealed class OverviewItemViewModel : ObservableObject
{
    private readonly MainViewModel _owner;
    private readonly AppConfig _config;
    private readonly SensorHistory _history;
    private string _valueText = "–";
    private string _statsText = "";
    private int _revision;

    public OverviewItemViewModel(MainViewModel owner, AppConfig config, SensorHistory history, string slot,
        string title, string unit, int decimals, double minSpan, Color color, IReadOnlyList<SensorInfo> options)
    {
        _owner = owner;
        _config = config;
        _history = history;
        Slot = slot;
        _title = title;
        Unit = unit;
        Decimals = decimals;
        MinSpan = minSpan;
        LineBrush = new SolidColorBrush(color);
        LineBrush.Freeze();
        Options = options;
    }

    public string Slot { get; }
    private readonly string _title;
    /// <summary>GPU-Kachel heißt nur „GPU Hot Spot“, wenn auch wirklich der Hot Spot gewählt ist.</summary>
    public string Title => Slot == OverviewSlots.GpuHotSpot && !IsHotSpotSelected ? "GPU-Temperatur" : _title;

    private bool IsHotSpotSelected => Options.FirstOrDefault(o => o.Id == SensorId) is { } s && IsHotSpot(s);
    public string Unit { get; }
    public int Decimals { get; }
    /// <summary>Kleinster angezeigter Wertebereich der Y-Achse, damit Rauschen nicht wie ein Sprung aussieht.</summary>
    public double MinSpan { get; }
    public Brush LineBrush { get; }
    public IReadOnlyList<SensorInfo> Options { get; }

    public string? SensorId
    {
        get => _config.OverviewSensors.TryGetValue(Slot, out var id) ? id : null;
        set
        {
            if (SensorId == value) return;
            _config.OverviewSensors[Slot] = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Series));
            OnPropertyChanged(nameof(HintText));
            OnPropertyChanged(nameof(HasHint));
            OnPropertyChanged(nameof(Title));
            _owner.MarkChanged();
            Revision++;
        }
    }

    public HistorySeries? Series => SensorId is { } id ? _history.Get(id) : null;

    public string ValueText { get => _valueText; private set => SetField(ref _valueText, value); }
    public string StatsText { get => _statsText; private set => SetField(ref _statsText, value); }
    /// <summary>Wird bei jedem neuen Messwert erhöht, damit das Diagramm neu zeichnet.</summary>
    public int Revision { get => _revision; private set => SetField(ref _revision, value); }

    public string HintText
    {
        get
        {
            if (SensorId is null || Options.All(o => o.Id != SensorId))
                return Options.Count == 0 ? "Kein passender Sensor gefunden." : "Gewählter Sensor ist gerade nicht vorhanden.";
            return "";
        }
    }

    public bool HasHint => HintText.Length > 0;

    private static bool IsHotSpot(SensorInfo s) =>
        s.Name.Contains("Hot Spot", StringComparison.OrdinalIgnoreCase) || s.Name.Contains("Hotspot", StringComparison.OrdinalIgnoreCase);

    private string Format(double v) => v.ToString("F" + Decimals, CultureInfo.CurrentCulture);

    public void Refresh(IHardwareBackend hw, DateTime now, int windowMinutes)
    {
        if (SensorId is not { } id)
        {
            ValueText = "–";
            StatsText = "";
            return;
        }
        var raw = hw.GetValue(id);
        float? value = raw is { } r && float.IsFinite(r) ? r : null;
        _history.Record(id, now, value);

        ValueText = value is { } v ? $"{Format(v)} {Unit}" : "–";
        var stats = _history.Get(id).Stats(now - TimeSpan.FromMinutes(windowMinutes));
        StatsText = stats is { } s
            ? $"Min {Format(s.Min)} · Ø {Format(s.Average)} · Max {Format(s.Max)} {Unit}"
            : "Noch keine Messwerte";
        Revision++;
    }
}

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Media;
using System.Windows.Input;
using LuefterPilot.Core.Config;
using LuefterPilot.Core.Engine;
using LuefterPilot.Core.Hardware;
using LuefterPilot.Core.History;
using LuefterPilot.Core.Models;
using LuefterPilot.Core.Overview;

namespace LuefterPilot.ViewModels;

public sealed class MainViewModel : ObservableObject
{
    private readonly AppConfig _config;
    private readonly IHardwareBackend _hw;
    private readonly EngineHost _engine;
    private EngineStatus _status = EngineStatus.Empty;
    private readonly Action _scheduleSave;
    private CurveViewModel? _selectedCurve;
    private string _errorText = "";
    private int _selectedTabIndex;
    private readonly SensorHistory _history = new();

    public MainViewModel(AppConfig config, IHardwareBackend hw, EngineHost engine, Action scheduleSave)
    {
        _config = config;
        _hw = hw;
        _engine = engine;
        _scheduleSave = scheduleSave;

        var controls = hw.Controls.ToDictionary(c => c.Id);
        foreach (var f in config.Fans)
            Fans.Add(new FanViewModel(this, f, controls.GetValueOrDefault(f.ControlId)));
        foreach (var c in config.Curves)
            Curves.Add(new CurveViewModel(this, c));
        foreach (var s in hw.Sensors.OrderBy(s => s.HardwareName).ThenBy(s => s.Kind).ThenBy(s => s.Name))
            Sensors.Add(new SensorViewModel(s));

        AlarmSensors = hw.Sensors.Where(s => s.Kind is SensorKind.Temperature or SensorKind.Flow or SensorKind.Fan or SensorKind.Level)
            .OrderBy(s => s.HardwareName).ThenBy(s => s.Name).ToList();
        foreach (var a in config.Alarms)
            Alarms.Add(new AlarmViewModel(this, a));
        AddAlarmCommand = new RelayCommand(AddAlarm);

        TemperatureSensors = hw.Sensors.Where(s => s.Kind == SensorKind.Temperature)
            .OrderBy(s => s.HardwareName).ThenBy(s => s.Name).ToList();

        AddCurveCommand = new RelayCommand(AddCurve);
        RemoveCurveCommand = new RelayCommand(RemoveCurve, () => SelectedCurve is not null);
        SelectedCurve = Curves.FirstOrDefault();

        List<SensorInfo> Options(string slot) => hw.Sensors.Where(s => s.Kind == OverviewSlots.KindOf(slot))
            .OrderBy(s => s.HardwareName).ThenBy(s => s.Name).ToList();
        OverviewItem(OverviewSlots.Flow, "Durchfluss", "L/h", 1, 20, Color.FromRgb(0x38, 0xBD, 0xF8));
        OverviewItem(OverviewSlots.WaterTemperature, "Wassertemperatur", "°C", 1, 2, Color.FromRgb(0x34, 0xD3, 0x99));
        OverviewItem(OverviewSlots.WaterQuality, "Wasserqualität", "%", 0, 5, Color.FromRgb(0xA7, 0x8B, 0xFA));
        OverviewItem(OverviewSlots.GpuHotSpot, "GPU Hot Spot", "°C", 0, 10, Color.FromRgb(0xF4, 0x72, 0xB6));
        OverviewItem(OverviewSlots.CpuCore, "CPU-Kerntemperatur", "°C", 0, 10, Color.FromRgb(0xF5, 0x9E, 0x0B));

        void OverviewItem(string slot, string title, string unit, int decimals, double minSpan, Color color) =>
            OverviewItems.Add(new OverviewItemViewModel(this, config, _history, slot, title, unit, decimals, minSpan, color, Options(slot)));
    }

    // ---- Übersicht ----
    public ObservableCollection<OverviewItemViewModel> OverviewItems { get; } = new();

    public static IReadOnlyList<KeyValuePair<int, string>> HistoryWindowOptions { get; } = new[]
    {
        new KeyValuePair<int, string>(5, "5 min"),
        new KeyValuePair<int, string>(15, "15 min"),
        new KeyValuePair<int, string>(30, "30 min"),
        new KeyValuePair<int, string>(60, "1 h"),
        new KeyValuePair<int, string>(180, "3 h"),
        new KeyValuePair<int, string>(720, "12 h"),
        new KeyValuePair<int, string>(1440, "24 h"),
    };

    /// <summary>Angezeigter Zeitraum der Verlaufsdiagramme.</summary>
    public int HistoryMinutes
    {
        get => _config.HistoryMinutes;
        set
        {
            _config.HistoryMinutes = Math.Clamp(value, 1, 1440);
            OnPropertyChanged();
            MarkChanged();
        }
    }

    /// <summary>0 = Übersicht, 1 = Lüfter, 2 = Kurven, 3 = Sensoren, 4 = Einstellungen.</summary>
    public int SelectedTabIndex { get => _selectedTabIndex; set => SetField(ref _selectedTabIndex, value); }

    internal void EditCurve(CurveViewModel curve)
    {
        SelectedCurve = curve;
        SelectedTabIndex = 2;
    }

    public ObservableCollection<FanViewModel> Fans { get; } = new();
    public ObservableCollection<CurveViewModel> Curves { get; } = new();
    public ObservableCollection<SensorViewModel> Sensors { get; } = new();
    public IReadOnlyList<SensorInfo> TemperatureSensors { get; }
    public ObservableCollection<AlarmViewModel> Alarms { get; } = new();
    /// <summary>Für Not-Aus: Temperatur, Durchfluss (z. B. high flow NEXT) und Drehzahl (Pumpe).</summary>
    public IReadOnlyList<SensorInfo> AlarmSensors { get; }
    public ICommand AddAlarmCommand { get; }

    public ICommand AddCurveCommand { get; }
    public ICommand RemoveCurveCommand { get; }

    public CurveViewModel? SelectedCurve
    {
        get => _selectedCurve;
        set
        {
            if (!SetField(ref _selectedCurve, value)) return;
            OnPropertyChanged(nameof(HasSelectedCurve));
            if (value is not null) RefreshMixSources(value);
        }
    }

    public bool HasSelectedCurve => SelectedCurve is not null;

    public bool Paused
    {
        get => _engine.Paused;
        set
        {
            _engine.Invoke(e => e.SetPaused(value));
            OnPropertyChanged();
            OnPropertyChanged(nameof(StatusText));
        }
    }

    public string ErrorText
    {
        get => _errorText;
        set { if (SetField(ref _errorText, value)) OnPropertyChanged(nameof(StatusText)); }
    }

    public string StatusText
    {
        get
        {
            if (!string.IsNullOrEmpty(ErrorText)) return ErrorText;
            if (_status.EmergencyActive) return _status.EmergencyText + " → gesteuerte Lüfter auf 100 %";
            if (_status.AlarmActive) return _status.AlarmText + " → gesteuerte Lüfter auf 100 %";
            if (Paused) return "Pausiert: alle Lüfter gehören dem BIOS";
            var active = _config.Fans.Count(f => f.Enabled && (f.Mode == FanMode.Manual || f.CurveId is not null));
            return $"{active} von {_config.Fans.Count} Lüfterausgängen gesteuert";
        }
    }

    // ---- Einstellungen ----
    public int UpdateIntervalMs
    {
        get => _config.UpdateIntervalMs;
        set { _config.UpdateIntervalMs = Math.Clamp(value, 250, 10000); OnPropertyChanged(); MarkChanged(); }
    }

    public bool MinimizeToTray
    {
        get => _config.MinimizeToTray;
        set { _config.MinimizeToTray = value; OnPropertyChanged(); MarkChanged(); }
    }

    public bool StartMinimized
    {
        get => _config.StartMinimized;
        set { _config.StartMinimized = value; OnPropertyChanged(); MarkChanged(); }
    }

    public bool AutoStartEnabled
    {
        get => AutoStart.IsEnabled();
        set
        {
            try { AutoStart.Set(value); ErrorText = ""; }
            catch (Exception ex) { ErrorText = "Autostart: " + ex.Message; }
            OnPropertyChanged();
            OnPropertyChanged(nameof(AutoStartInfo));
        }
    }

    /// <summary>Welche EXE der Autostart startet, mit Hinweis, wenn es nicht diese ist.</summary>
    public string AutoStartInfo
    {
        get
        {
            string? path;
            try { path = AutoStart.RegisteredPath(); }
            catch { return ""; }
            if (path is null) return "";
            var current = Environment.ProcessPath;
            return current is not null && !string.Equals(path, current, StringComparison.OrdinalIgnoreCase)
                ? $"Autostart startet {path}, nicht diese EXE ({current}). Haken aus- und wieder einschalten, um auf diese EXE umzustellen."
                : $"Autostart startet {path}";
        }
    }

    public string ConfigPath => ConfigStore.DefaultPath;

    internal void MarkChanged()
    {
        OnPropertyChanged(nameof(StatusText));
        _scheduleSave();
    }

    internal void RefreshMixSources(CurveViewModel curve) => curve.RebuildMixSources(Curves);

    private void AddCurve()
    {
        var cfg = new CurveConfig { Name = $"Kurve {Curves.Count + 1}", SensorId = TemperatureSensors.FirstOrDefault()?.Id };
        _config.Curves.Add(cfg);
        var vm = new CurveViewModel(this, cfg);
        Curves.Add(vm);
        SelectedCurve = vm;
        MarkChanged();
    }

    private void RemoveCurve()
    {
        if (SelectedCurve is not { } c) return;
        _config.Curves.Remove(c.Config);
        Curves.Remove(c);
        foreach (var other in _config.Curves) other.SourceCurveIds.Remove(c.Id);
        foreach (var f in Fans.Where(f => f.CurveId == c.Id)) f.CurveId = null;
        SelectedCurve = Curves.FirstOrDefault();
        MarkChanged();
    }

    private void AddAlarm()
    {
        var rule = new AlarmRule { SensorId = AlarmSensors.FirstOrDefault()?.Id, Threshold = 45 };
        _config.Alarms.Add(rule);
        Alarms.Add(new AlarmViewModel(this, rule));
        MarkChanged();
    }

    internal void ResolveAutoSensors()
    {
        ConfigStore.ResolveAutoSensors(_config, _hw);
        MarkChanged(); // aufgelöste Sensoren auch an die Regelschleife geben
    }

    internal void TestFan(FanViewModel fan)
    {
        var id = fan.Config.ControlId;
        _engine.Invoke(e => e.StartTest(id));
    }

    internal void RemoveAlarm(AlarmViewModel alarm)
    {
        _config.Alarms.Remove(alarm.Rule);
        Alarms.Remove(alarm);
        MarkChanged();
    }

    /// <summary>Not-Aus-Regel oder feste Notbremse aktiv (rote Kopfzeile).</summary>
    public bool AlarmActive => _status.AlarmActive || _status.EmergencyActive;

    /// <summary>Anzeige aus dem Schnappschuss der Regelschleife aktualisieren (UI-Thread).</summary>
    public void Refresh(EngineStatus status)
    {
        _status = status;
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(AlarmActive));
        if (status.Paused != _lastPaused)
        {
            _lastPaused = status.Paused;
            OnPropertyChanged(nameof(Paused)); // z. B. Pause nach wiederholten Fehlern
        }
        foreach (var f in Fans) f.Refresh(status);
        foreach (var c in Curves)
        {
            c.Refresh(status);
            c.RefreshOverview(status.GetCurveOutput(c.Id), Fans);
        }
        foreach (var s in Sensors) s.Refresh(status);
        // Verlauf immer aufzeichnen, auch wenn das Fenster im Infobereich liegt.
        var now = DateTime.Now;
        foreach (var o in OverviewItems) o.Refresh(status, now, HistoryMinutes);
    }

    private bool _lastPaused;

    /// <summary>Kurztext für den Tray-Tooltip.</summary>
    public string TrayText()
    {
        if (Paused) return "LüfterPilot – pausiert";
        var parts = Curves.Where(c => c.LiveInput is not null).Take(2).Select(c => $"{c.Name}: {c.LiveInput:0.0}°C");
        return "LüfterPilot – " + string.Join(", ", parts);
    }
}

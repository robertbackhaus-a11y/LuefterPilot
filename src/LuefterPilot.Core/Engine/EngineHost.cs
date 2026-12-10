using System.Diagnostics;
using LuefterPilot.Core.Config;
using LuefterPilot.Core.Hardware;
using LuefterPilot.Core.Models;

namespace LuefterPilot.Core.Engine;

/// <summary>Zustand eines Ausgangs zum Zeitpunkt des Schnappschusses.</summary>
public sealed record FanSnapshot(double? Output, double? Target, bool Failsafe, bool Testing);

/// <summary>
/// Unveränderlicher Schnappschuss nach einem Durchlauf der Regelschleife. Die Oberfläche liest
/// nur hieraus und greift nie selbst auf Hardware oder Regelzustand zu.
/// </summary>
public sealed class EngineStatus : ISensorValues
{
    public static readonly EngineStatus Empty = new(
        DateTime.MinValue, new Dictionary<string, float?>(), new Dictionary<string, FanSnapshot>(),
        new Dictionary<string, double?>(), false, null, false, null, false, false, null);

    public EngineStatus(DateTime timeUtc, IReadOnlyDictionary<string, float?> values,
        IReadOnlyDictionary<string, FanSnapshot> fans, IReadOnlyDictionary<string, double?> curveOutputs,
        bool alarmActive, string? alarmText, bool paused, string? error, bool pausedByErrors,
        bool emergencyActive, string? emergencyText)
    {
        EmergencyActive = emergencyActive;
        EmergencyText = emergencyText;
        TimeUtc = timeUtc;
        Values = values;
        Fans = fans;
        CurveOutputs = curveOutputs;
        AlarmActive = alarmActive;
        AlarmText = alarmText;
        Paused = paused;
        Error = error;
        PausedByErrors = pausedByErrors;
    }

    /// <summary>Zeitpunkt des Durchlaufs (UTC), <see cref="DateTime.MinValue"/> = noch keiner.</summary>
    public DateTime TimeUtc { get; }
    public IReadOnlyDictionary<string, float?> Values { get; }
    public IReadOnlyDictionary<string, FanSnapshot> Fans { get; }
    public IReadOnlyDictionary<string, double?> CurveOutputs { get; }
    public bool AlarmActive { get; }
    /// <summary>Feste Notbremse (SafetyLimits) aktiv.</summary>
    public bool EmergencyActive { get; }
    public string? EmergencyText { get; }
    public string? AlarmText { get; }
    public bool Paused { get; }
    /// <summary>Fehlermeldung des Durchlaufs, null = fehlerfrei.</summary>
    public string? Error { get; }
    /// <summary>In diesem Durchlauf wegen wiederholter Fehler pausiert (BIOS übernimmt).</summary>
    public bool PausedByErrors { get; }

    public float? GetValue(string sensorId) => Values.TryGetValue(sensorId, out var v) ? v : null;
    public FanSnapshot? GetFan(string controlId) => Fans.TryGetValue(controlId, out var f) ? f : null;
    public double? GetCurveOutput(string curveId) => CurveOutputs.TryGetValue(curveId, out var v) ? v : null;
}

/// <summary>
/// Führt die Regelschleife auf einem eigenen Thread aus, unabhängig von der Oberfläche: Ein
/// hängendes oder beschäftigtes Fenster hält die Lüfterregelung nicht mehr an, und das Lesen
/// der Sensoren (SMART, SPD, USB) lässt die Oberfläche nicht ruckeln.
///
/// Der Thread arbeitet auf einer eigenen Kopie der Konfiguration (<see cref="UpdateConfig"/>)
/// und veröffentlicht nach jedem Durchlauf einen <see cref="EngineStatus"/>. Alle Zugriffe auf
/// die <see cref="FanEngine"/> laufen unter einer Sperre (<see cref="Invoke"/>).
/// </summary>
public sealed class EngineHost : IDisposable
{
    /// <summary>So viele Fehler hintereinander, dann übernimmt das BIOS (Pause).</summary>
    public const int MaxConsecutiveErrors = 3;

    private readonly IHardwareBackend _hw;
    private readonly FanEngine _engine;
    private readonly object _gate = new();
    private readonly ManualResetEvent _stop = new(false);
    private readonly AutoResetEvent _wake = new(false);
    private Thread? _thread;
    private AppConfig? _pending;
    private volatile EngineStatus _status = EngineStatus.Empty;
    private volatile bool _stopped;
    private int _errorCount;

    public EngineHost(IHardwareBackend hw, AppConfig config)
    {
        _hw = hw;
        _engine = new FanEngine(hw, ConfigStore.Clone(config));
    }

    /// <summary>Letzter Schnappschuss (threadsicher).</summary>
    public EngineStatus Status => _status;

    public bool Paused => _engine.Paused;

    /// <summary>Nach jedem Durchlauf, auf dem Regel-Thread.</summary>
    public event Action<EngineStatus>? Ticked;

    public void Start()
    {
        if (_thread is not null) return;
        _thread = new Thread(Run)
        {
            Name = "LuefterPilot-Regelung",
            IsBackground = true,
            Priority = ThreadPriority.AboveNormal,
        };
        _thread.Start();
    }

    /// <summary>Übernimmt eine Kopie der Konfiguration ab dem nächsten Durchlauf.</summary>
    public void UpdateConfig(AppConfig config) => Interlocked.Exchange(ref _pending, ConfigStore.Clone(config));

    /// <summary>Führt eine Aktion unter der Sperre aus (Pause, Test) und stößt sofort einen Durchlauf an.</summary>
    public void Invoke(Action<FanEngine> action)
    {
        lock (_gate)
        {
            if (_stopped) return;
            action(_engine);
        }
        _wake.Set();
    }

    private void Run()
    {
        var clock = Stopwatch.StartNew();
        while (!_stopped)
        {
            var elapsed = clock.Elapsed;
            clock.Restart();
            try { TickOnce(elapsed); }
            catch { /* darf den Regel-Thread nie beenden; die Oberfläche meldet ausbleibende Durchläufe */ }
            // Nur dieser Thread ersetzt die Konfiguration, darum ist das Lesen hier sicher.
            var interval = Math.Clamp(_engine.Config.UpdateIntervalMs, 250, 10000);
            WaitHandle.WaitAny(new WaitHandle[] { _stop, _wake }, interval);
        }
    }

    /// <summary>Ein Durchlauf: Konfiguration übernehmen, regeln, Schnappschuss veröffentlichen.</summary>
    public void TickOnce(TimeSpan elapsed)
    {
        EngineStatus status;
        lock (_gate)
        {
            if (_stopped) return;
            if (Interlocked.Exchange(ref _pending, null) is { } next) _engine.Config = next;

            string? error = null;
            var pausedByErrors = false;
            try
            {
                _engine.Tick(elapsed);
                _errorCount = 0;
            }
            catch (Exception ex)
            {
                // Bei wiederholten Fehlern lieber dem BIOS vertrauen als falsch regeln.
                error = ex.Message;
                if (++_errorCount >= MaxConsecutiveErrors && !_engine.Paused)
                {
                    try { _engine.SetPaused(true); } catch { }
                    pausedByErrors = true;
                }
            }
            status = BuildStatus(error, pausedByErrors);
        }
        _status = status;
        try { Ticked?.Invoke(status); } catch { }
    }

    private EngineStatus BuildStatus(string? error, bool pausedByErrors)
    {
        var values = new Dictionary<string, float?>(_hw.Sensors.Count);
        foreach (var s in _hw.Sensors)
            values[s.Id] = _hw.GetValue(s.Id);
        var fans = new Dictionary<string, FanSnapshot>();
        foreach (var f in _engine.States)
            fans[f.ControlId] = new FanSnapshot(f.Output, f.Target, f.Failsafe, f.Testing);
        return new EngineStatus(DateTime.UtcNow, values, fans,
            new Dictionary<string, double?>(_engine.CurveOutputs),
            _engine.AlarmActive, _engine.AlarmText, _engine.Paused, error, pausedByErrors,
            _engine.EmergencyActive, _engine.EmergencyText);
    }

    /// <summary>
    /// Hält die Regelschleife an und gibt alle Lüfter an das BIOS zurück. Hängt der Regel-Thread
    /// (z. B. in einem Hardwarezugriff), wird nach <paramref name="timeout"/> trotzdem freigegeben.
    /// </summary>
    public void StopAndRelease(TimeSpan timeout)
    {
        _stopped = true;
        try { _stop.Set(); } catch (ObjectDisposedException) { }
        if (_thread is not null && _thread != Thread.CurrentThread) _thread.Join(timeout);

        var locked = Monitor.TryEnter(_gate, timeout);
        try { _engine.ReleaseAll(); }
        catch { }
        finally { if (locked) Monitor.Exit(_gate); }
    }

    public void Dispose()
    {
        StopAndRelease(TimeSpan.FromSeconds(3));
        _wake.Dispose();
        _stop.Dispose();
    }
}

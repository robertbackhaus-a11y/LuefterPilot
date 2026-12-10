using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Security.Principal;
using System.Threading;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using LuefterPilot.Core.Config;
using LuefterPilot.Core.Engine;
using LuefterPilot.Core.Hardware;
using LuefterPilot.Core.Models;
using LuefterPilot.ViewModels;

namespace LuefterPilot;

public partial class App : Application
{
    private Mutex? _mutex;
    private EventWaitHandle? _exitSignal;
    private LhmBackend? _hw;
    private FanEngine? _engine;
    private AppConfig _config = new();
    private MainViewModel? _vm;
    private MainWindow? _window;
    private TrayIcon? _tray;
    private readonly DispatcherTimer _timer = new();
    private readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly Stopwatch _clock = new();
    private readonly object _releaseLock = new();
    private bool _released;
    private bool _exiting;
    private int _errorCount;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Zahlen in deutscher Schreibweise (Komma) in allen Eingabefeldern.
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(CultureInfo.CurrentCulture.IetfLanguageTag)));

        // Befehle für install.ps1/uninstall.ps1: ohne Fenster und Hardwarezugriff, Ergebnis als Exitcode.
        var command = CommandLine.Run(e.Args);
        if (command is not null)
        {
            Shutdown(command.Value);
            return;
        }

        bool firstInstance;
        try { _mutex = new Mutex(true, CommandLine.MutexName, out firstInstance); }
        catch (UnauthorizedAccessException) { firstInstance = false; } // ohne Adminrechte oder fremde Instanz
        if (!firstInstance)
        {
            MessageBox.Show("LüfterPilot läuft bereits (siehe Infobereich der Taskleiste).", "LüfterPilot");
            Shutdown();
            return;
        }

        // „LuefterPilot.exe --beenden“ (z. B. vom Installer) beendet diese Instanz sauber,
        // die Lüfter gehen dabei an das BIOS zurück. Gibt es das Signal schon, hat es jemand
        // anderes angelegt; dann wird es nicht verwendet (Beenden geht weiter über das Tray-Menü).
        try
        {
            var signal = new EventWaitHandle(false, EventResetMode.AutoReset, CommandLine.ExitEventName, out var createdNew);
            if (createdNew)
            {
                _exitSignal = signal;
                ThreadPool.RegisterWaitForSingleObject(_exitSignal,
                    (_, _) => Dispatcher.BeginInvoke(new Action(ExitApp)), null, Timeout.Infinite, executeOnlyOnce: true);
            }
            else signal.Dispose();
        }
        catch (UnauthorizedAccessException) { }

        // Egal wie das Programm endet: Lüfter immer an das BIOS zurückgeben.
        DispatcherUnhandledException += (_, a) =>
        {
            ReleaseHardware();
            MessageBox.Show("Unerwarteter Fehler, alle Lüfter wurden an das BIOS zurückgegeben.\n\n" + a.Exception,
                "LüfterPilot", MessageBoxButton.OK, MessageBoxImage.Error);
            a.Handled = true;
            ExitApp();
        };
        AppDomain.CurrentDomain.UnhandledException += (_, _) => ReleaseHardware();
        AppDomain.CurrentDomain.ProcessExit += (_, _) => ReleaseHardware();
        SessionEnding += (_, _) => { SaveNow(); ReleaseHardware(); };

        if (!IsAdministrator())
            MessageBox.Show("LüfterPilot läuft ohne Administratorrechte. Sensoren und Lüftersteuerung sind dann " +
                            "nicht oder nur teilweise verfügbar.", "LüfterPilot", MessageBoxButton.OK, MessageBoxImage.Warning);

        try
        {
            _hw = new LhmBackend();
            _hw.Open();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Hardware konnte nicht geöffnet werden. Ist der PawnIO-Treiber installiert (https://pawnio.eu)?\n\n" + ex.Message,
                "LüfterPilot", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
            return;
        }

        if (_hw.Controls.Count == 0)
            MessageBox.Show("Es wurden keine steuerbaren Lüfterausgänge gefunden. Prüfe, ob PawnIO installiert ist " +
                            "und ob Armoury Crate / AI Suite den Zugriff blockiert.", "LüfterPilot",
                MessageBoxButton.OK, MessageBoxImage.Warning);

        _config = ConfigStore.Load(ConfigStore.DefaultPath) ?? new AppConfig();
        ConfigStore.Merge(_config, _hw);
        SaveNow();

        _engine = new FanEngine(_hw, _config);
        _vm = new MainViewModel(_config, _hw, _engine, () => { _saveTimer.Stop(); _saveTimer.Start(); });
        _vm.PropertyChanged += (_, a) =>
        {
            if (a.PropertyName == nameof(MainViewModel.UpdateIntervalMs))
                _timer.Interval = TimeSpan.FromMilliseconds(_config.UpdateIntervalMs);
            if (a.PropertyName == nameof(MainViewModel.Paused))
                _tray?.SetPaused(_vm.Paused);
        };

        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); SaveNow(); };

        _window = new MainWindow { DataContext = _vm };
        _window.Closing += (_, a) =>
        {
            if (_exiting) return;
            if (_config.MinimizeToTray)
            {
                a.Cancel = true;
                _window.Hide();
            }
            else ExitApp();
        };

        _tray = new TrayIcon(ShowWindow, () => _vm.Paused = !_vm.Paused, ExitApp);

        // Autostart-Aufgabe älterer Versionen still auf den aktuellen Stand bringen.
        try
        {
            var repaired = AutoStart.Repair();
            if (repaired is not null) _tray.ShowInfo(repaired);
        }
        catch (Exception ex) { _vm.ErrorText = "Autostart: " + ex.Message; }

        var minimized = _config.StartMinimized || e.Args.Contains("--minimized");
        if (!minimized) _window.Show();

        _timer.Interval = TimeSpan.FromMilliseconds(_config.UpdateIntervalMs);
        _timer.Tick += (_, _) => Tick();
        _clock.Start();
        Tick();
        _timer.Start();
    }

    private void Tick()
    {
        if (_engine is null || _vm is null) return;
        try
        {
            _engine.Tick(_clock.Elapsed);
            _clock.Restart();
            _errorCount = 0;
            if (_vm.ErrorText.StartsWith("Fehler")) _vm.ErrorText = "";
        }
        catch (Exception ex)
        {
            // Bei wiederholten Fehlern lieber dem BIOS vertrauen als falsch regeln.
            if (++_errorCount >= 3 && !_engine.Paused)
            {
                _vm.Paused = true;
                _tray?.ShowWarning("Regelung pausiert, BIOS steuert wieder: " + ex.Message);
            }
            _vm.ErrorText = "Fehler: " + ex.Message;
        }

        _vm.Refresh();
        _tray?.SetText(_vm.TrayText());
    }

    private void ShowWindow()
    {
        if (_window is null) return;
        _window.Show();
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        _window.Activate();
    }

    private void SaveNow()
    {
        try { ConfigStore.Save(_config, ConfigStore.DefaultPath); }
        catch (Exception ex) { if (_vm is not null) _vm.ErrorText = "Speichern fehlgeschlagen: " + ex.Message; }
    }

    private void ExitApp()
    {
        _exiting = true;
        _timer.Stop();
        SaveNow();
        ReleaseHardware();
        _tray?.Dispose();
        _tray = null;
        _window?.Close();
        Shutdown();
    }

    private void ReleaseHardware()
    {
        lock (_releaseLock)
        {
            if (_released) return;
            _released = true;
        }
        try { if (_timer.Dispatcher.CheckAccess()) _timer.Stop(); } catch { }
        try { _engine?.ReleaseAll(); } catch { }
        try { _hw?.Dispose(); } catch { }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        ReleaseHardware();
        _tray?.Dispose();
        _exitSignal?.Dispose();
        _mutex?.Dispose();
        base.OnExit(e);
    }

    private static bool IsAdministrator()
    {
        using var id = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
    }
}

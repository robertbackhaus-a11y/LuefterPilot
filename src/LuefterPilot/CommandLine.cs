using System;
using System.Linq;
using System.Threading;

namespace LuefterPilot;

/// <summary>
/// Befehle ohne Oberfläche, gedacht für install.ps1 und uninstall.ps1:
/// <list type="bullet">
/// <item><c>--autostart-ein</c>: Autostart-Aufgabe für diese EXE anlegen bzw. ersetzen</item>
/// <item><c>--autostart-aus</c>: Autostart-Aufgabe und alte Autostart-Einträge entfernen</item>
/// <item><c>--beenden</c>: laufende Instanz sauber beenden (Lüfter zurück an das BIOS)</item>
/// </list>
/// Exitcode 0 = erledigt, 1 = Fehler, 2 = Instanz hat sich nicht beendet.
/// </summary>
internal static class CommandLine
{
    /// <summary>
    /// Namen im globalen Namensraum, damit auch bei mehreren angemeldeten Benutzern nur eine
    /// Instanz die Lüfter steuert. Das Beenden-Signal nutzt die App nur, wenn sie es selbst
    /// angelegt hat (siehe App.OnStartup); ein vorab von einem anderen Programm angelegtes
    /// Signal kann sie also nicht beenden.
    /// </summary>
    public const string MutexName = @"Global\LuefterPilot.SingleInstance";
    public const string ExitEventName = @"Global\LuefterPilot.Beenden";

    /// <summary>Namen bis Version 0.6 (Sitzungs-Namensraum), nur noch zum Beenden alter Instanzen.</summary>
    private const string LegacyMutexName = "LuefterPilot.SingleInstance";
    private const string LegacyExitEventName = "LuefterPilot.Beenden";

    /// <returns>Exitcode, wenn ein Befehl ausgeführt wurde, sonst null (normaler Start).</returns>
    public static int? Run(string[] args)
    {
        if (args.Contains("--autostart-ein", StringComparer.OrdinalIgnoreCase))
            return Try(() => AutoStart.Register(AutoStart.CurrentExe()));
        if (args.Contains("--autostart-aus", StringComparer.OrdinalIgnoreCase))
            return Try(AutoStart.Remove);
        if (args.Contains("--beenden", StringComparer.OrdinalIgnoreCase))
            return StopRunningInstance(TimeSpan.FromSeconds(15)) ? 0 : 2;
        return null;
    }

    private static int Try(Action action)
    {
        try { action(); return 0; }
        catch { return 1; }
    }

    /// <summary>Signalisiert der laufenden Instanz das Beenden und wartet, bis sie weg ist.</summary>
    public static bool StopRunningInstance(TimeSpan timeout) =>
        Stop(MutexName, ExitEventName, timeout) && Stop(LegacyMutexName, LegacyExitEventName, timeout);

    private static bool Stop(string mutexName, string eventName, TimeSpan timeout)
    {
        if (!IsRunning(mutexName)) return true;
        if (!EventWaitHandle.TryOpenExisting(eventName, out var signal))
            return false; // ältere Version ohne Beenden-Signal
        using (signal) signal.Set();

        var end = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < end)
        {
            Thread.Sleep(250);
            if (!IsRunning(mutexName)) return true;
        }
        return false;
    }

    private static bool IsRunning(string mutexName)
    {
        if (!Mutex.TryOpenExisting(mutexName, out var mutex)) return false;
        mutex.Dispose();
        return true;
    }
}

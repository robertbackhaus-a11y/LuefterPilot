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
    public const string MutexName = "LuefterPilot.SingleInstance";
    public const string ExitEventName = "LuefterPilot.Beenden";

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
    public static bool StopRunningInstance(TimeSpan timeout)
    {
        if (!IsRunning()) return true;
        if (!EventWaitHandle.TryOpenExisting(ExitEventName, out var signal))
            return false; // ältere Version ohne Beenden-Signal
        using (signal) signal.Set();

        var end = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < end)
        {
            Thread.Sleep(250);
            if (!IsRunning()) return true;
        }
        return false;
    }

    private static bool IsRunning()
    {
        if (!Mutex.TryOpenExisting(MutexName, out var mutex)) return false;
        mutex.Dispose();
        return true;
    }
}

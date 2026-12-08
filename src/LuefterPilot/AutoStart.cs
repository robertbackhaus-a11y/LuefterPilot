using System;
using System.Diagnostics;

namespace LuefterPilot;

/// <summary>
/// Autostart über die Aufgabenplanung mit höchsten Rechten. Ein Registry-Run-Eintrag
/// würde bei jedem Anmelden eine UAC-Abfrage auslösen, die Aufgabe nicht.
/// </summary>
internal static class AutoStart
{
    private const string TaskName = "LuefterPilot";

    public static bool IsEnabled()
    {
        try { return Run($"/Query /TN {TaskName}") == 0; }
        catch { return false; }
    }

    public static void Set(bool enabled)
    {
        var exe = Environment.ProcessPath ?? throw new InvalidOperationException("Programmpfad unbekannt");
        var code = enabled
            ? Run($"/Create /F /SC ONLOGON /RL HIGHEST /TN {TaskName} /TR \"\\\"{exe}\\\" --minimized\"")
            : Run($"/Delete /F /TN {TaskName}");
        if (code != 0) throw new InvalidOperationException($"schtasks meldet Fehler {code}");
    }

    private static int Run(string args)
    {
        using var p = Process.Start(new ProcessStartInfo("schtasks.exe", args)
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        p.WaitForExit(10000);
        return p.ExitCode;
    }
}

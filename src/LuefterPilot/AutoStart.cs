using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;

namespace LuefterPilot;

/// <summary>
/// Autostart ausschließlich über eine Aufgabe „LuefterPilot“ in der Aufgabenplanung, mit
/// höchsten Rechten und nur für den angemeldeten Benutzer. Ein Registry-Run-Eintrag würde
/// bei jedem Anmelden eine UAC-Abfrage auslösen, die Aufgabe nicht.
///
/// Die Aufgabe wird aus einer XML-Definition angelegt, weil <c>schtasks /Create /SC ONLOGON</c>
/// Windows-Standards setzt, die für ein Dauerprogramm falsch sind: Abbruch nach 72 Stunden,
/// kein Start im Akkubetrieb und Prozesspriorität „niedriger als normal“.
/// </summary>
internal static class AutoStart
{
    private const string TaskName = "LuefterPilot";
    private const string StartArgument = "--minimized";

    /// <summary>Kennzeichnet eine von dieser Version angelegte Aufgabe.</summary>
    private const string Marker = "LuefterPilot-Autostart v2";

    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static bool IsEnabled()
    {
        try { return Run($"/Query /TN {TaskName}", out _) == 0; }
        catch { return false; }
    }

    /// <summary>EXE, auf die die Aufgabe zeigt, oder null, wenn keine Aufgabe da ist.</summary>
    public static string? RegisteredPath() => ReadTask()?.Path;

    public static void Set(bool enabled)
    {
        if (enabled) Register(CurrentExe());
        else Remove();
    }

    /// <summary>Legt die Aufgabe für <paramref name="exe"/> an (ersetzt eine vorhandene) und räumt Altlasten weg.</summary>
    public static void Register(string exe)
    {
        var file = Path.Combine(Path.GetTempPath(), $"LuefterPilot-Aufgabe-{Environment.ProcessId}.xml");
        try
        {
            File.WriteAllText(file, TaskXml(exe), Encoding.Unicode);
            var code = Run($"/Create /F /TN {TaskName} /XML \"{file}\"", out var output);
            if (code != 0) throw new InvalidOperationException($"schtasks meldet Fehler {code}: {output.Trim()}");
        }
        finally
        {
            try { File.Delete(file); } catch { }
        }
        RemoveLegacyEntries();
    }

    /// <summary>Entfernt die Aufgabe und alle anderen Autostart-Einträge von LüfterPilot.</summary>
    public static void Remove()
    {
        if (IsEnabled())
        {
            var code = Run($"/Delete /F /TN {TaskName}", out var output);
            if (code != 0) throw new InvalidOperationException($"schtasks meldet Fehler {code}: {output.Trim()}");
        }
        RemoveLegacyEntries();
    }

    /// <summary>
    /// Beim Programmstart: eine vorhandene Aufgabe aus einer älteren Version auf die aktuellen
    /// Einstellungen bringen. Der Pfad bleibt, außer die EXE dort existiert nicht mehr; dann
    /// zeigt die Aufgabe auf die laufende EXE. Eine Entwickler-EXE (z. B. aus publish\) biegt
    /// eine funktionierende Installation also nie um.
    /// </summary>
    /// <returns>Kurzer Hinweis, was geändert wurde, oder null.</returns>
    public static string? Repair()
    {
        TaskInfo? task;
        try { task = ReadTask(); }
        catch { return null; }
        if (task is null) return null;

        var target = task.Path;
        var moved = string.IsNullOrEmpty(target) || !File.Exists(target);
        if (moved) target = CurrentExe();
        if (!moved && task.Current) return null;

        Register(target!);
        return moved
            ? "Autostart zeigte auf eine nicht mehr vorhandene EXE und startet jetzt " + target
            : "Autostart-Aufgabe auf die aktuellen Einstellungen gebracht";
    }

    internal static string CurrentExe() =>
        Environment.ProcessPath ?? throw new InvalidOperationException("Programmpfad unbekannt");

    /// <summary>Aufgabendefinition (Task Scheduler Schema 1.2).</summary>
    internal static string TaskXml(string exe)
    {
        using var id = WindowsIdentity.GetCurrent();
        var user = SecurityElement.Escape(id.Name);
        var command = SecurityElement.Escape(exe);
        var dir = SecurityElement.Escape(Path.GetDirectoryName(exe) ?? "");
        return $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <RegistrationInfo>
                <Author>LüfterPilot</Author>
                <Description>{Marker}: startet LüfterPilot beim Anmelden mit Administratorrechten im Infobereich.</Description>
              </RegistrationInfo>
              <Triggers>
                <LogonTrigger>
                  <Enabled>true</Enabled>
                  <UserId>{user}</UserId>
                  <Delay>PT10S</Delay>
                </LogonTrigger>
              </Triggers>
              <Principals>
                <Principal id="Author">
                  <UserId>{user}</UserId>
                  <LogonType>InteractiveToken</LogonType>
                  <RunLevel>HighestAvailable</RunLevel>
                </Principal>
              </Principals>
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <AllowHardTerminate>true</AllowHardTerminate>
                <StartWhenAvailable>false</StartWhenAvailable>
                <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
                <IdleSettings>
                  <StopOnIdleEnd>false</StopOnIdleEnd>
                  <RestartOnIdle>false</RestartOnIdle>
                </IdleSettings>
                <AllowStartOnDemand>true</AllowStartOnDemand>
                <Enabled>true</Enabled>
                <Hidden>false</Hidden>
                <RunOnlyIfIdle>false</RunOnlyIfIdle>
                <WakeToRun>false</WakeToRun>
                <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
                <Priority>4</Priority>
              </Settings>
              <Actions Context="Author">
                <Exec>
                  <Command>"{command}"</Command>
                  <Arguments>{StartArgument}</Arguments>
                  <WorkingDirectory>{dir}</WorkingDirectory>
                </Exec>
              </Actions>
            </Task>
            """;
    }

    private sealed record TaskInfo(string? Path, bool Current);

    /// <summary>Liest die vorhandene Aufgabe über die Aufgabenplanungs-COM-Schnittstelle (Unicode-sicher).</summary>
    private static TaskInfo? ReadTask()
    {
        var type = Type.GetTypeFromProgID("Schedule.Service") ?? throw new InvalidOperationException("Aufgabenplanung nicht verfügbar");
        dynamic service = Activator.CreateInstance(type)!;
        service.Connect();
        dynamic folder = service.GetFolder("\\");
        dynamic task;
        try { task = folder.GetTask(TaskName); }
        catch (System.Runtime.InteropServices.COMException) { return null; }

        dynamic def = task.Definition;
        string? path = null;
        foreach (dynamic action in def.Actions)
        {
            if ((int)action.Type != 0) continue; // 0 = TASK_ACTION_EXEC
            path = ((string)action.Path).Trim().Trim('"');
            break;
        }
        var description = (string?)def.RegistrationInfo.Description ?? "";
        return new TaskInfo(path, description.Contains(Marker));
    }

    /// <summary>
    /// Entfernt Autostart-Wege, die LüfterPilot doppelt starten würden: Run-Einträge in der
    /// Registry und Verknüpfungen im Autostart-Ordner. Fehler hier sind nicht kritisch.
    /// </summary>
    private static void RemoveLegacyEntries()
    {
        foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            try
            {
                using var key = root.OpenSubKey(RunKeyPath, writable: true);
                if (key is null) continue;
                foreach (var name in key.GetValueNames())
                {
                    var value = key.GetValue(name)?.ToString() ?? "";
                    if (value.Contains("LuefterPilot.exe", StringComparison.OrdinalIgnoreCase))
                        key.DeleteValue(name, throwOnMissingValue: false);
                }
            }
            catch { }
        }

        foreach (var folder in new[] { Environment.SpecialFolder.Startup, Environment.SpecialFolder.CommonStartup })
        {
            try
            {
                var dir = Environment.GetFolderPath(folder);
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) continue;
                foreach (var lnk in Directory.EnumerateFiles(dir, "*.lnk")
                             .Where(f => Path.GetFileName(f).StartsWith("LuefterPilot", StringComparison.OrdinalIgnoreCase)
                                      || Path.GetFileName(f).StartsWith("LüfterPilot", StringComparison.OrdinalIgnoreCase)))
                    File.Delete(lnk);
            }
            catch { }
        }
    }

    private static int Run(string args, out string output)
    {
        using var p = Process.Start(new ProcessStartInfo("schtasks.exe", args)
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        // Ausgabe lesen, bevor gewartet wird, sonst kann ein voller Puffer schtasks blockieren.
        var stdout = p.StandardOutput.ReadToEndAsync();
        var stderr = p.StandardError.ReadToEndAsync();
        if (!p.WaitForExit(15000))
        {
            try { p.Kill(); } catch { }
            throw new InvalidOperationException("schtasks antwortet nicht");
        }
        output = stderr.Result.Length > 0 ? stderr.Result : stdout.Result;
        return p.ExitCode;
    }
}

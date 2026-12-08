using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using LuefterPilot.Core.Config;
using LuefterPilot.ViewModels;

namespace LuefterPilot;

public partial class MainWindow : Window
{
    public MainWindow() => InitializeComponent();

    private void CurveEditor_PointsChanged(object? sender, EventArgs e) =>
        (DataContext as MainViewModel)?.SelectedCurve?.NotifyPointsChanged();

    private void OpenConfigFolder_Click(object sender, RoutedEventArgs e)
    {
        var dir = Path.GetDirectoryName(ConfigStore.DefaultPath)!;
        Directory.CreateDirectory(dir);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
    }
}

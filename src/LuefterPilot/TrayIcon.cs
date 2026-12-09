using System;
using System.Drawing;
using System.Windows.Forms;

namespace LuefterPilot;

internal sealed class TrayIcon : IDisposable
{
    private readonly NotifyIcon _icon;
    private readonly ToolStripMenuItem _pause;

    public TrayIcon(Action open, Action togglePause, Action exit)
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Öffnen", null, (_, _) => open());
        _pause = new ToolStripMenuItem("Pause (BIOS steuert alle Lüfter)", null, (_, _) => togglePause());
        menu.Items.Add(_pause);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Beenden", null, (_, _) => exit());

        _icon = new NotifyIcon
        {
            Icon = LoadIcon(),
            Text = "LüfterPilot",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _icon.DoubleClick += (_, _) => open();
    }

    /// <summary>App-Symbol aus den WPF-Ressourcen in der passenden Infobereich-Größe.</summary>
    private static Icon LoadIcon()
    {
        try
        {
            var res = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/LuefterPilot.ico"));
            if (res is not null)
                using (res.Stream)
                    return new Icon(res.Stream, SystemInformation.SmallIconSize);
        }
        catch { /* Fallback unten */ }
        return SystemIcons.Application;
    }

    public void SetPaused(bool paused) => _pause.Checked = paused;

    public void SetText(string text) => _icon.Text = text.Length > 63 ? text[..63] : text;

    public void ShowInfo(string text) =>
        _icon.ShowBalloonTip(5000, "LüfterPilot", text, ToolTipIcon.Info);

    public void ShowWarning(string text) =>
        _icon.ShowBalloonTip(5000, "LüfterPilot", text, ToolTipIcon.Warning);

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }
}

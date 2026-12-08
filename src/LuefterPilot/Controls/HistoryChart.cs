using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using LuefterPilot.Core.History;

namespace LuefterPilot.Controls;

/// <summary>
/// Liniendiagramm für einen Messwertverlauf. Bei vielen Punkten wird pro Bildpunkt-Spalte
/// gemittelt; fehlende Messwerte und größere Pausen erscheinen als Lücke.
/// </summary>
public sealed class HistoryChart : FrameworkElement
{
    private const double PadLeft = 50, PadRight = 10, PadTop = 8, PadBottom = 20;
    /// <summary>Längere Pausen zwischen zwei Punkten werden nicht verbunden.</summary>
    private static readonly TimeSpan GapLimit = TimeSpan.FromSeconds(15);

    public static readonly DependencyProperty SeriesProperty = Register(nameof(Series), typeof(HistorySeries), null);
    public static readonly DependencyProperty WindowMinutesProperty = Register(nameof(WindowMinutes), typeof(int), 30);
    public static readonly DependencyProperty RevisionProperty = Register(nameof(Revision), typeof(int), 0);
    public static readonly DependencyProperty UnitProperty = Register(nameof(Unit), typeof(string), "");
    public static readonly DependencyProperty DecimalsProperty = Register(nameof(Decimals), typeof(int), 0);
    public static readonly DependencyProperty MinSpanProperty = Register(nameof(MinSpan), typeof(double), 5.0);
    public static readonly DependencyProperty LineBrushProperty = Register(nameof(LineBrush), typeof(Brush), Brushes.DeepSkyBlue);

    private static DependencyProperty Register(string name, Type type, object? def) =>
        DependencyProperty.Register(name, type, typeof(HistoryChart),
            new FrameworkPropertyMetadata(def, FrameworkPropertyMetadataOptions.AffectsRender));

    public HistorySeries? Series { get => (HistorySeries?)GetValue(SeriesProperty); set => SetValue(SeriesProperty, value); }
    public int WindowMinutes { get => (int)GetValue(WindowMinutesProperty); set => SetValue(WindowMinutesProperty, value); }
    public int Revision { get => (int)GetValue(RevisionProperty); set => SetValue(RevisionProperty, value); }
    public string Unit { get => (string)GetValue(UnitProperty); set => SetValue(UnitProperty, value); }
    public int Decimals { get => (int)GetValue(DecimalsProperty); set => SetValue(DecimalsProperty, value); }
    public double MinSpan { get => (double)GetValue(MinSpanProperty); set => SetValue(MinSpanProperty, value); }
    public Brush LineBrush { get => (Brush)GetValue(LineBrushProperty); set => SetValue(LineBrushProperty, value); }

    private static readonly Brush Background = Frozen(new SolidColorBrush(Color.FromRgb(0x11, 0x18, 0x27)));
    private static readonly Pen GridPen = Frozen(new Pen(Frozen(new SolidColorBrush(Color.FromRgb(0x37, 0x41, 0x51))), 1));
    private static readonly Brush TextBrush = Frozen(new SolidColorBrush(Color.FromRgb(0x9C, 0xA3, 0xAF)));

    private static T Frozen<T>(T f) where T : Freezable { f.Freeze(); return f; }

    public HistoryChart()
    {
        ClipToBounds = true;
        MinHeight = 80;
        SnapsToDevicePixels = true;
    }

    private FormattedText Label(string text) => new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
        new Typeface("Segoe UI"), 10.5, TextBrush, VisualTreeHelper.GetDpi(this).PixelsPerDip);

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Background, null, new Rect(0, 0, ActualWidth, ActualHeight));
        var r = new Rect(PadLeft, PadTop, Math.Max(1, ActualWidth - PadLeft - PadRight), Math.Max(1, ActualHeight - PadTop - PadBottom));
        var window = TimeSpan.FromMinutes(Math.Max(1, WindowMinutes));
        var now = DateTime.Now;
        var from = now - window;

        // Zeitachse
        foreach (var f in new[] { 0.0, 0.25, 0.5, 0.75, 1.0 })
        {
            var x = r.Left + f * r.Width;
            dc.DrawLine(GridPen, new Point(x, r.Top), new Point(x, r.Bottom));
            if (f is 0.25 or 0.75) continue;
            var l = Label(f >= 1 ? "jetzt" : "−" + Duration(window * (1 - f)));
            dc.DrawText(l, new Point(Math.Clamp(x - l.Width / 2, r.Left, r.Right - l.Width), r.Bottom + 4));
        }

        // Punkte im Zeitraum sammeln, pro Pixelspalte gemittelt
        var columns = Math.Max(1, (int)r.Width);
        var points = new List<(double x, double v, bool newFigure)>();
        double min = double.MaxValue, max = double.MinValue;
        if (Series is { } s)
        {
            int col = -1, n = 0;
            double sum = 0;
            bool pendingBreak = true;
            DateTime? lastTime = null;
            void Flush()
            {
                if (n == 0) return;
                var v = sum / n;
                points.Add((r.Left + (col + 0.5) / columns * r.Width, v, pendingBreak));
                pendingBreak = false;
                if (v < min) min = v;
                if (v > max) max = v;
                sum = 0; n = 0;
            }
            for (var i = s.IndexFrom(from); i < s.Count; i++)
            {
                var sample = s[i];
                var gap = sample.Value is null || (lastTime is { } lt && sample.Time - lt > GapLimit);
                lastTime = sample.Time;
                if (gap) { Flush(); pendingBreak = true; }
                if (sample.Value is not { } v) continue;
                var c = (int)Math.Clamp((sample.Time - from).TotalSeconds / window.TotalSeconds * columns, 0, columns - 1);
                if (c != col) { Flush(); col = c; }
                sum += v; n++;
            }
            Flush();
        }

        if (points.Count == 0)
        {
            var l = Label("Noch keine Messwerte");
            dc.DrawText(l, new Point(r.Left + (r.Width - l.Width) / 2, r.Top + (r.Height - l.Height) / 2));
            return;
        }

        // Wertebereich mit etwas Luft, mindestens MinSpan
        var span = Math.Max(max - min, MinSpan);
        var mid = (max + min) / 2;
        var lo = mid - span * 0.6;
        var hi = mid + span * 0.6;
        double Y(double v) => r.Bottom - (v - lo) / (hi - lo) * r.Height;

        for (var i = 0; i <= 3; i++)
        {
            var v = lo + (hi - lo) * i / 3;
            var y = Y(v);
            dc.DrawLine(GridPen, new Point(r.Left, y), new Point(r.Right, y));
            var l = Label(v.ToString("F" + Decimals, CultureInfo.CurrentCulture) + " " + Unit);
            dc.DrawText(l, new Point(r.Left - l.Width - 5, Math.Clamp(y - l.Height / 2, 0, ActualHeight - l.Height)));
        }

        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            foreach (var p in points)
            {
                var pt = new Point(p.x, Y(p.v));
                if (p.newFigure) ctx.BeginFigure(pt, false, false);
                else ctx.LineTo(pt, true, true);
            }
        }
        geo.Freeze();
        var pen = new Pen(LineBrush, 1.8) { LineJoin = PenLineJoin.Round };
        pen.Freeze();
        dc.PushClip(new RectangleGeometry(r));
        dc.DrawGeometry(null, pen, geo);
        var last = points[^1];
        dc.DrawEllipse(LineBrush, null, new Point(last.x, Y(last.v)), 3.5, 3.5);
        dc.Pop();
    }

    private static string Duration(TimeSpan t) =>
        t.TotalMinutes < 60 ? $"{t.TotalMinutes:0} min"
        : t.TotalHours % 1 == 0 ? $"{t.TotalHours:0} h"
        : $"{t.TotalHours:0.#} h";
}

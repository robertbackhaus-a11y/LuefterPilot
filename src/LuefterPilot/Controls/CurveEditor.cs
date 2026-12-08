using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using LuefterPilot.Core.Curves;
using LuefterPilot.Core.Models;

namespace LuefterPilot.Controls;

/// <summary>
/// Grafischer Editor für Lüfterkurven.
/// Ziehen verschiebt einen Punkt, Doppelklick fügt einen hinzu, Rechtsklick entfernt ihn.
/// </summary>
public sealed class CurveEditor : FrameworkElement
{
    private const double PadLeft = 44, PadRight = 14, PadTop = 12, PadBottom = 30, HitRadius = 9;

    public static readonly DependencyProperty CurveProperty = DependencyProperty.Register(
        nameof(Curve), typeof(CurveConfig), typeof(CurveEditor),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LiveInputProperty = DependencyProperty.Register(
        nameof(LiveInput), typeof(double?), typeof(CurveEditor),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty AxisMinProperty = DependencyProperty.Register(
        nameof(AxisMin), typeof(double), typeof(CurveEditor),
        new FrameworkPropertyMetadata(20.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty AxisMaxProperty = DependencyProperty.Register(
        nameof(AxisMax), typeof(double), typeof(CurveEditor),
        new FrameworkPropertyMetadata(100.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty RevisionProperty = DependencyProperty.Register(
        nameof(Revision), typeof(int), typeof(CurveEditor),
        new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IsReadOnlyProperty = DependencyProperty.Register(
        nameof(IsReadOnly), typeof(bool), typeof(CurveEditor),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Nur anzeigen (Übersicht): keine Mausbearbeitung, kleinere Punkte.</summary>
    public bool IsReadOnly { get => (bool)GetValue(IsReadOnlyProperty); set => SetValue(IsReadOnlyProperty, value); }

    public CurveConfig? Curve { get => (CurveConfig?)GetValue(CurveProperty); set => SetValue(CurveProperty, value); }
    public double? LiveInput { get => (double?)GetValue(LiveInputProperty); set => SetValue(LiveInputProperty, value); }
    public double AxisMin { get => (double)GetValue(AxisMinProperty); set => SetValue(AxisMinProperty, value); }
    public double AxisMax { get => (double)GetValue(AxisMaxProperty); set => SetValue(AxisMaxProperty, value); }
    public int Revision { get => (int)GetValue(RevisionProperty); set => SetValue(RevisionProperty, value); }

    /// <summary>Wird nach jeder Änderung an den Punkten ausgelöst.</summary>
    public event EventHandler? PointsChanged;

    private CurvePoint? _drag;
    private CurvePoint? _hover;

    private static readonly Brush Background = new SolidColorBrush(Color.FromRgb(0x11, 0x18, 0x27));
    private static readonly Pen GridPen = new(new SolidColorBrush(Color.FromRgb(0x37, 0x41, 0x51)), 1);
    private static readonly Pen CurvePen = new(new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)), 2.5);
    private static readonly Pen LivePen = new(new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)), 1.5) { DashStyle = DashStyles.Dash };
    private static readonly Brush PointBrush = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8));
    private static readonly Brush ActiveBrush = Brushes.White;
    private static readonly Brush LiveBrush = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B));
    private static readonly Brush TextBrush = new SolidColorBrush(Color.FromRgb(0x9C, 0xA3, 0xAF));

    public CurveEditor()
    {
        ClipToBounds = true;
        MinHeight = 200;
    }

    private Rect Plot => new(PadLeft, PadTop,
        Math.Max(1, ActualWidth - PadLeft - PadRight), Math.Max(1, ActualHeight - PadTop - PadBottom));

    private double Span => Math.Max(1, AxisMax - AxisMin);

    private Point ToScreen(double t, double p)
    {
        var r = Plot;
        return new Point(r.Left + (t - AxisMin) / Span * r.Width, r.Bottom - p / 100.0 * r.Height);
    }

    private (double t, double p) FromScreen(Point pt)
    {
        var r = Plot;
        var t = AxisMin + (pt.X - r.Left) / r.Width * Span;
        var p = (r.Bottom - pt.Y) / r.Height * 100.0;
        return (Math.Round(t * 2) / 2, Math.Round(Math.Clamp(p, 0, 100)));
    }

    private FormattedText Label(string text) => new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
        new Typeface("Segoe UI"), 11, TextBrush, VisualTreeHelper.GetDpi(this).PixelsPerDip);

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Background, null, new Rect(0, 0, ActualWidth, ActualHeight));
        var r = Plot;

        // Raster
        for (int p = 0; p <= 100; p += 10)
        {
            var y = ToScreen(0, p).Y;
            dc.DrawLine(GridPen, new Point(r.Left, y), new Point(r.Right, y));
            var l = Label($"{p} %");
            dc.DrawText(l, new Point(r.Left - l.Width - 6, y - l.Height / 2));
        }
        var step = Span <= 30 ? 2 : Span <= 60 ? 5 : 10;
        for (var t = Math.Ceiling(AxisMin / step) * step; t <= AxisMax + 0.001; t += step)
        {
            var x = ToScreen(t, 0).X;
            dc.DrawLine(GridPen, new Point(x, r.Top), new Point(x, r.Bottom));
            var l = Label($"{t:0} °C");
            dc.DrawText(l, new Point(x - l.Width / 2, r.Bottom + 6));
        }

        if (Curve is not { } curve) return;
        // Lineare Kurven haben keine Stützpunkte: von/bis als zwei Punkte darstellen.
        var pts = curve.Kind == CurveKind.Linear
            ? new List<CurvePoint> { new CurvePoint(curve.MinTemp, curve.MinPercent), new CurvePoint(curve.MaxTemp, curve.MaxPercent) }
            : curve.Points.OrderBy(p => p.Temperature).ToList();
        if (pts.Count == 0) return;

        // Linie inkl. waagerechter Fortsetzung an den Rändern
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(ToScreen(Math.Min(AxisMin, pts[0].Temperature), pts[0].Percent), false, false);
            foreach (var p in pts) ctx.LineTo(ToScreen(p.Temperature, p.Percent), true, true);
            ctx.LineTo(ToScreen(Math.Max(AxisMax, pts[^1].Temperature), pts[^1].Percent), true, true);
        }
        geo.Freeze();
        dc.PushClip(new RectangleGeometry(r));
        dc.DrawGeometry(null, CurvePen, geo);

        // Live-Wert
        if (LiveInput is { } live)
        {
            var pct = CurveEvaluator.Interpolate(pts, live);
            var lp = ToScreen(live, pct);
            dc.DrawLine(LivePen, new Point(lp.X, r.Top), new Point(lp.X, r.Bottom));
            dc.DrawEllipse(LiveBrush, null, lp, 5, 5);
            var l = Label($"{live:0.0} °C → {pct:0} %");
            dc.DrawText(l, new Point(Math.Min(lp.X + 8, r.Right - l.Width - 2), r.Top + 4));
        }
        dc.Pop();

        foreach (var p in pts)
        {
            var sp = ToScreen(p.Temperature, p.Percent);
            var active = !IsReadOnly && (ReferenceEquals(p, _drag) || ReferenceEquals(p, _hover));
            var radius = IsReadOnly ? 3.5 : active ? 7 : 5.5;
            dc.DrawEllipse(active ? ActiveBrush : PointBrush, null, sp, radius, radius);
            if (active)
            {
                var l = Label($"{p.Temperature:0.#} °C / {p.Percent:0} %");
                var x = Math.Clamp(sp.X - l.Width / 2, r.Left, r.Right - l.Width);
                var y = sp.Y - l.Height - 10 < r.Top ? sp.Y + 10 : sp.Y - l.Height - 10;
                dc.DrawText(l, new Point(x, y));
            }
        }
    }

    private CurvePoint? HitTest(Point pos) => IsReadOnly || Curve?.Kind == CurveKind.Linear ? null : Curve?.Points
        .Select(p => (p, d: (ToScreen(p.Temperature, p.Percent) - pos).Length))
        .Where(x => x.d <= HitRadius).OrderBy(x => x.d).Select(x => x.p).FirstOrDefault();

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (IsReadOnly || Curve is not { } curve || curve.Kind == CurveKind.Linear) return;
        var pos = e.GetPosition(this);
        var hit = HitTest(pos);

        if (hit is null && e.ClickCount == 2)
        {
            var (t, p) = FromScreen(pos);
            if (curve.Points.Any(x => Math.Abs(x.Temperature - t) < 0.5)) return;
            curve.Points.Add(new CurvePoint(t, p));
            curve.Points.Sort((a, b) => a.Temperature.CompareTo(b.Temperature));
            Changed();
            return;
        }

        if (hit is not null)
        {
            _drag = hit;
            CaptureMouse();
            InvalidateVisual();
            e.Handled = true;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var pos = e.GetPosition(this);
        if (_drag is not null && Curve is { } curve)
        {
            var (t, p) = FromScreen(pos);
            var sorted = curve.Points.OrderBy(x => x.Temperature).ToList();
            var i = sorted.IndexOf(_drag);
            // Punkte dürfen sich nicht überholen
            var lo = i > 0 ? sorted[i - 1].Temperature + 0.5 : AxisMin;
            var hi = i < sorted.Count - 1 ? sorted[i + 1].Temperature - 0.5 : AxisMax;
            _drag.Temperature = Math.Clamp(t, lo, Math.Max(lo, hi));
            _drag.Percent = p;
            InvalidateVisual();
            return;
        }

        var hover = HitTest(pos);
        if (!ReferenceEquals(hover, _hover))
        {
            _hover = hover;
            Cursor = hover is null ? null : Cursors.Hand;
            InvalidateVisual();
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (_drag is null) return;
        _drag = null;
        ReleaseMouseCapture();
        Curve?.Points.Sort((a, b) => a.Temperature.CompareTo(b.Temperature));
        Changed();
    }

    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonUp(e);
        if (Curve is not { } curve) return;
        var hit = HitTest(e.GetPosition(this));
        if (hit is null || curve.Points.Count <= 2) return;
        curve.Points.Remove(hit);
        _hover = null;
        Changed();
        e.Handled = true;
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (_drag is null && _hover is not null) { _hover = null; InvalidateVisual(); }
    }

    private void Changed()
    {
        InvalidateVisual();
        PointsChanged?.Invoke(this, EventArgs.Empty);
    }
}

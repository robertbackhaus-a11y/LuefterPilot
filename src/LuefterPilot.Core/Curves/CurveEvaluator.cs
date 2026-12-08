using LuefterPilot.Core.Models;

namespace LuefterPilot.Core.Curves;

/// <summary>Berechnet aus Kurve + Sensorwerten einen Lüfterwert in Prozent.</summary>
public sealed class CurveEvaluator
{
    private const int MaxDepth = 8;
    private readonly Dictionary<string, double> _hysteresisState = new();
    private readonly Dictionary<string, double?> _lastInput = new();

    /// <summary>Zuletzt verwendeter (Hysterese-gefilterter) Eingangswert je Kurve, für die Anzeige.</summary>
    public double? GetLastInput(string curveId) => _lastInput.TryGetValue(curveId, out var v) ? v : null;

    /// <summary>
    /// Liefert den Prozentwert oder null, wenn ein benötigter Sensor fehlt
    /// (der Aufrufer schaltet dann auf Failsafe = 100 %).
    /// </summary>
    public double? Evaluate(CurveConfig curve, Func<string, float?> sensor,
        IReadOnlyDictionary<string, CurveConfig> allCurves) => Evaluate(curve, sensor, allCurves, 0);

    private double? Evaluate(CurveConfig curve, Func<string, float?> sensor,
        IReadOnlyDictionary<string, CurveConfig> allCurves, int depth)
    {
        if (depth > MaxDepth) return null; // Zyklus in Mix-Kurven

        switch (curve.Kind)
        {
            case CurveKind.Fixed:
                return Math.Clamp(curve.FixedPercent, 0, 100);

            case CurveKind.Graph:
            case CurveKind.Difference:
            {
                var t = Input(curve, sensor);
                return t is null ? null : Interpolate(curve.Points, t.Value);
            }

            case CurveKind.Linear:
            {
                var t = Input(curve, sensor);
                if (t is null) return null;
                var pts = new List<CurvePoint>
                {
                    new(curve.MinTemp, curve.MinPercent),
                    new(curve.MaxTemp, curve.MaxPercent),
                };
                return Interpolate(pts, t.Value);
            }

            case CurveKind.Mix:
            {
                var values = new List<double>();
                // Quellen ohne Wert (Sensor fehlt) werden übersprungen. Nur wenn keine
                // einzige Quelle einen Wert liefert, gilt der Mix als ausgefallen (Failsafe).
                foreach (var id in curve.SourceCurveIds)
                {
                    if (!allCurves.TryGetValue(id, out var src)) continue;
                    var v = Evaluate(src, sensor, allCurves, depth + 1);
                    if (v is not null) values.Add(v.Value);
                }
                if (values.Count == 0) return null;
                return curve.MixMode switch
                {
                    MixMode.Min => values.Min(),
                    MixMode.Average => values.Average(),
                    _ => values.Max(),
                };
            }
        }
        return null;
    }

    private double? Input(CurveConfig curve, Func<string, float?> sensor)
    {
        double? raw = null;
        if (curve.Kind == CurveKind.Difference)
        {
            if (curve.SensorId is { } a && sensor(a) is { } va && float.IsFinite(va)
                && curve.SensorId2 is { } b && sensor(b) is { } vb && float.IsFinite(vb))
                raw = va - vb;
        }
        else
        {
            // Höchster Wert aller Eingangssensoren (z. B. mehrere RAM-Module oder SSDs).
            foreach (var id in InputSensorIds(curve))
                if (sensor(id) is { } v && float.IsFinite(v) && (raw is null || v > raw))
                    raw = v;
        }

        if (raw is null)
        {
            _lastInput[curve.Id] = null;
            return null;
        }

        var filtered = ApplyHysteresis(curve.Id, raw.Value, curve.Hysteresis);
        _lastInput[curve.Id] = filtered;
        return filtered;
    }

    public static IEnumerable<string> InputSensorIds(CurveConfig curve)
    {
        if (curve.SensorId is { } a) yield return a;
        foreach (var id in curve.ExtraSensorIds)
            if (id != curve.SensorId) yield return id;
    }

    /// <summary>Steigende Werte gelten sofort, fallende erst nach Unterschreiten um 'hysteresis'.</summary>
    private double ApplyHysteresis(string id, double value, double hysteresis)
    {
        if (hysteresis <= 0 || !_hysteresisState.TryGetValue(id, out var last)
            || value > last || last - value >= hysteresis)
        {
            _hysteresisState[id] = value;
            return value;
        }
        return last;
    }

    /// <summary>Lineare Interpolation; außerhalb der Punkte wird der Randwert gehalten.</summary>
    public static double Interpolate(IReadOnlyList<CurvePoint> points, double t)
    {
        if (points.Count == 0) return 100;
        var pts = points.OrderBy(p => p.Temperature).ToList();
        if (t <= pts[0].Temperature) return Math.Clamp(pts[0].Percent, 0, 100);
        if (t >= pts[^1].Temperature) return Math.Clamp(pts[^1].Percent, 0, 100);
        for (int i = 1; i < pts.Count; i++)
        {
            var p0 = pts[i - 1];
            var p1 = pts[i];
            if (t > p1.Temperature) continue;
            var span = p1.Temperature - p0.Temperature;
            if (span <= 0) return Math.Clamp(p1.Percent, 0, 100);
            var f = (t - p0.Temperature) / span;
            return Math.Clamp(p0.Percent + f * (p1.Percent - p0.Percent), 0, 100);
        }
        return Math.Clamp(pts[^1].Percent, 0, 100);
    }
}

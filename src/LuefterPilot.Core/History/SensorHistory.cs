namespace LuefterPilot.Core.History;

/// <summary>Ein Messpunkt; Value = null bedeutet „Sensor lieferte keinen Wert“ (Lücke im Diagramm).</summary>
public readonly record struct Sample(DateTime Time, float? Value);

/// <summary>Kennzahlen eines Zeitraums.</summary>
public readonly record struct SeriesStats(double Min, double Max, double Average, int Count);

/// <summary>
/// Messwertverlauf eines Sensors im Arbeitsspeicher. Hält höchstens <see cref="MaxAge"/>
/// und nimmt nicht öfter als alle <see cref="MinSpacing"/> einen Wert auf,
/// damit auch 24 Stunden bei 250 ms Aktualisierung klein bleiben.
/// </summary>
public sealed class HistorySeries
{
    private readonly List<Sample> _items = new();
    private int _start;

    public HistorySeries(TimeSpan maxAge, TimeSpan minSpacing)
    {
        MaxAge = maxAge;
        MinSpacing = minSpacing;
    }

    public TimeSpan MaxAge { get; }
    public TimeSpan MinSpacing { get; }

    public int Count => _items.Count - _start;
    public Sample this[int index] => _items[_start + index];

    public void Add(DateTime time, float? value)
    {
        if (value is { } v && !float.IsFinite(v)) value = null;
        if (Count > 0)
        {
            var last = this[Count - 1];
            if (time < last.Time) Clear(); // Uhr zurückgestellt: neu beginnen
            else if (time - last.Time < MinSpacing) return;
        }
        _items.Add(new Sample(time, value));
        Trim(time);
    }

    public void Clear()
    {
        _items.Clear();
        _start = 0;
    }

    private void Trim(DateTime now)
    {
        var limit = now - MaxAge;
        while (_start < _items.Count && _items[_start].Time < limit) _start++;
        if (_start > 4096 && _start > _items.Count / 2)
        {
            _items.RemoveRange(0, _start);
            _start = 0;
        }
    }

    /// <summary>Index des ersten Punkts mit Time &gt;= from (binäre Suche).</summary>
    public int IndexFrom(DateTime from)
    {
        int lo = 0, hi = Count;
        while (lo < hi)
        {
            var mid = (lo + hi) / 2;
            if (this[mid].Time < from) lo = mid + 1; else hi = mid;
        }
        return lo;
    }

    /// <summary>Minimum, Maximum und Mittelwert seit <paramref name="from"/>; null ohne Messwerte.</summary>
    public SeriesStats? Stats(DateTime from)
    {
        double min = double.MaxValue, max = double.MinValue, sum = 0;
        var n = 0;
        for (var i = IndexFrom(from); i < Count; i++)
        {
            if (this[i].Value is not { } v) continue;
            if (v < min) min = v;
            if (v > max) max = v;
            sum += v;
            n++;
        }
        return n == 0 ? null : new SeriesStats(min, max, sum / n, n);
    }
}

/// <summary>Verläufe mehrerer Sensoren, nach Sensorkennung.</summary>
public sealed class SensorHistory
{
    private readonly Dictionary<string, HistorySeries> _series = new();

    public SensorHistory(TimeSpan? maxAge = null, TimeSpan? minSpacing = null)
    {
        MaxAge = maxAge ?? TimeSpan.FromHours(24);
        MinSpacing = minSpacing ?? TimeSpan.FromMilliseconds(900);
    }

    public TimeSpan MaxAge { get; }
    public TimeSpan MinSpacing { get; }

    public HistorySeries Get(string sensorId)
    {
        if (!_series.TryGetValue(sensorId, out var s))
            _series[sensorId] = s = new HistorySeries(MaxAge, MinSpacing);
        return s;
    }

    public void Record(string sensorId, DateTime time, float? value) => Get(sensorId).Add(time, value);
}

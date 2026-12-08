using System;
using System.Globalization;
using System.Windows.Data;

namespace LuefterPilot.ViewModels;

/// <summary>Kleine Konverter für Beschriftungen.</summary>
public static class Labels
{
    public static IValueConverter SensorLabel { get; } = new BoolLabel("Sensor A", "Sensor");

    private sealed class BoolLabel : IValueConverter
    {
        private readonly string _true, _false;
        public BoolLabel(string t, string f) { _true = t; _false = f; }
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
            value is true ? _true : _false;
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }
}

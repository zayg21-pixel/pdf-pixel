using PdfPixel.Color;
using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace PdfPixel.PdfPanel.Wpf.Converters;

/// <summary>
/// Converts a <see cref="PdfColor"/> of DeviceRGB components into an opaque frozen <see cref="SolidColorBrush"/>, or
/// leaves the target unset when there is no such color.
/// </summary>
public sealed class PdfColorBrushConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not PdfColor color || color.Components.Length != 3)
        {
            return DependencyProperty.UnsetValue;
        }

        ReadOnlySpan<float> components = color.Components.Span;
        System.Windows.Media.Color brushColor = System.Windows.Media.Color.FromRgb(
            ToByte(components[0]),
            ToByte(components[1]),
            ToByte(components[2]));

        SolidColorBrush brush = new(brushColor);
        brush.Freeze();

        return brush;
    }

    /// <inheritdoc />
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();

    private static byte ToByte(float component)
    {
        if (component <= 0f)
        {
            return 0;
        }

        if (component >= 1f)
        {
            return 255;
        }

        return (byte)Math.Round(component * 255f);
    }
}

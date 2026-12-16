using PdfPixel.Color;
using PdfPixel.Color.Paint;
using PdfPixel.Objects;
using PdfPixel.Snap.Color;
using PdfPixel.Snap.Painting;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Imaging;

/// <summary>
/// Paints a row of an image, its soft mask as the mask and its color key as its shape; a tint replaces its color when
/// the paint says so.
/// </summary>
internal sealed class SnapImagePainter : ISnapRowPainter, IDisposable
{
    private readonly PdfSnapSurface _surface;
    private readonly SnapImagePlacement _colors;
    private readonly int _imageComponentCount;
    private readonly bool _hasColorKey;
    private readonly SnapImagePlacement? _mask;
    private readonly PdfColor? _matte;
    private readonly PdfRange[]? _componentRanges;
    private readonly SnapColorConverter _converter;
    private readonly PdfPaint _paint;
    private readonly float[] _paintColor;
    private readonly float _paintAlpha;
    private readonly bool _takesPaintColor;
    private readonly ulong _keptComponents;
    private readonly float[] _colorValues;
    private readonly float[] _maskValues;

    /// <summary>
    /// Initializes a painter; <paramref name="colors"/> holds the image's components, followed by the color key's
    /// shape when it has one; <paramref name="componentRanges"/> bound the colors recovered from the matte.
    /// </summary>
    public SnapImagePainter(
        PdfSnapSurface surface,
        SnapImagePlacement colors,
        int imageComponentCount,
        SnapImagePlacement? mask,
        PdfColor? matte,
        PdfRange[]? componentRanges,
        SnapColorConverter converter,
        PdfPaint paint,
        float[] paintColor,
        float paintAlpha,
        bool takesPaintColor,
        ulong keptComponents,
        int width)
    {
        _surface = surface;
        _colors = colors;
        _imageComponentCount = imageComponentCount;
        _hasColorKey = colors.ChannelCount > imageComponentCount;
        _mask = mask;
        _matte = matte;
        _componentRanges = componentRanges;
        _converter = converter;
        _paint = paint;
        _paintColor = paintColor;
        _paintAlpha = paintAlpha;
        _takesPaintColor = takesPaintColor;
        _keptComponents = keptComponents;
        _colorValues = new float[width * colors.ChannelCount];
        _maskValues = new float[width];
    }

    /// <inheritdoc />
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void PaintRow(int y, int left, int count, in SnapRowValues coverage)
    {
        int channelCount = _colors.ChannelCount;
        Span<float> values = _colorValues.AsSpan(0, count * channelCount);
        Span<float> maskValues = _maskValues.AsSpan(0, count);
        Span<float> colors = _surface.GetRowColors(count);
        Span<float> keyShapes = _surface.GetRowObjectShapes(count);

        _colors.ReadRow(y, left, values);
        _mask?.ReadRow(y, left, maskValues);

        if (_hasColorKey)
        {
            ReadKeyShapes(values, keyShapes, channelCount, count);
        }

        if (!_takesPaintColor)
        {
            if (_matte != null)
            {
                Unblend(values, maskValues, _matte.Value.Components.Span, channelCount, count);
            }

            _converter.ConvertRow(values, channelCount, colors, count);
        }

        SnapRowValues colorValues;

        if (_takesPaintColor)
        {
            colorValues = new SnapRowValues(_paintColor, true);
        }
        else
        {
            colorValues = new SnapRowValues(colors, false);
        }

        SnapRowValues shapes = SnapRowValues.One;

        if (_hasColorKey)
        {
            shapes = new SnapRowValues(keyShapes, false);
        }

        if (_mask != null)
        {
            _surface.PaintRow(y, left, count, coverage, colorValues, shapes, shapes, _paintAlpha, _paint, _keptComponents, new SnapRowValues(maskValues, false));
        }
        else
        {
            _surface.PaintRow(y, left, count, coverage, colorValues, shapes, shapes, _paintAlpha, _paint, _keptComponents);
        }
    }

    /// <summary>
    /// Recovers, in place, the colors of <paramref name="count"/> pixels preblended with the matte (ISO 32000-2 11.6.5.2):
    /// c = m + (c' - m) / a, within the range of each component.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private void Unblend(in Span<float> values, in ReadOnlySpan<float> alphas, in ReadOnlySpan<float> matteComponents, int channelCount, int count)
    {
        if (_componentRanges == null)
        {
            return;
        }

        ref float components = ref MemoryMarshal.GetReference(values);

        for (int index = 0; index < count; index++)
        {
            float alpha = alphas[index];
            float inverseAlpha = (alpha > 0) ? 1 / alpha : 0;

            for (int component = 0; component < _imageComponentCount; component++)
            {
                float matte = matteComponents[component];
                float unblended = matte + ((Unsafe.Add(ref components, component) - matte) * inverseAlpha);
                PdfRange range = _componentRanges[component];
                Unsafe.Add(ref components, component) = Math.Max(range.Min, Math.Min(range.Max, unblended));
            }

            components = ref Unsafe.Add(ref components, channelCount);
        }
    }

    /// <summary>
    /// Writes the color key's shape, the value after the image's components, of each of <paramref name="count"/>
    /// pixels of <paramref name="values"/> into <paramref name="keyShapes"/>.
    /// </summary>
    private void ReadKeyShapes(in ReadOnlySpan<float> values, in Span<float> keyShapes, int channelCount, int count)
    {
        ref float keyShape = ref Unsafe.Add(ref MemoryMarshal.GetReference(values), _imageComponentCount);

        for (int index = 0; index < count; index++)
        {
            keyShapes[index] = keyShape;
            keyShape = ref Unsafe.Add(ref keyShape, channelCount);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _colors.Dispose();
        _mask?.Dispose();
    }
}

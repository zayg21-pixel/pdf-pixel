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
    private readonly float[] _unblended;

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
        _unblended = new float[imageComponentCount];
    }

    /// <inheritdoc />
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void PaintRow(int y, int left, int count, in SnapRowValues coverage)
    {
        int channelCount = _colors.ChannelCount;
        int componentCount = _surface.ComponentCount;
        Span<float> values = _colorValues.AsSpan(0, count * channelCount);
        Span<float> maskValues = _maskValues.AsSpan(0, count);
        Span<float> colors = _surface.GetRowColors(count);
        Span<float> keyShapes = _surface.GetRowObjectShapes(count);

        _colors.ReadRow(y, left, values);
        _mask?.ReadRow(y, left, maskValues);

        var colorByteCount = (uint)(componentCount * sizeof(float));
        ref float pixelCoverage = ref MemoryMarshal.GetReference(coverage.Values);
        int coverageStep = coverage.Step;
        ref float keyShape = ref MemoryMarshal.GetReference(keyShapes);
        ref float value = ref MemoryMarshal.GetReference(values);
        ref float maskValue = ref MemoryMarshal.GetReference(maskValues);
        ref float color = ref MemoryMarshal.GetReference(colors);
        ref float convertedValue = ref value;
        ref float convertedColor = ref color;
        var hasConvertedColor = false;
        ReadOnlySpan<float> matte = default;

        if (_matte != null)
        {
            matte = _matte.Value.Components.Span;
        }

        for (int index = 0; index < count; index++)
        {
            float pixelShape = pixelCoverage;

            if (_hasColorKey)
            {
                keyShape = Unsafe.Add(ref value, _imageComponentCount);
                pixelShape *= keyShape;
            }

            if (pixelShape > 0 && !_takesPaintColor)
            {
                if (_matte != null)
                {
                    Unblend(ref value, maskValue, matte);
                    _converter.Convert(ref _unblended[0], ref color);
                }
                else if (hasConvertedColor && SnapComponents.AreEqual(ref value, ref convertedValue, _imageComponentCount))
                {
                    Unsafe.CopyBlockUnaligned(ref Unsafe.As<float, byte>(ref color), ref Unsafe.As<float, byte>(ref convertedColor), colorByteCount);
                }
                else
                {
                    _converter.Convert(ref value, ref color);
                    convertedValue = ref value;
                    convertedColor = ref color;
                    hasConvertedColor = true;
                }
            }

            pixelCoverage = ref Unsafe.Add(ref pixelCoverage, coverageStep);
            keyShape = ref Unsafe.Add(ref keyShape, 1);
            value = ref Unsafe.Add(ref value, channelCount);
            maskValue = ref Unsafe.Add(ref maskValue, 1);
            color = ref Unsafe.Add(ref color, componentCount);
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
    /// Recovers colors preblended with the matte (ISO 32000-2 11.6.5.2): c = m + (c' - m) / a, within the range of each
    /// component.
    /// </summary>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private void Unblend(ref float components, float alpha, in ReadOnlySpan<float> matteComponents)
    {
        if (_componentRanges == null)
        {
            return;
        }

        float inverseAlpha = (alpha > 0) ? 1 / alpha : 0;

        for (int component = 0; component < _imageComponentCount; component++)
        {
            float matte = matteComponents[component];
            float unblended = matte + ((Unsafe.Add(ref components, component) - matte) * inverseAlpha);
            PdfRange range = _componentRanges[component];
            _unblended[component] = Math.Max(range.Min, Math.Min(range.Max, unblended));
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _colors.Dispose();
        _mask?.Dispose();
    }
}

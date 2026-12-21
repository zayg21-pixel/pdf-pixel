using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.Memory;
using PdfPixel.Rendering;
using PdfPixel.Snap.Color;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Transparency;

/// <summary>
/// A transparency group being painted (ISO 32000-2 11.4): its result is premultiplied float samples in its blending
/// space, kept with the group shape when asked and, when it has a backdrop, the group alpha. A non-isolated group over
/// a transparent backdrop is stored as isolated (11.4.5). The result is the caller's: disposing the layer returns only
/// its working planes.
/// </summary>
internal sealed partial class SnapLayer : IDisposable
{
    private const int ResultBitsPerComponent = 32;

    private readonly int _componentCount;
    private readonly int _pixelStride;
    private readonly SnapLayerPixels _pixels;
    private readonly PdfMemoryBlock? _groupAlpha;
    private readonly PdfMemoryBlock? _groupShape;
    private readonly SnapLayer? _backdropSource;
    private readonly PdfIntegerRectangle _backdropBounds;
    private readonly SnapScratchBuffer _scratch;
    private readonly PdfSnapCache _cache;
    private readonly SnapRowSpans _rowSpans;

    private SnapLayer(
        PdfImageSamples result,
        in PdfIntegerRectangle bounds,
        SnapLayerGroup group,
        SnapLayer? parent,
        SnapScratchBuffer scratch,
        PdfSnapCache cache,
        bool keepsShape,
        in PdfIntegerRectangle painted)
    {
        if (group == null)
        {
            throw new ArgumentNullException(nameof(group));
        }

        Bounds = GetLayerBounds(bounds);
        _scratch = scratch ?? throw new ArgumentNullException(nameof(scratch));
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));

        Parent = parent;
        Knockout = group.Knockout;
        ColorSpace = group.ColorSpace;
        DeviceColorMapping = group.DeviceColorMapping;
        SpotColorants = group.SpotColorants;

        _componentCount = group.ComponentCount;
        _pixelStride = _componentCount + 1;
        _pixels = new SnapLayerPixels(result, Bounds, _componentCount);
        _rowSpans = new SnapRowSpans(Bounds, _scratch.MemoryPool);
        Result = result;

        int pixelCount = Bounds.Width * Bounds.Height;
        _backdropBounds = PdfIntegerRectangle.Empty;

        if (keepsShape)
        {
            _groupShape = RentPlane(pixelCount);
        }

        if (!group.Isolated && parent != null)
        {
            _backdropBounds = GetOverlap(Bounds, parent.BackdropBounds);
        }

        Isolated = _backdropBounds.IsEmpty;

        if (!Isolated && parent != null)
        {
            _backdropSource = parent;

            if (parent.Knockout)
            {
                _backdropSource = parent._backdropSource;
            }

            _groupAlpha = RentPlane(pixelCount);
            CopyInitialBackdrop();
            _rowSpans.AddPainted(_backdropBounds);
        }
        else
        {
            _rowSpans.Add(painted);
        }
    }

    public PdfIntegerRectangle Bounds { get; }

    /// <summary>
    /// Gets the layer the layer was opened in, or <see langword="null"/> for a root.
    /// </summary>
    public SnapLayer? Parent { get; }

    /// <summary>
    /// Gets the layer's result: premultiplied float samples of its components and alpha, the size of
    /// <see cref="Bounds"/>.
    /// </summary>
    public PdfImageSamples Result { get; }

    /// <summary>
    /// Gets the blending color space the layer composites in.
    /// </summary>
    public PdfColorSpaceConverter ColorSpace { get; }

    /// <summary>
    /// Gets or sets the color spaces device colors of <see cref="ColorSpace"/> are interpreted in.
    /// </summary>
    public PdfDeviceColorMapping DeviceColorMapping { get; set; }

    /// <summary>
    /// Gets the spot colorants the layer keeps after the components of its color space.
    /// </summary>
    public SnapSpotColorants SpotColorants { get; }

    /// <summary>
    /// Gets the number of color components of the layer, spot colorants included.
    /// </summary>
    public int ComponentCount
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _componentCount;
    }

    /// <summary>
    /// Gets whether the layer composites against a transparent initial backdrop.
    /// </summary>
    public bool Isolated { get; }

    /// <summary>
    /// Gets the pixels where a child group's backdrop may not be transparent: those painted so far or, in a knockout
    /// group, those of its own initial backdrop.
    /// </summary>
    public PdfIntegerRectangle BackdropBounds
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => Knockout ? _backdropBounds : _rowSpans.PaintedBounds;
    }

    /// <summary>
    /// Gets the pixels painted so far, initial backdrop included; every pixel outside is transparent.
    /// </summary>
    public PdfIntegerRectangle PaintedBounds
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _rowSpans.PaintedBounds;
    }

    /// <summary>
    /// Gets the pixels the layer's own elements painted.
    /// </summary>
    public PdfIntegerRectangle ElementBounds
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _rowSpans.ElementBounds;
    }

    public bool Knockout { get; }

    /// <summary>
    /// Gets whether the layer stores its group shape; a layer that does not is composited with shape 1, as an image.
    /// </summary>
    public bool KeepsShape
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _groupShape != null;
    }

    /// <summary>
    /// Gets whether compositing a group into the layer reads the group's shape: the layer keeps its own group shape or
    /// is a knockout group.
    /// </summary>
    public bool ReadsGroupShape
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => KeepsShape || Knockout;
    }

    /// <summary>
    /// Returns the converter of <paramref name="paint"/> into the layer's components, device colors of the paint
    /// interpreted in the color spaces <paramref name="mapping"/> gives them, then <paramref name="transferFunction"/>
    /// applied when there is one.
    /// </summary>
    public SnapColorConverter GetConverter(PdfPaint paint, PdfDeviceColorMapping mapping, PdfTransferFunction? transferFunction)
        => GetConverter(paint, mapping, SnapSpotColorants.Empty, transferFunction);

    /// <summary>
    /// Returns the converter of <paramref name="paint"/>, followed by <paramref name="spotColorants"/>, into the layer's
    /// components, device colors of the paint interpreted in the color spaces <paramref name="mapping"/> gives them,
    /// then <paramref name="transferFunction"/> applied when there is one.
    /// </summary>
    private SnapColorConverter GetConverter(
        PdfPaint paint,
        PdfDeviceColorMapping mapping,
        SnapSpotColorants spotColorants,
        PdfTransferFunction? transferFunction)
    {
        SnapColorConverterKey key = new(
            paint.ColorSpace,
            mapping,
            spotColorants,
            paint.RenderingIntent,
            paint.UseBlackPointCompensation,
            transferFunction,
            ColorSpace,
            DeviceColorMapping,
            SpotColorants);

        return _cache.GetColorConverter(key);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void MarkPainted(int y, int left, int count) => _rowSpans.Add(y, left, left + count);

    /// <summary>
    /// Returns the group shapes of a run, empty when the layer does not keep its group shape.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Span<float> GetGroupShapes(int firstPixel, int count)
    {
        if (_groupShape == null)
        {
            return Span<float>.Empty;
        }
        else
        {
            return AsFloats(_groupShape.Value, firstPixel, count);
        }
    }

    /// <summary>
    /// Returns the group alphas of a run, empty when the layer has no group alpha.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Span<float> GetGroupAlphas(int firstPixel, int count)
    {
        if (_groupAlpha == null)
        {
            return Span<float>.Empty;
        }
        else
        {
            return AsFloats(_groupAlpha.Value, firstPixel, count);
        }
    }

    /// <summary>
    /// Returns the <paramref name="count"/> values of a plane row from <paramref name="offset"/>, empty when the layer
    /// does not keep the plane.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Span<float> SliceRow(in Span<float> values, int offset, int count)
    {
        if (values.IsEmpty)
        {
            return values;
        }
        else
        {
            return values.Slice(offset, count);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private int GetPixelIndex(int x, int y) => ((y - Bounds.Top) * Bounds.Width) + (x - Bounds.Left);

    /// <summary>
    /// Rents a block of <paramref name="valueCount"/> cleared float values from the scratch buffer.
    /// </summary>
    private PdfMemoryBlock RentPlane(int valueCount)
    {
        PdfMemoryBlock block = _scratch.MemoryPool.Rent(valueCount * sizeof(float), (int)PdfSnapMemoryCategory.Layers);
        block.Span.Clear();

        return block;
    }

    /// <summary>
    /// Opens <paramref name="group"/> over <paramref name="bounds"/> as an element composited later, keeping its group
    /// shape when <paramref name="keepsShape"/> is set, in <paramref name="result"/>, the caller's, which it sets to the
    /// initial backdrop: taken from <paramref name="parent"/> for a non-isolated group, transparent otherwise.
    /// </summary>
    public static SnapLayer OpenElement(
        PdfImageSamples result,
        in PdfIntegerRectangle bounds,
        SnapLayerGroup group,
        SnapLayer? parent,
        bool keepsShape,
        SnapScratchBuffer scratch,
        PdfSnapCache cache)
    {
        SnapLayer layer = new(result, bounds, group, parent, scratch, cache, keepsShape, PdfIntegerRectangle.Empty);

        if (layer.Isolated)
        {
            result.Clear();
        }

        return layer;
    }

    /// <summary>
    /// Opens <paramref name="group"/> over <paramref name="bounds"/> as a canvas read as it is, without a parent, on
    /// <paramref name="result"/>, the caller's, as it holds it: painted over <paramref name="painted"/> by the layer's own
    /// elements, transparent elsewhere.
    /// </summary>
    public static SnapLayer OpenCanvas(
        PdfImageSamples result,
        in PdfIntegerRectangle bounds,
        SnapLayerGroup group,
        in PdfIntegerRectangle painted,
        SnapScratchBuffer scratch,
        PdfSnapCache cache)
    {
        return new(result, bounds, group, parent: null, scratch, cache, keepsShape: false, painted);
    }

    /// <summary>
    /// Creates the result of a layer of <paramref name="group"/> over <paramref name="bounds"/> in
    /// <paramref name="block"/>, at least <see cref="GetResultLength"/> bytes long: premultiplied float samples of the
    /// group's components and alpha, holding what the block holds.
    /// </summary>
    public static PdfImageSamples CreateResult(in PdfIntegerRectangle bounds, SnapLayerGroup group, in Memory<byte> block)
    {
        if (group == null)
        {
            throw new ArgumentNullException(nameof(group));
        }

        PdfIntegerRectangle layerBounds = GetLayerBounds(bounds);
        PdfImageChannel[] channels = SnapLayerPixels.CreateLayerChannels(group.ComponentCount);

        return new PdfImageSamples(block, layerBounds.Width, layerBounds.Height, PdfImageSampleFormat.Float, ResultBitsPerComponent, channels, isPremultiplied: true);
    }

    /// <summary>
    /// Returns the number of bytes the result of a layer of <paramref name="group"/> over <paramref name="bounds"/>
    /// holds.
    /// </summary>
    public static int GetResultLength(in PdfIntegerRectangle bounds, SnapLayerGroup group)
    {
        if (group == null)
        {
            throw new ArgumentNullException(nameof(group));
        }

        PdfIntegerRectangle layerBounds = GetLayerBounds(bounds);

        return layerBounds.Width * layerBounds.Height * (group.ComponentCount + 1) * sizeof(float);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static PdfIntegerRectangle GetOverlap(in PdfIntegerRectangle first, in PdfIntegerRectangle second)
    {
        PdfIntegerRectangle overlap = PdfIntegerRectangle.Intersect(first, second);

        if (overlap.HasArea)
        {
            return overlap;
        }
        else
        {
            return PdfIntegerRectangle.Empty;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Span<float> AsFloats(scoped in PdfMemoryBlock block, int firstValue, int valueCount)
        => MemoryMarshal.Cast<byte, float>(block.Span).Slice(firstValue, valueCount);

    /// <summary>
    /// Returns the bounds a layer opened over <paramref name="bounds"/> covers: empty when they hold no pixel.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static PdfIntegerRectangle GetLayerBounds(in PdfIntegerRectangle bounds)
    {
        if (bounds.HasArea)
        {
            return bounds;
        }
        else
        {
            return PdfIntegerRectangle.Empty;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _groupAlpha?.Dispose();
        _groupShape?.Dispose();
        _rowSpans.Dispose();
    }
}

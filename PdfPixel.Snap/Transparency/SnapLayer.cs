using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.Memory;
using PdfPixel.Snap.Color;
using System;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Transparency;

/// <summary>
/// A transparency group being painted (ISO 32000-2 11.4): its result is premultiplied float samples in its blending
/// space, kept with the group shape and, when it has a backdrop, the group alpha and initial backdrop. A non-isolated
/// group over a transparent backdrop is stored as isolated (11.4.5). The result is the caller's: disposing the layer
/// returns only its working planes.
/// </summary>
internal sealed partial class SnapLayer : IDisposable
{
    private const int ResultBitsPerComponent = 32;

    private readonly int _componentCount;
    private readonly int _pixelStride;
    private readonly SnapLayerPixels _pixels;
    private readonly PdfMemoryBlock? _groupAlpha;
    private readonly PdfMemoryBlock? _groupShape;
    private readonly PdfMemoryBlock? _backdrop;
    private readonly PdfIntegerRectangle _backdropBounds;
    private readonly SnapScratchBuffer _scratch;
    private readonly PdfSnapCache _cache;
    private PdfDeviceProfiles _deviceProfiles;
    private PdfIntegerRectangle _paintedBounds;
    private PdfIntegerRectangle _elementBounds;

    private SnapLayer(
        PdfImageSamples result,
        in PdfIntegerRectangle bounds,
        SnapLayerGroup group,
        SnapLayer? parent,
        SnapScratchBuffer scratch,
        PdfSnapCache cache,
        PdfDeviceProfiles deviceProfiles,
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
        _deviceProfiles = deviceProfiles ?? throw new ArgumentNullException(nameof(deviceProfiles));

        Parent = parent;
        Knockout = group.Knockout;
        ColorSpace = group.ColorSpace;

        _componentCount = ColorSpace.Components;
        _pixelStride = _componentCount + 1;
        _pixels = new SnapLayerPixels(result, Bounds, _componentCount);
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
            PdfMemoryBlock backdrop = _scratch.MemoryPool.Rent(pixelCount * _pixelStride * sizeof(float), (int)PdfSnapMemoryCategory.Layers);

            _groupAlpha = RentPlane(pixelCount);
            _backdrop = backdrop;
            CopyInitialBackdrop(parent, backdrop);
            _paintedBounds = _backdropBounds;
            _elementBounds = PdfIntegerRectangle.Empty;
        }
        else
        {
            _paintedBounds = painted;
            _elementBounds = painted;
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
    /// Gets whether the layer composites against a transparent initial backdrop.
    /// </summary>
    public bool Isolated { get; }

    /// <summary>
    /// Gets the pixels where a child group's backdrop may not be transparent: those painted so far or, in a knockout
    /// group, those of its own initial backdrop.
    /// </summary>
    public PdfIntegerRectangle BackdropBounds => Knockout ? _backdropBounds : _paintedBounds;

    /// <summary>
    /// Gets the pixels painted so far, initial backdrop included; every pixel outside is transparent.
    /// </summary>
    public PdfIntegerRectangle PaintedBounds => _paintedBounds;

    /// <summary>
    /// Gets the pixels the layer's own elements painted.
    /// </summary>
    public PdfIntegerRectangle ElementBounds => _elementBounds;

    public bool Knockout { get; }

    /// <summary>
    /// Gets whether the layer stores its group shape; a layer that does not is composited with shape 1, as an image.
    /// </summary>
    public bool KeepsShape => _groupShape != null;

    public SnapColorConverter GetConverter(PdfPaint paint) => _cache.GetColorConverter(paint, ColorSpace, _deviceProfiles);

    /// <summary>
    /// Converts device colors through <paramref name="deviceProfiles"/> from now on.
    /// </summary>
    public void UpdateDeviceProfiles(PdfDeviceProfiles deviceProfiles) => _deviceProfiles = deviceProfiles ?? throw new ArgumentNullException(nameof(deviceProfiles));

    private void MarkPainted(int y, int left, int count)
    {
        _paintedBounds = Widen(_paintedBounds, y, left, left + count);
        _elementBounds = Widen(_elementBounds, y, left, left + count);
    }

    /// <summary>
    /// Returns the group shapes of a run, empty when the layer does not keep its group shape.
    /// </summary>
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

    private int GetPixelIndex(int x, int y) => ((y - Bounds.Top) * Bounds.Width) + (x - Bounds.Left);

    /// <summary>
    /// Rents a block of <paramref name="valueCount"/> cleared float values from the scratch buffer.
    /// </summary>
    private PdfMemoryBlock RentPlane(int valueCount)
    {
        PdfMemoryBlock block = _scratch.MemoryPool.Rent(valueCount * sizeof(float), (int)PdfSnapMemoryCategory.Layers);
        block.Memory.Span.Clear();

        return block;
    }

    /// <summary>
    /// Opens <paramref name="group"/> over <paramref name="bounds"/> as an element composited later, keeping its group
    /// shape, in <paramref name="result"/>, the caller's, which it sets to the initial backdrop: taken from
    /// <paramref name="parent"/> for a non-isolated group, transparent otherwise.
    /// </summary>
    public static SnapLayer OpenElement(
        PdfImageSamples result,
        in PdfIntegerRectangle bounds,
        SnapLayerGroup group,
        SnapLayer? parent,
        SnapScratchBuffer scratch,
        PdfSnapCache cache,
        PdfDeviceProfiles deviceProfiles)
    {
        SnapLayer layer = new(result, bounds, group, parent, scratch, cache, deviceProfiles, keepsShape: true, PdfIntegerRectangle.Empty);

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
        PdfSnapCache cache,
        PdfDeviceProfiles deviceProfiles)
    {
        return new(result, bounds, group, parent: null, scratch, cache, deviceProfiles, keepsShape: false, painted);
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
        PdfImageChannel[] channels = SnapLayerPixels.CreateLayerChannels(group.ColorSpace.Components);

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

        return layerBounds.Width * layerBounds.Height * (group.ColorSpace.Components + 1) * sizeof(float);
    }

    private static PdfIntegerRectangle Widen(in PdfIntegerRectangle bounds, int y, int left, int right)
    {
        if (bounds.IsEmpty)
        {
            return new PdfIntegerRectangle(left, y, right, y + 1);
        }
        else if (left < bounds.Left || right > bounds.Right || y < bounds.Top || y >= bounds.Bottom)
        {
            return new PdfIntegerRectangle(
                Math.Min(left, bounds.Left),
                Math.Min(y, bounds.Top),
                Math.Max(right, bounds.Right),
                Math.Max(y + 1, bounds.Bottom));
        }
        else
        {
            return bounds;
        }
    }

    private static PdfIntegerRectangle GetOverlap(in PdfIntegerRectangle first, in PdfIntegerRectangle second)
    {
        PdfIntegerRectangle overlap = PdfIntegerRectangle.Intersect(first, second);

        if (overlap.Width > 0 && overlap.Height > 0)
        {
            return overlap;
        }
        else
        {
            return PdfIntegerRectangle.Empty;
        }
    }

    private static Span<float> AsFloats(scoped in PdfMemoryBlock block, int firstValue, int valueCount)
        => MemoryMarshal.Cast<byte, float>(block.Memory.Span).Slice(firstValue, valueCount);

    /// <summary>
    /// Returns the bounds a layer opened over <paramref name="bounds"/> covers: empty when they hold no pixel.
    /// </summary>
    private static PdfIntegerRectangle GetLayerBounds(in PdfIntegerRectangle bounds)
    {
        if (bounds.Width > 0 && bounds.Height > 0)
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
        _backdrop?.Dispose();
        _groupAlpha?.Dispose();
        _groupShape?.Dispose();
    }
}

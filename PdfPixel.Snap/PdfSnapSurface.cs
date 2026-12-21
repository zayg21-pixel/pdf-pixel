using Microsoft.Extensions.Logging;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Commands.Execution;
using PdfPixel.Content;
using PdfPixel.Geometry;
using PdfPixel.Imaging.Decoding;
using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.Memory;
using PdfPixel.Snap.Color;
using PdfPixel.Snap.Rasterization;
using PdfPixel.Snap.Text;
using PdfPixel.Snap.Transparency;
using PdfPixel.Tagging;
using PdfPixel.Transparency;
using System;
using System.Collections.Generic;

namespace PdfPixel.Snap;

/// <summary>
/// A CPU rasterizer drawing recorded PDF commands onto a surface of <see cref="Width"/> by
/// <see cref="Height"/> pixels; other regions of a page are moved onto it with a matrix. A surface takes no lock: the
/// surfaces drawing one document's content, or sharing one <see cref="PdfSnapCache"/>, draw on one thread at a time.
/// </summary>
public sealed partial class PdfSnapSurface : IPdfCommandProcessor, IDisposable
{
    // Pixels by which bounds are widened before skipping what lies outside the draw limits.
    private const float DrawLimitsMargin = 2;

    // The paint a group is composited with when the PDF gives it none: Normal, opaque, the default color conversion.
    private static readonly PdfPaint DefaultGroupPaint = new(PdfPaintStyle.Fill);

    // The opaque color the content of an uncolored Type 3 glyph is drawn in when its coverage is rasterized.
    private static readonly PdfPaint Type3StencilTintPaint = new(PdfPaintStyle.Fill);

    // The group of a text object under text knockout (ISO 32000-2 9.3.8).
    private static readonly PdfTransparencyGroupContext TextObjectGroup = new(null, isolated: false, knockout: true);

    // The group the content of a colored Type 3 glyph kept as a raster is drawn in, in the color space of its target.
    private static readonly PdfTransparencyGroupContext Type3RasterGroup = new(null, isolated: true, knockout: false);

    private readonly ILogger<PdfSnapSurface> _logger;
    private readonly PdfSnapCache _cache;
    private readonly Stack<SnapGraphicsState> _savedStates = [];
    private readonly SnapLayer _root;
    private readonly PdfMemoryBlock? _rootBlock;
    private float[] _sourceColor = [];
    private float[] _groupColor = [];
    private PdfCommandExecutionContext _executionContext;
    private SnapGraphicsState _state;

    /// <summary>
    /// Initializes a surface of <paramref name="width"/> by <paramref name="height"/> pixels created with
    /// <paramref name="parameters"/>, drawing with <paramref name="executionContext"/>; its pixels are undefined until
    /// an opaque paint covers them.
    /// </summary>
    /// <param name="width">Width in pixels; zero for a surface that draws nothing.</param>
    /// <param name="height">Height in pixels; zero for a surface that draws nothing.</param>
    /// <param name="parameters">What the surface keeps for its lifetime: its root color space and memory pool.</param>
    /// <param name="executionContext">The execution context commands are drawn with.</param>
    /// <param name="logger">The logger failed and unsupported commands are reported to.</param>
    public PdfSnapSurface(int width, int height, PdfSnapSurfaceParameters parameters, PdfCommandExecutionContext executionContext, ILogger<PdfSnapSurface> logger)
        : this(width, height, RentRootBlock(width, height, parameters, executionContext), parameters, executionContext, logger)
    {
    }

    /// <summary>
    /// Initializes a surface drawing onto <paramref name="samples"/>, created with <paramref name="parameters"/>,
    /// drawing with <paramref name="executionContext"/>; what the samples hold is kept as already painted.
    /// </summary>
    /// <param name="samples">
    /// The samples drawn onto, the size of the surface, owned by the caller; zero-sized for a surface that draws nothing.
    /// </param>
    /// <param name="parameters">What the surface keeps for its lifetime: its root color space and memory pool.</param>
    /// <param name="executionContext">The execution context commands are drawn with.</param>
    /// <param name="logger">The logger failed and unsupported commands are reported to.</param>
    public PdfSnapSurface(PdfImageSamples samples, PdfSnapSurfaceParameters parameters, PdfCommandExecutionContext executionContext, ILogger<PdfSnapSurface> logger)
        : this(GetCallerSamples(samples ?? throw new ArgumentNullException(nameof(samples))), rootBlock: null, parameters, executionContext, logger)
    {
    }

    private PdfSnapSurface(int width, int height, in PdfMemoryBlock rootBlock, PdfSnapSurfaceParameters parameters, PdfCommandExecutionContext executionContext, ILogger<PdfSnapSurface> logger)
        : this(CreateRootResult(width, height, rootBlock, parameters, executionContext), rootBlock, parameters, executionContext, logger)
    {
    }

    private PdfSnapSurface(PdfImageSamples rootSamples, PdfMemoryBlock? rootBlock, PdfSnapSurfaceParameters parameters, PdfCommandExecutionContext executionContext, ILogger<PdfSnapSurface> logger)
    {
        if (parameters == null)
        {
            throw new ArgumentNullException(nameof(parameters));
        }

        Width = rootSamples.Width;
        Height = rootSamples.Height;
        Scratch = new SnapScratchBuffer(parameters.MemoryPool);
        Rasterizer = new SnapRasterizer(parameters.MemoryPool);
        _cache = parameters.Cache;
        _executionContext = executionContext ?? throw new ArgumentNullException(nameof(executionContext));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        PdfIntegerRectangle rootBounds = new(0, 0, Width, Height);
        SnapLayerGroup resolvedRootGroup = ResolveRootGroup(parameters, _executionContext);
        _rootBlock = rootBlock;
        _root = SnapLayer.OpenCanvas(rootSamples, rootBounds, resolvedRootGroup, rootBounds, Scratch, _cache);
        _state = new SnapGraphicsState(_root, executionContext.Parameters.DeviceColorMapping, executionContext.VisibleRegion);
    }

    /// <summary>
    /// Gets the width of the surface in pixels.
    /// </summary>
    public int Width { get; }

    /// <summary>
    /// Gets the height of the surface in pixels.
    /// </summary>
    public int Height { get; }

    /// <summary>
    /// Gets whether the surface has no pixels: it draws nothing and only follows the content of the commands.
    /// </summary>
    private bool IsEmpty => Width == 0 || Height == 0;

    internal SnapScratchBuffer Scratch { get; }

    internal SnapRasterizer Rasterizer { get; }

    /// <summary>
    /// Draws commands with <paramref name="executionContext"/> from now on, keeping what was painted.
    /// </summary>
    /// <param name="executionContext">The execution context commands are drawn with.</param>
    public void UpdateContext(PdfCommandExecutionContext executionContext)
    {
        if (executionContext == null)
        {
            throw new ArgumentNullException(nameof(executionContext));
        }

        if (!ReferenceEquals(_state.Target, _root))
        {
            throw new InvalidOperationException("The execution context can only be updated outside groups.");
        }

        _executionContext = executionContext;
        _state.VisibleRegion = executionContext.VisibleRegion;
        _state.Host.DeviceColorMapping = executionContext.Parameters.DeviceColorMapping;
        _root.DeviceColorMapping = executionContext.Parameters.DeviceColorMapping;
    }

    /// <summary>
    /// Clears all drawing state; the caller restarts the scopes and the content tree with
    /// <see cref="PdfContentScopeState.Reset"/> and <see cref="PdfContentTreeBuilder.Reset"/>.
    /// </summary>
    public void Reset()
    {
        DisposeStates();
        _savedStates.Clear();
        _state = new SnapGraphicsState(_root, _executionContext.Parameters.DeviceColorMapping, _executionContext.VisibleRegion);
    }

    /// <summary>
    /// Saves the current matrix, clip and drawing state, restored by the matching <see cref="Restore"/>.
    /// </summary>
    public void Save()
    {
        _savedStates.Push(_state);
        _state = _state.Clone();
    }

    /// <summary>
    /// Restores the state of the last <see cref="Save"/>; does nothing when there is none.
    /// </summary>
    public void Restore()
    {
        if (_savedStates.Count == 0)
        {
            return;
        }

        _state.Dispose();
        _state = _savedStates.Pop();

        SnapTextObject? textObject = _state.Host.TextObject;

        if (textObject?.Group != null && ReferenceEquals(_state.Target, textObject.Parent))
        {
            _state.Target = textObject.Group;
        }
    }

    /// <summary>
    /// Concatenates <paramref name="matrix"/> onto the current matrix.
    /// </summary>
    /// <param name="matrix">The matrix applied before the current one.</param>
    public void Concat(in PdfMatrix matrix) => _state.DeviceMatrix = _state.DeviceMatrix.PreConcat(matrix);

    /// <summary>
    /// Returns the isolated, non-knockout group the root layer of a surface composites in, its device colors interpreted
    /// in the root mapping of <paramref name="executionContext"/>.
    /// </summary>
    private static SnapLayerGroup ResolveRootGroup(PdfSnapSurfaceParameters parameters, PdfCommandExecutionContext executionContext)
    {
        PdfTransparencyGroupContext rootGroup = new(parameters.RootColorSpace, isolated: true, knockout: false);

        return SnapLayerGroup.Resolve(rootGroup, parent: null, executionContext.Parameters.DeviceColorMapping);
    }

    /// <summary>
    /// Returns the samples a caller hands a surface to draw onto.
    /// </summary>
    private static PdfImageSamples GetCallerSamples(PdfImageSamples samples)
    {
        if (samples.HasAlpha && !samples.IsPremultiplied)
        {
            throw new NotSupportedException("Samples with alpha are drawn on only when it is premultiplied.");
        }

        return samples;
    }

    /// <summary>
    /// Rents the block of the root a surface of <paramref name="width"/> by <paramref name="height"/>
    /// pixels owns.
    /// </summary>
    private static PdfMemoryBlock RentRootBlock(int width, int height, PdfSnapSurfaceParameters parameters, PdfCommandExecutionContext executionContext)
    {
        if (parameters == null)
        {
            throw new ArgumentNullException(nameof(parameters));
        }

        if (executionContext == null)
        {
            throw new ArgumentNullException(nameof(executionContext));
        }

        if (width < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "Width must not be negative.");
        }

        if (height < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height), "Height must not be negative.");
        }

        SnapLayerGroup resolvedRootGroup = ResolveRootGroup(parameters, executionContext);

        return parameters.MemoryPool.Rent(SnapLayer.GetResultLength(new PdfIntegerRectangle(0, 0, width, height), resolvedRootGroup), (int)PdfSnapMemoryCategory.Root);
    }

    /// <summary>
    /// Creates the root of a surface of <paramref name="width"/> by <paramref name="height"/> pixels in
    /// <paramref name="rootBlock"/>.
    /// </summary>
    private static PdfImageSamples CreateRootResult(int width, int height, in PdfMemoryBlock rootBlock, PdfSnapSurfaceParameters parameters, PdfCommandExecutionContext executionContext)
    {
        SnapLayerGroup resolvedRootGroup = ResolveRootGroup(parameters, executionContext);

        return SnapLayer.CreateResult(new PdfIntegerRectangle(0, 0, width, height), resolvedRootGroup, rootBlock.Segment);
    }

    /// <summary>
    /// Disposes the current and the saved states and the text objects open in their hosts; a host shared by several
    /// states has its text object disposed more than once, which is safe.
    /// </summary>
    private void DisposeStates()
    {
        _state.Host.TextObject?.Dispose();
        _state.Dispose();

        foreach (SnapGraphicsState savedState in _savedStates)
        {
            savedState.Host.TextObject?.Dispose();
            savedState.Dispose();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        DisposeStates();
        _root.Dispose();
        _rootBlock?.Dispose();
        Rasterizer.Dispose();
    }
}

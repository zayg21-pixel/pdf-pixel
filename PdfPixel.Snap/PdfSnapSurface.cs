using Microsoft.Extensions.Logging;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Color.Transform;
using PdfPixel.Commands;
using PdfPixel.Commands.Execution;
using PdfPixel.Content;
using PdfPixel.Geometry;
using PdfPixel.Imaging;
using PdfPixel.Imaging.Decoding;
using PdfPixel.Memory;
using PdfPixel.Objects;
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
/// A CPU rasterizer drawing recorded PDF commands onto a surface of <see cref="Width"/> by <see cref="Height"/>
/// pixels; other regions of a page are moved onto it with a matrix.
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
    private PdfDeviceColorMapping _contentColorMapping;
    private float[] _sourceColor = [];
    private float[] _groupColor = [];
    private PdfCommandExecutionContext _executionContext;
    private SnapGraphicsState _state;

    /// <summary>
    /// Initializes a surface whose pixels are undefined until an opaque paint covers them.
    /// </summary>
    /// <param name="width">Width in pixels; zero for a surface that draws nothing.</param>
    /// <param name="height">Height in pixels; zero for a surface that draws nothing.</param>
    /// <param name="parameters">What the surface keeps for its lifetime: its root color space and memory pool.</param>
    /// <param name="executionContext">The execution context commands are drawn with.</param>
    /// <param name="logger">The logger failed and unsupported commands are reported to.</param>
    public PdfSnapSurface(int width, int height, PdfSnapSurfaceParameters parameters, PdfCommandExecutionContext executionContext, ILogger<PdfSnapSurface> logger)
        : this(width, height, RentRootBlock(width, height, parameters), parameters, executionContext, logger)
    {
    }

    /// <summary>
    /// Initializes a surface drawing onto <paramref name="samples"/>, keeping what they hold as already painted. Their
    /// channels, in any order, hold every component of the root color space, and the colorants they name, which replace
    /// the spot colorants of the pages drawn and need <see cref="PdfColorantSeparation.Always"/>; a spot colorant no
    /// channel names is painted through its alternate color space. Cyan, Magenta, Yellow and Black name the components of
    /// a CMYK root color space.
    /// </summary>
    /// <param name="samples">
    /// The samples drawn onto, the size of the surface, owned by the caller; zero-sized for a surface that draws nothing.
    /// </param>
    /// <param name="parameters">What the surface keeps for its lifetime: its root color space and memory pool.</param>
    /// <param name="executionContext">The execution context commands are drawn with.</param>
    /// <param name="logger">The logger failed and unsupported commands are reported to.</param>
    /// <exception cref="ArgumentException">
    /// The samples miss a component of the root color space, hold a channel twice, or name colorants that are not always
    /// separated.
    /// </exception>
    public PdfSnapSurface(PdfImageSamples samples, PdfSnapSurfaceParameters parameters, PdfCommandExecutionContext executionContext, ILogger<PdfSnapSurface> logger)
        : this(GetCallerSamples(samples, parameters), rootBlock: null, parameters, executionContext, logger)
    {
    }

    private PdfSnapSurface(int width, int height, in PdfMemoryBlock rootBlock, PdfSnapSurfaceParameters parameters, PdfCommandExecutionContext executionContext, ILogger<PdfSnapSurface> logger)
        : this(CreateRootResult(width, height, rootBlock, parameters), rootBlock, parameters, executionContext, logger)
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
        SnapLayerGroup resolvedRootGroup = ResolveRootGroup(parameters).WithSpotColorants(GetSpotColorants(rootSamples));
        ValidateSeparation(resolvedRootGroup.SpotColorants, executionContext);
        ValidateChannels(rootSamples, resolvedRootGroup);
        _rootBlock = rootBlock;
        _root = SnapLayer.OpenCanvas(rootSamples, rootBounds, resolvedRootGroup, rootBounds, Scratch, _cache);
        _contentColorMapping = GetContentColorMapping(_root.DeviceColorMapping, executionContext.Parameters.OutputIntent);
        _state = CreateRootState();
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

        ValidateSeparation(_root.SpotColorants, executionContext);

        _executionContext = executionContext;
        _state.VisibleRegion = executionContext.VisibleRegion;
        _contentColorMapping = GetContentColorMapping(_root.DeviceColorMapping, executionContext.Parameters.OutputIntent);
        _state.ContentColorMapping = _contentColorMapping;
        _state.SeparatesColorants = SeparatesRootColorants(executionContext);

        foreach (SnapGraphicsState savedState in _savedStates)
        {
            savedState.ContentColorMapping = _contentColorMapping;
            savedState.SeparatesColorants = _state.SeparatesColorants;
        }
    }

    /// <summary>
    /// Clears all drawing state; the caller restarts the scopes and the content tree with
    /// <see cref="PdfContentScopeState.Reset"/> and <see cref="PdfContentTreeBuilder.Reset"/>.
    /// </summary>
    public void Reset()
    {
        DisposeStates();
        _savedStates.Clear();
        _state = CreateRootState();
    }

    /// <summary>
    /// Returns the state drawing onto the root layer starts in.
    /// </summary>
    private SnapGraphicsState CreateRootState()
        => new(_root, _root.DeviceColorMapping, _contentColorMapping, SeparatesRootColorants(_executionContext), _executionContext.VisibleRegion);

    /// <summary>
    /// Returns whether colorants are separated in what is drawn outside a page group.
    /// </summary>
    private static bool SeparatesRootColorants(PdfCommandExecutionContext executionContext)
        => executionContext.Parameters.ColorantSeparation != PdfColorantSeparation.Never;

    private void Save()
    {
        _savedStates.Push(_state);
        _state = _state.Clone();
    }

    /// <summary>
    /// Restores the state of the last <see cref="Save"/>; does nothing when there is none.
    /// </summary>
    private void Restore()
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

    private void Concat(in PdfMatrix matrix) => _state.DeviceMatrix = _state.DeviceMatrix.PreConcat(matrix);

    /// <summary>
    /// Returns the isolated, non-knockout group the root layer of a surface composites in, its device colors interpreted
    /// in the device mapping of <paramref name="parameters"/>.
    /// </summary>
    private static SnapLayerGroup ResolveRootGroup(PdfSnapSurfaceParameters parameters)
    {
        PdfTransparencyGroupContext rootGroup = new(parameters.RootColorSpace, isolated: true, knockout: false);

        return SnapLayerGroup.ResolveRoot(rootGroup, PdfDeviceColorMapping.None, parameters.DeviceColorMapping);
    }

    /// <summary>
    /// Returns the colorants the channels of <paramref name="samples"/> name, in their order.
    /// </summary>
    private static SnapSpotColorants GetSpotColorants(PdfImageSamples samples)
    {
        List<PdfString> names = [];

        foreach (PdfImageChannel channel in samples.Channels)
        {
            if (channel.ColorantName is PdfString name)
            {
                if (name == PdfTintColorSpaceConverter.AllColorantName || name == PdfTintColorSpaceConverter.NoneColorantName)
                {
                    throw new ArgumentException($"A channel cannot be named {name}: it names no single colorant.", nameof(samples));
                }

                names.Add(name);
            }
        }

        if (names.Count > SnapSpotColorants.MaximumCount)
        {
            throw new ArgumentException($"Samples hold at most {SnapSpotColorants.MaximumCount} named channels.", nameof(samples));
        }

        return SnapSpotColorants.FromNames(names);
    }

    /// <summary>
    /// Throws when a surface with <paramref name="spotColorants"/> is drawn on without always separating colorants.
    /// </summary>
    private static void ValidateSeparation(SnapSpotColorants spotColorants, PdfCommandExecutionContext executionContext)
    {
        if (spotColorants.Count > 0 && executionContext.Parameters.ColorantSeparation != PdfColorantSeparation.Always)
        {
            throw new ArgumentException("A surface with spot colorants is drawn on only when colorants are always separated.", nameof(executionContext));
        }
    }

    /// <summary>
    /// Throws when <paramref name="samples"/> do not hold exactly one channel for each component of the color space of
    /// <paramref name="rootGroup"/>, hold another component, or hold a channel twice.
    /// </summary>
    private static void ValidateChannels(PdfImageSamples samples, SnapLayerGroup rootGroup)
    {
        HashSet<PdfImageChannel> channels = [];

        foreach (PdfImageChannel channel in samples.Channels)
        {
            if (channel.ComponentIndex >= rootGroup.ColorSpace.Components)
            {
                throw new ArgumentException($"The samples hold the channel {channel}, the root color space has {rootGroup.ColorSpace.Components} components.", nameof(samples));
            }

            if (!channels.Add(channel))
            {
                throw new ArgumentException($"The samples hold more than one channel {GetChannelName(channel, rootGroup.ColorSpace)}.", nameof(samples));
            }
        }

        List<string> missingNames = [];

        for (int component = 0; component < rootGroup.ColorSpace.Components; component++)
        {
            PdfImageChannel channel = PdfImageChannel.Component(component);

            if (!channels.Contains(channel))
            {
                missingNames.Add(GetChannelName(channel, rootGroup.ColorSpace));
            }
        }

        if (missingNames.Count > 0)
        {
            throw new ArgumentException($"The samples hold no channel for {string.Join(", ", missingNames)}.", nameof(samples));
        }
    }

    /// <summary>
    /// Returns the name of <paramref name="channel"/> in messages: that of the colorant for a component of a CMYK
    /// <paramref name="rootColorSpace"/>.
    /// </summary>
    private static string GetChannelName(in PdfImageChannel channel, PdfColorSpaceConverter rootColorSpace)
    {
        if (channel.ComponentIndex is int component && rootColorSpace.GetBlendingColorModel() == SnapBlendingColorModel.Cmyk)
        {
            return PdfTintColorSpaceConverter.CmykColorantNames[component].ToString();
        }
        else
        {
            return channel.ToString();
        }
    }

    /// <summary>
    /// Returns what device colors in the content mean: <paramref name="outputIntent"/> for those of its component
    /// count, <paramref name="deviceColorMapping"/> for the others.
    /// </summary>
    private static PdfDeviceColorMapping GetContentColorMapping(PdfDeviceColorMapping deviceColorMapping, PdfColorSpaceConverter? outputIntent)
    {
        if (outputIntent == null)
        {
            return deviceColorMapping;
        }
        else
        {
            return deviceColorMapping.WithColorSpace(outputIntent);
        }
    }

    /// <summary>
    /// Returns the pixels of <paramref name="samples"/>, where a channel naming a component of a CMYK root color space
    /// holds that component.
    /// </summary>
    private static PdfImageSamples GetCallerSamples(PdfImageSamples samples, PdfSnapSurfaceParameters parameters)
    {
        if (samples == null)
        {
            throw new ArgumentNullException(nameof(samples));
        }

        if (parameters == null)
        {
            throw new ArgumentNullException(nameof(parameters));
        }

        if (samples.HasAlpha && !samples.IsPremultiplied)
        {
            throw new NotSupportedException("Samples with alpha are drawn on only when it is premultiplied.");
        }

        if (samples.Format == PdfImageSampleFormat.Integer && samples.BitsPerComponent != 8 && samples.BitsPerComponent != 16)
        {
            throw new NotSupportedException("Integer samples are drawn on only at 8 or 16 bits.");
        }

        if (parameters.RootColorSpace.GetBlendingColorModel() == SnapBlendingColorModel.Cmyk)
        {
            PdfImageChannel[] channels = [.. samples.Channels];

            for (int index = 0; index < channels.Length; index++)
            {
                if (channels[index].ColorantName is PdfString name)
                {
                    int? component = PdfColorTransformFactory.FindColorantComponent(name, parameters.RootColorSpace, SnapSpotColorants.Empty.Names);

                    if (component != null)
                    {
                        channels[index] = PdfImageChannel.Component(component.Value);
                    }
                }
            }

            return new PdfImageSamples(samples.Memory, samples.Width, samples.Height, samples.Format, samples.BitsPerComponent, channels, samples.IsPremultiplied);
        }
        else
        {
            return samples;
        }
    }

    private static PdfMemoryBlock RentRootBlock(int width, int height, PdfSnapSurfaceParameters parameters)
    {
        if (parameters == null)
        {
            throw new ArgumentNullException(nameof(parameters));
        }

        if (width < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "Width must not be negative.");
        }

        if (height < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height), "Height must not be negative.");
        }

        SnapLayerGroup resolvedRootGroup = ResolveRootGroup(parameters);

        return parameters.MemoryPool.Rent(SnapLayer.GetResultLength(new PdfIntegerRectangle(0, 0, width, height), resolvedRootGroup), (int)PdfSnapMemoryCategory.Root);
    }

    private static PdfImageSamples CreateRootResult(int width, int height, in PdfMemoryBlock rootBlock, PdfSnapSurfaceParameters parameters)
    {
        SnapLayerGroup resolvedRootGroup = ResolveRootGroup(parameters);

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

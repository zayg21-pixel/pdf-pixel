using PdfPixel.Color.Transform;
using System;

namespace PdfPixel.Color.Icc;

/// <summary>
/// A LUT pipeline parsed from an A2B or B2A tag of an ICC profile.
/// </summary>
public abstract class IccLutPipeline
{
    private readonly Lazy<IColorTransform> _lazyTransform;

    /// <summary>
    /// Initializes the stages every LUT tag type has.
    /// </summary>
    protected IccLutPipeline(IccLutPipelineType type, int inChannels, int outChannels, int[] gridPointsPerDim, float[]? clut)
    {
        Type = type;
        InChannels = inChannels;
        OutChannels = outChannels;
        GridPointsPerDim = gridPointsPerDim;
        Clut = clut;
        _lazyTransform = new Lazy<IColorTransform>(CreateTransform);
    }

    /// <summary>
    /// ICC tag type this pipeline was parsed from.
    /// </summary>
    public IccLutPipelineType Type { get; }

    /// <summary>
    /// Number of input channels.
    /// </summary>
    public int InChannels { get; }

    /// <summary>
    /// Number of output channels.
    /// </summary>
    public int OutChannels { get; }

    /// <summary>
    /// Per-dimension grid point counts.
    /// </summary>
    public int[] GridPointsPerDim { get; }

    /// <summary>
    /// Flattened CLUT sample data (interleaved output channels) or null when no CLUT stage is present.
    /// </summary>
    public float[]? Clut { get; }

    /// <summary>
    /// ICC transform representing this pipeline.
    /// </summary>
    public IColorTransform Transform => _lazyTransform.Value;

    /// <summary>
    /// Creates the transform that applies the stages of the pipeline in order.
    /// </summary>
    protected abstract IColorTransform CreateTransform();
}

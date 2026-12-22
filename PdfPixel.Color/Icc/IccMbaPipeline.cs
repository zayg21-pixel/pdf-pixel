using PdfPixel.Color.Transform;
using System.Collections.Generic;

namespace PdfPixel.Color.Icc;

/// <summary>
/// An mBA (B2A) pipeline: B curves, matrix, M curves, CLUT, A curves, each optional.
/// </summary>
public sealed class IccMbaPipeline : IccLutPipeline
{
    /// <summary>
    /// Initializes an mBA pipeline from the stages its tag has.
    /// </summary>
    public IccMbaPipeline(
        int inChannels,
        int outChannels,
        int[] gridPointsPerDim,
        IccTrc[]? curvesB,
        float[,]? matrix3x3,
        float[]? matrixOffset,
        IccTrc[]? curvesM,
        float[]? clut,
        IccTrc[]? curvesA)
        : base(IccLutPipelineType.Mba, inChannels, outChannels, gridPointsPerDim, clut)
    {
        CurvesB = curvesB;
        Matrix3x3 = matrix3x3;
        MatrixOffset = matrixOffset;
        CurvesM = curvesM;
        CurvesA = curvesA;
    }

    /// <summary>
    /// B curves, one per input channel, or null when absent.
    /// </summary>
    public IccTrc[]? CurvesB { get; }

    /// <summary>
    /// 3x3 matrix, or null when absent.
    /// </summary>
    public float[,]? Matrix3x3 { get; }

    /// <summary>
    /// Matrix offset vector (length 3), or null when the matrix is absent.
    /// </summary>
    public float[]? MatrixOffset { get; }

    /// <summary>
    /// M curves, one per input channel, or null when absent.
    /// </summary>
    public IccTrc[]? CurvesM { get; }

    /// <summary>
    /// A curves, one per output channel, or null when absent.
    /// </summary>
    public IccTrc[]? CurvesA { get; }

    /// <inheritdoc />
    protected override IColorTransform CreateTransform()
    {
        List<IColorTransform> transforms = [];

        if (CurvesB != null)
        {
            transforms.Add(new PerChannelTrcTransform(CurvesB));
        }

        if (Matrix3x3 != null)
        {
            transforms.Add(new MatrixColorTransform(Matrix3x3, MatrixOffset));
        }

        if (CurvesM != null)
        {
            transforms.Add(new PerChannelTrcTransform(CurvesM));
        }

        if (Clut != null)
        {
            transforms.Add(new ClutTransform(Clut, OutChannels, GridPointsPerDim));
        }

        if (CurvesA != null)
        {
            transforms.Add(new PerChannelTrcTransform(CurvesA));
        }

        return new ChainedColorTransform(transforms.ToArray());
    }
}

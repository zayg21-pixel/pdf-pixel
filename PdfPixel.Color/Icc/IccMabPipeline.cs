using PdfPixel.Color.Transform;
using System.Collections.Generic;

namespace PdfPixel.Color.Icc;

/// <summary>
/// An mAB (A2B) pipeline: A curves, CLUT, M curves, matrix, B curves, each optional.
/// </summary>
public sealed class IccMabPipeline : IccLutPipeline
{
    /// <summary>
    /// Initializes an mAB pipeline from the stages its tag has.
    /// </summary>
    public IccMabPipeline(
        int inChannels,
        int outChannels,
        int[] gridPointsPerDim,
        IIccTrc[]? curvesA,
        float[]? clut,
        IIccTrc[]? curvesM,
        float[,]? matrix3x3,
        float[]? matrixOffset,
        IIccTrc[]? curvesB)
        : base(IccLutPipelineType.Mab, inChannels, outChannels, gridPointsPerDim, clut)
    {
        CurvesA = curvesA;
        CurvesM = curvesM;
        Matrix3x3 = matrix3x3;
        MatrixOffset = matrixOffset;
        CurvesB = curvesB;
    }

    /// <summary>
    /// A curves, one per input channel, or null when absent.
    /// </summary>
    public IIccTrc[]? CurvesA { get; }

    /// <summary>
    /// M curves, one per output channel, or null when absent.
    /// </summary>
    public IIccTrc[]? CurvesM { get; }

    /// <summary>
    /// 3x3 matrix, or null when absent.
    /// </summary>
    public float[,]? Matrix3x3 { get; }

    /// <summary>
    /// Matrix offset vector (length 3), or null when the matrix is absent.
    /// </summary>
    public float[]? MatrixOffset { get; }

    /// <summary>
    /// B curves, one per output channel, or null when absent.
    /// </summary>
    public IIccTrc[]? CurvesB { get; }

    /// <inheritdoc />
    protected override IColorTransform CreateTransform()
    {
        List<IColorTransform> transforms = [];

        if (CurvesA != null)
        {
            transforms.Add(new PerChannelTrcTransform(CurvesA));
        }

        if (Clut != null)
        {
            transforms.Add(new ClutTransform(Clut, OutChannels, GridPointsPerDim));
        }

        if (CurvesM != null)
        {
            transforms.Add(new PerChannelTrcTransform(CurvesM));
        }

        if (Matrix3x3 != null)
        {
            transforms.Add(new MatrixColorTransform(Matrix3x3, MatrixOffset));
        }

        if (CurvesB != null)
        {
            transforms.Add(new PerChannelTrcTransform(CurvesB));
        }

        return new ChainedColorTransform(transforms.ToArray());
    }
}

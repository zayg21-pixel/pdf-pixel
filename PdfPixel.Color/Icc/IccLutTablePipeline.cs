using PdfPixel.Color.Transform;
using System.Collections.Generic;
using System.Numerics;

namespace PdfPixel.Color.Icc;

/// <summary>
/// A lut8 or lut16 pipeline: matrix, input tables, CLUT on a uniform grid, output tables.
/// </summary>
public sealed class IccLutTablePipeline : IccLutPipeline
{
    /// <summary>
    /// Initializes a lut8 or lut16 pipeline, its tables normalized to 0..1.
    /// </summary>
    public IccLutTablePipeline(
        IccLutPipelineType type,
        int inChannels,
        int outChannels,
        int[] gridPointsPerDim,
        IIccTrc[] inputTables,
        float[] clut,
        IIccTrc[] outputTables,
        float[,] matrix3x3)
        : base(type, inChannels, outChannels, gridPointsPerDim, clut)
    {
        InputTables = inputTables;
        OutputTables = outputTables;
        Matrix3x3 = matrix3x3;
    }

    /// <summary>
    /// Input tables, one per input channel.
    /// </summary>
    public IIccTrc[] InputTables { get; }

    /// <summary>
    /// Output tables, one per output channel.
    /// </summary>
    public IIccTrc[] OutputTables { get; }

    /// <summary>
    /// 3x3 matrix.
    /// </summary>
    public float[,] Matrix3x3 { get; }

    /// <inheritdoc />
    protected override IColorTransform CreateTransform()
    {
        Matrix4x4 matrix = Matrix4x4.Transpose(ColorVectorUtilities.ToMatrix4x4(Matrix3x3));
        List<IColorTransform> transforms =
        [
            new MatrixColorTransform(matrix),
            TrcTransformFactory.Create(InputTables)
        ];

        if (Clut != null)
        {
            transforms.Add(new ClutTransform(Clut, OutChannels, GridPointsPerDim));
        }

        transforms.Add(TrcTransformFactory.Create(OutputTables));

        return new ChainedColorTransform(transforms.ToArray());
    }
}

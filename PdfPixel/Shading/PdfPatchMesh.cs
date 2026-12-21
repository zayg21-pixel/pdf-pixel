using PdfPixel.Geometry;
using PdfPixel.Objects;

namespace PdfPixel.Shading;

/// <summary>
/// The patches of a Coons or tensor-product patch mesh (Type 6 and Type 7, ISO 32000-2 8.7.4.5.7 and 8.7.4.5.8), in
/// the order they are painted, each as a tensor-product patch.
/// </summary>
public sealed class PdfPatchMesh : PdfShadingContent
{
    /// <summary>
    /// The number of control points of each patch.
    /// </summary>
    public const int ControlPointCount = 16;

    /// <summary>
    /// The number of corners of each patch.
    /// </summary>
    public const int CornerCount = 4;

    /// <summary>
    /// Initializes a new instance of the <see cref="PdfPatchMesh"/> class.
    /// </summary>
    /// <param name="controlPoints">
    /// The control points of every patch, <see cref="ControlPointCount"/> per patch, p_ij at index 4·i + j, i along u
    /// and j along v, in shading space.
    /// </param>
    /// <param name="cornerValues">
    /// The values of every patch's corners, <see cref="CornerCount"/> times <paramref name="valueCount"/> per patch, in
    /// the order p00, p03, p33, p30.
    /// </param>
    /// <param name="valueCount">
    /// The number of values of each corner: 1, the function input t, when the shading has a function, otherwise its
    /// color components.
    /// </param>
    /// <param name="parameterRange">
    /// The range of the function input t (Decode), or <see langword="null"/> when the shading has no function.
    /// </param>
    public PdfPatchMesh(PdfPoint[] controlPoints, float[] cornerValues, int valueCount, PdfRange? parameterRange)
        : base(PdfRectangle.FromPoints(controlPoints))
    {
        ControlPoints = controlPoints;
        CornerValues = cornerValues;
        ValueCount = valueCount;
        ParameterRange = parameterRange;
    }

    /// <summary>
    /// Gets the control points of every patch, <see cref="ControlPointCount"/> per patch, p_ij at index 4·i + j, i
    /// along u and j along v, in shading space.
    /// </summary>
    public PdfPoint[] ControlPoints { get; }

    /// <summary>
    /// Gets the values of every patch's corners, <see cref="CornerCount"/> times <see cref="ValueCount"/> per patch, in
    /// the order p00, p03, p33, p30.
    /// </summary>
    public float[] CornerValues { get; }

    /// <summary>
    /// Gets the number of values of each corner: 1, the function input t, when the shading has a function, otherwise
    /// its color components.
    /// </summary>
    public int ValueCount { get; }

    /// <summary>
    /// Gets the range of the function input t (Decode), or <see langword="null"/> when the shading has no function.
    /// </summary>
    public PdfRange? ParameterRange { get; }

    /// <summary>
    /// Gets the number of patches.
    /// </summary>
    public int PatchCount => ControlPoints.Length / ControlPointCount;
}

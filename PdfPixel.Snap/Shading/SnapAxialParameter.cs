using PdfPixel.Geometry;
using PdfPixel.Shading;
using System.Runtime.CompilerServices;

namespace PdfPixel.Snap.Shading;

/// <summary>
/// The parameter of an axial shading (ISO 32000-2 8.7.4.5.3).
/// </summary>
internal readonly struct SnapAxialParameter : ISnapShadingParameter
{
    private readonly PdfAxialGradient _gradient;

    public SnapAxialParameter(PdfAxialGradient gradient) => _gradient = gradient;

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float? GetParameter(in PdfPoint point) => SnapShadingGeometry.GetAxialParameter(_gradient, point);
}

using PdfPixel.Geometry;
using PdfPixel.Shading;
using System.Runtime.CompilerServices;

namespace PdfPixel.Snap.Shading;

/// <summary>
/// The parameter of a radial shading (ISO 32000-2 8.7.4.5.4).
/// </summary>
internal readonly struct SnapRadialParameter : ISnapShadingParameter
{
    private readonly PdfRadialGradient _gradient;

    public SnapRadialParameter(PdfRadialGradient gradient) => _gradient = gradient;

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float? GetParameter(in PdfPoint point) => SnapShadingGeometry.GetRadialParameter(_gradient, point);
}

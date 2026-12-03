using PdfPixel.Geometry;
using PdfPixel.Parsing;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Shading.Decoding;

/// <summary>
/// Provides static helpers for reading mesh points and color components from PDF shading streams.
/// </summary>
internal static class MeshReader
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static PdfPoint ReadPoint(
        ref UintBitReader bitReader,
        int bitsPerCoordinate,
        float xmin,
        float ymin,
        float xScale,
        float yScale)
    {
        uint rawX = bitReader.ReadBits(bitsPerCoordinate);
        uint rawY = bitReader.ReadBits(bitsPerCoordinate);
        float decodedX = xmin + (rawX * xScale);
        float decodedY = ymin + (rawY * yScale);
        return new PdfPoint(decodedX, decodedY);
    }

    /// <summary>
    /// Reads one vertex's color data into <paramref name="components"/>, one per decoded component, and writes the
    /// values <paramref name="colorResolver"/> resolves from them to <paramref name="destination"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void ReadVertexValues(
        ref UintBitReader bitReader,
        int bitsPerComponent,
        ColorMinAndScale[] colorComponentMinAndScale,
        in Span<float> components,
        MeshColorResolver colorResolver,
        in Span<float> destination)
    {
        for (int componentIndex = 0; componentIndex < components.Length; componentIndex++)
        {
            uint rawValue = bitReader.ReadBits(bitsPerComponent);
            ColorMinAndScale minAndScale = colorComponentMinAndScale[componentIndex];
            components[componentIndex] = minAndScale.Min + (rawValue * minAndScale.Scale);
        }

        colorResolver.ResolveVertexValues(components, destination);
    }
}

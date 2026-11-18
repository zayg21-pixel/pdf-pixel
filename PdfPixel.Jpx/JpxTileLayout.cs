using System;
using System.Collections.Generic;

namespace PdfPixel.Jpx;

/// <summary>
/// The size, tile grid and sample layout a codestream is read with at a resolution and component selection.
/// </summary>
public sealed class JpxTileLayout
{
    private readonly int[] _components;

    /// <summary>
    /// Initializes the layout of the codestream that follows <paramref name="header"/>, read with
    /// <paramref name="decodingParameters"/>.
    /// </summary>
    /// <param name="header">The parsed JPX header.</param>
    /// <param name="decodingParameters">The resolution and the components to reconstruct.</param>
    public JpxTileLayout(JpxHeader header, in JpxDecodingParameters decodingParameters = default)
    {
        if (header == null)
        {
            throw new ArgumentNullException(nameof(header));
        }

        JpxDecodingParameters parameters = (decodingParameters.DescaleFactor >= 1) ? decodingParameters : JpxDecodingParameters.Default;

        // TODO: [HIGH] Account for the reference grid origin. The image spans Xsiz - XOsiz by
        // Ysiz - YOsiz, but these take Xsiz and Ysiz whole, so an image whose origin is away from
        // zero comes out too large by the origin and its samples land at the wrong offset. The
        // tile grid needs the same treatment, since a tile starts at XTOsiz + index * XTsiz.
        // Covered by the failing baboon-offset-image and baboon-offset-tile corpus files.
        Width = parameters.ReduceDimension((int)header.Width);
        Height = parameters.ReduceDimension((int)header.Height);
        TileWidth = parameters.ReduceDimension((int)header.TileWidth);
        TileHeight = parameters.ReduceDimension((int)header.TileHeight);

        _components = JpxTileProvider.ResolveComponentSelection(header, parameters);
        int precisionBits = 0;

        for (int index = 0; index < _components.Length; index++)
        {
            precisionBits = Math.Max(precisionBits, header.Components[_components[index]].PrecisionBits);
        }

        BitsPerComponent = Math.Min(16, Math.Max(1, precisionBits));
    }

    /// <summary>
    /// Gets the image width in samples, at the decoded resolution.
    /// </summary>
    public int Width { get; }

    /// <summary>
    /// Gets the image height in samples, at the decoded resolution.
    /// </summary>
    public int Height { get; }

    /// <summary>
    /// Gets the width of a tile in samples, at the decoded resolution.
    /// </summary>
    public int TileWidth { get; }

    /// <summary>
    /// Gets the height of a tile in samples, at the decoded resolution.
    /// </summary>
    public int TileHeight { get; }

    /// <summary>
    /// Gets the components read, by index in the codestream, in the order they are packed.
    /// </summary>
    public IReadOnlyList<int> ComponentSelection => _components;

    /// <summary>
    /// Gets the number of components packed per sample.
    /// </summary>
    public int ComponentCount => _components.Length;

    /// <summary>
    /// Gets the bit depth components are packed at: the largest precision of the selected components, at most 16.
    /// </summary>
    public int BitsPerComponent { get; }
}
